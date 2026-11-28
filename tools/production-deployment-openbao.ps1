# Disposable TLS OpenBao staging for production-deployment verification.
# Dot-sourced by tools/verify-production-deployment.ps1. Never logs secret values.

# Immutable digest pin. Never overwrite this from OPENBAO_IMAGE or any other caller input.
. (Join-Path $PSScriptRoot 'read-openbao-profile-pins.ps1')
$openBaoProfile = Read-OpenBaoProfilePins
$script:OpenBaoPinnedImage = "$($openBaoProfile.imageRepository):$($openBaoProfile.qualificationTag)"
$script:OpenBaoImagePin = $script:OpenBaoPinnedImage
$script:OpenBaoNamespace = 'openbao'
$script:OpenBaoServiceDns = 'hexalith-keys.openbao.svc.cluster.local'
$script:OpenBaoRuntimePrefix = $openBaoProfile.runtimeKvPrefix
$script:OpenBaoAccessPrefix = $openBaoProfile.accessTelemetryKvPrefix
$script:OpenBaoRuntimePolicy = 'hexalith-memories-runtime'
$script:OpenBaoAccessPolicy = 'hexalith-memories-access-telemetry'
$script:OpenBaoRedactionSecrets = [System.Collections.Generic.List[string]]::new()

function Register-OpenBaoRedactionSecret {
    param([AllowEmptyString()][string]$Value)

    if (-not [string]::IsNullOrWhiteSpace($Value) -and -not $script:OpenBaoRedactionSecrets.Contains($Value)) {
        $script:OpenBaoRedactionSecrets.Add($Value) | Out-Null
    }
}

function Get-OpenBaoRedactionSecrets {
    return @($script:OpenBaoRedactionSecrets)
}

function New-OpenBaoPrivateTempDirectory {
    param([Parameter(Mandatory)][string]$Prefix)

    # The native temporary-directory API creates the directory with owner-only access on Unix.
    $directory = [System.IO.Directory]::CreateTempSubdirectory($Prefix)
    try {
        if (-not $IsWindows) {
            $ownerOnly = [System.IO.UnixFileMode]::UserRead -bor
                [System.IO.UnixFileMode]::UserWrite -bor [System.IO.UnixFileMode]::UserExecute
            [System.IO.File]::SetUnixFileMode($directory.FullName, $ownerOnly)
            if ([System.IO.File]::GetUnixFileMode($directory.FullName) -ne $ownerOnly) {
                throw 'The OpenBao temporary directory could not be restricted to its owner.'
            }
        }
        return $directory.FullName
    }
    catch {
        $directory.Delete()
        throw
    }
}

function Write-OpenBaoPrivateFile {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Value
    )

    if ($IsWindows) {
        Set-Content -LiteralPath $Path -Value $Value -Encoding ascii -NoNewline
        return
    }

    $ownerOnly = [System.IO.UnixFileMode]::UserRead -bor [System.IO.UnixFileMode]::UserWrite
    $options = [System.IO.FileStreamOptions]::new()
    $options.Access = [System.IO.FileAccess]::Write
    $options.Mode = [System.IO.FileMode]::CreateNew
    $options.UnixCreateMode = $ownerOnly
    $stream = [System.IO.File]::Open($Path, $options)
    try {
        $stream.Write([System.Text.Encoding]::ASCII.GetBytes($Value))
    }
    finally {
        $stream.Dispose()
    }
    # Normalize permissions even if the process umask removed owner access during creation.
    [System.IO.File]::SetUnixFileMode($Path, $ownerOnly)
    if ([System.IO.File]::GetUnixFileMode($Path) -ne $ownerOnly) {
        throw 'The OpenBao temporary file could not be restricted to its owner.'
    }
}

function New-OpenBaoTlsMaterial {
    param([Parameter(Mandatory)][string]$WorkDirectory)

    $caKey = Join-Path $WorkDirectory 'ca.key'
    $caCrt = Join-Path $WorkDirectory 'ca.crt'
    $serverKey = Join-Path $WorkDirectory 'tls.key'
    $serverCrt = Join-Path $WorkDirectory 'tls.crt'
    $serverCsr = Join-Path $WorkDirectory 'server.csr'
    $extFile = Join-Path $WorkDirectory 'server.ext'

    Invoke-Checked openssl @(
        'req', '-x509', '-newkey', 'rsa:2048', '-nodes',
        '-keyout', $caKey, '-out', $caCrt, '-days', '1',
        '-subj', '/CN=hexalith-memories-verification-ca') | Out-Null

    @"
subjectAltName = DNS:$script:OpenBaoServiceDns,DNS:hexalith-keys,DNS:localhost,IP:127.0.0.1
extendedKeyUsage = serverAuth
"@ | Set-Content -LiteralPath $extFile -Encoding ascii

    Invoke-Checked openssl @(
        'req', '-newkey', 'rsa:2048', '-nodes',
        '-keyout', $serverKey, '-out', $serverCsr,
        '-subj', "/CN=$script:OpenBaoServiceDns") | Out-Null

    Invoke-Checked openssl @(
        'x509', '-req', '-in', $serverCsr, '-CA', $caCrt, '-CAkey', $caKey,
        '-CAcreateserial', '-out', $serverCrt, '-days', '1', '-extfile', $extFile) | Out-Null

    $caPem = (Get-Content -LiteralPath $caCrt -Raw).Trim()
    $serverKeyPem = (Get-Content -LiteralPath $serverKey -Raw).Trim()
    Register-OpenBaoRedactionSecret $serverKeyPem
    Register-OpenBaoRedactionSecret ((Get-Content -LiteralPath $caKey -Raw).Trim())

    return [ordered]@{
        CaPem = $caPem
        ServerCertificatePath = $serverCrt
        ServerKeyPath = $serverKey
        CaCertificatePath = $caCrt
    }
}

function Invoke-OpenBaoPodRaw {
    param(
        [Parameter(Mandatory)][string[]]$BaoArguments,
        [string]$Token,
        [AllowEmptyString()][string]$Payload
    )

    $command = @('--request-timeout=12s', 'exec', '-n', $script:OpenBaoNamespace, 'deploy/hexalith-keys')
    $hasInput = $PSBoundParameters.ContainsKey('Payload') -or $PSBoundParameters.ContainsKey('Token')
    if ($hasInput) {
        $command += '-i'
    }
    $command += @('--', 'env', 'BAO_ADDR=https://127.0.0.1:8200',
        'BAO_CACERT=/openbao/userconfig/openbao-server-tls/ca.crt')
    if ($PSBoundParameters.ContainsKey('Token')) {
        if ([string]::IsNullOrWhiteSpace($Token) -or $Token -match '[\r\n]') {
            throw 'OpenBao pod command needs a nonempty single-line token.'
        }
        # The shell reads only the token line. Bao receives any remaining payload on stdin.
        $command += @('sh', '-ec', 'IFS= read -r BAO_TOKEN; export BAO_TOKEN; exec bao "$@"', 'bao')
        $Payload = "$Token`n$Payload"
    }
    else {
        $command += 'bao'
    }
    $command += $BaoArguments

    $PSNativeCommandUseErrorActionPreference = $false
    $OutputEncoding = [Text.UTF8Encoding]::new($false)
    if ($hasInput) {
        $output = @($Payload | & kubectl @command 2>&1)
    }
    else {
        $output = @(& kubectl @command 2>&1)
    }
    return @{
        ExitCode = $LASTEXITCODE
        Output = ($output -join [Environment]::NewLine)
    }
}

function Deploy-DisposableOpenBaoService {
    param(
        [Parameter(Mandatory)]$TlsMaterial,
        [Parameter(Mandatory)][string]$Image,
        [Parameter(Mandatory)][hashtable]$Ownership
    )

    if ($Image -cne $script:OpenBaoPinnedImage) {
        throw "Disposable OpenBao image '$Image' is not the immutable pinned production image '$script:OpenBaoPinnedImage'."
    }

    Invoke-Checked kubectl @('create', 'namespace', $script:OpenBaoNamespace) | Out-Null
    $Ownership.NamespaceCreated = $true

    $tlsArgs = @(
        'create', 'secret', 'generic', 'openbao-server-tls',
        '-n', $script:OpenBaoNamespace,
        ('--from-file=tls.crt=' + $TlsMaterial.ServerCertificatePath),
        ('--from-file=tls.key=' + $TlsMaterial.ServerKeyPath),
        ('--from-file=ca.crt=' + $TlsMaterial.CaCertificatePath)
    )
    Invoke-Checked kubectl $tlsArgs | Out-Null

    $config = @"
ui = false
disable_mlock = true
api_addr = "https://$script:OpenBaoServiceDns`:8200"
listener "tcp" {
  address = "[::]:8200"
  tls_cert_file = "/openbao/userconfig/openbao-server-tls/tls.crt"
  tls_key_file = "/openbao/userconfig/openbao-server-tls/tls.key"
  tls_client_ca_file = "/openbao/userconfig/openbao-server-tls/ca.crt"
  tls_min_version = "tls12"
}
storage "file" {
  path = "/openbao/data"
}
"@
    $configPath = Join-Path ([System.IO.Path]::GetTempPath()) ("openbao-config-" + [Guid]::NewGuid().ToString('N') + ".hcl")
    try {
        Set-Content -LiteralPath $configPath -Value $config -Encoding ascii
        Invoke-Checked kubectl @(
            'create', 'configmap', 'hexalith-keys-config',
            '-n', $script:OpenBaoNamespace,
            ('--from-file=extraconfig-from-values.hcl=' + $configPath)) | Out-Null
    }
    finally {
        if (Test-Path -LiteralPath $configPath) {
            Remove-Item -LiteralPath $configPath -Force
        }
    }

    $manifest = @"
apiVersion: v1
kind: Service
metadata:
  name: hexalith-keys
  namespace: $script:OpenBaoNamespace
  labels:
    app.kubernetes.io/name: hexalith-keys
spec:
  type: ClusterIP
  selector:
    app.kubernetes.io/name: hexalith-keys
  ports:
    - name: https
      port: 8200
      targetPort: 8200
---
apiVersion: apps/v1
kind: Deployment
metadata:
  name: hexalith-keys
  namespace: $script:OpenBaoNamespace
  labels:
    app.kubernetes.io/name: hexalith-keys
spec:
  replicas: 1
  selector:
    matchLabels:
      app.kubernetes.io/name: hexalith-keys
  template:
    metadata:
      labels:
        app.kubernetes.io/name: hexalith-keys
    spec:
      automountServiceAccountToken: false
      securityContext:
        runAsNonRoot: true
        runAsUser: 100
        runAsGroup: 1000
        fsGroup: 1000
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: openbao
          image: $Image
          imagePullPolicy: IfNotPresent
          command: ["bao", "server", "-config=/openbao/config/extraconfig-from-values.hcl"]
          ports:
            - name: https
              containerPort: 8200
          env:
            - name: BAO_ADDR
              value: https://127.0.0.1:8200
            - name: BAO_CACERT
              value: /openbao/userconfig/openbao-server-tls/ca.crt
          readinessProbe:
            tcpSocket:
              port: 8200
            initialDelaySeconds: 2
            periodSeconds: 2
            failureThreshold: 30
          livenessProbe:
            tcpSocket:
              port: 8200
            initialDelaySeconds: 10
            periodSeconds: 10
            failureThreshold: 6
          securityContext:
            allowPrivilegeEscalation: false
            capabilities:
              drop: ["ALL"]
            readOnlyRootFilesystem: true
          volumeMounts:
            - name: config
              mountPath: /openbao/config
              readOnly: true
            - name: tls
              mountPath: /openbao/userconfig/openbao-server-tls
              readOnly: true
            - name: data
              mountPath: /openbao/data
      volumes:
        - name: config
          configMap:
            name: hexalith-keys-config
        - name: tls
          secret:
            secretName: openbao-server-tls
            defaultMode: 288
            items:
              - key: tls.crt
                path: tls.crt
              - key: tls.key
                path: tls.key
              - key: ca.crt
                path: ca.crt
        - name: data
          emptyDir: {}
"@
    $manifest | & kubectl apply -f - | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw 'Failed to apply the disposable OpenBao Service/Deployment.'
    }

    Invoke-Checked kubectl @(
        'rollout', 'status', 'deployment/hexalith-keys',
        '-n', $script:OpenBaoNamespace, '--timeout=180s') | Out-Null
}

function Initialize-DisposableOpenBao {
    param([Parameter(Mandatory)][string]$CaPem)

    Set-VerificationStage 'openbao-initialize'
    $init = Invoke-OpenBaoPodRaw @('operator', 'init', '-key-shares=1', '-key-threshold=1', '-format=json')
    if ($init.ExitCode -ne 0) {
        throw "OpenBao initialize failed at stage openbao-initialize (exit $($init.ExitCode))."
    }

    try {
        $initJson = $init.Output | ConvertFrom-Json
    }
    catch {
        throw 'OpenBao initialize returned non-JSON output; refusing to continue.'
    }

    # CLI -format=json emits unseal_keys_b64 (not the HTTP API's keys_base64).
    $rootToken = [string]$initJson.root_token
    $unsealKeys = @($initJson.unseal_keys_b64)
    $unsealKey = if ($unsealKeys.Count -gt 0) { [string]$unsealKeys[0] } else { '' }
    if ([string]::IsNullOrWhiteSpace($rootToken) -or [string]::IsNullOrWhiteSpace($unsealKey)) {
        throw 'OpenBao initialize did not return a root token and unseal_keys_b64[0].'
    }
    Register-OpenBaoRedactionSecret $rootToken
    Register-OpenBaoRedactionSecret $unsealKey

    Set-VerificationStage 'openbao-unseal'
    $unsealPayload = @{ key = $unsealKey } | ConvertTo-Json -Compress
    $unseal = Invoke-OpenBaoPodRaw @('write', '-format=json', 'sys/unseal', '-') -Payload $unsealPayload
    if ($unseal.ExitCode -ne 0) {
        throw "OpenBao unseal failed at stage openbao-unseal (exit $($unseal.ExitCode))."
    }

    Set-VerificationStage 'openbao-enable-kv'
    $mount = Invoke-OpenBaoPodRaw @('secrets', 'enable', '-path=secret', 'kv-v2') -Token $rootToken
    if ($mount.ExitCode -ne 0 -and $mount.Output -notmatch 'path is already in use') {
        throw "OpenBao KV v2 mount failed at stage openbao-enable-kv (exit $($mount.ExitCode))."
    }

    return [ordered]@{
        RootToken = $rootToken
        CaPem = $CaPem
    }
}

function Install-OpenBaoReadPolicy {
    param(
        [Parameter(Mandatory)][string]$RootToken,
        [Parameter(Mandatory)][string]$PolicyName,
        [Parameter(Mandatory)][string]$Prefix
    )

    $policy = @"
path "secret/data/$Prefix/*" {
  capabilities = ["read"]
}
"@
    $write = Invoke-OpenBaoPodRaw @('policy', 'write', $PolicyName, '-') -Token $RootToken -Payload $policy
    if ($write.ExitCode -ne 0) {
        throw "OpenBao policy '$PolicyName' installation failed (exit $($write.ExitCode))."
    }
}

function Set-OpenBaoSecretMap {
    param(
        [Parameter(Mandatory)][string]$RootToken,
        [Parameter(Mandatory)][string]$Prefix,
        [Parameter(Mandatory)][string]$SecretName,
        [Parameter(Mandatory)][hashtable]$Fields
    )

    $values = @{}
    foreach ($key in $Fields.Keys) {
        $value = [string]$Fields[$key]
        Register-OpenBaoRedactionSecret $value
        $values[$key] = $value
    }
    $payload = $values | ConvertTo-Json -Compress
    $put = Invoke-OpenBaoPodRaw @('kv', 'put', '-mount=secret', "$Prefix/$SecretName", '-') `
        -Token $RootToken -Payload $payload
    if ($put.ExitCode -ne 0) {
        throw "OpenBao seed of '$Prefix/$SecretName' failed (exit $($put.ExitCode))."
    }
}

function New-OpenBaoScopedToken {
    param(
        [Parameter(Mandatory)][string]$RootToken,
        [Parameter(Mandatory)][string]$PolicyName
    )

    $create = Invoke-OpenBaoPodRaw @(
        'token', 'create',
        '-policy', $PolicyName,
        '-orphan',
        '-no-default-policy',
        '-ttl=24h',
        '-explicit-max-ttl=24h',
        '-format=json'
    ) -Token $RootToken
    if ($create.ExitCode -ne 0) {
        throw "OpenBao scoped token creation for '$PolicyName' failed (exit $($create.ExitCode))."
    }
    try {
        $createJson = $create.Output | ConvertFrom-Json
    }
    catch {
        throw "OpenBao scoped token creation for '$PolicyName' returned non-JSON output at stage openbao-scoped-tokens."
    }
    $token = [string]$createJson.auth.client_token
    if ([string]::IsNullOrWhiteSpace($token)) {
        throw "OpenBao scoped token creation for '$PolicyName' returned an empty token."
    }
    Register-OpenBaoRedactionSecret $token
    return $token
}

function Assert-OpenBaoAclDenial {
    param(
        [Parameter(Mandatory)]$Result,
        [Parameter(Mandatory)][string]$Context
    )

    if ($Result.ExitCode -eq 0) {
        throw "$Context unexpectedly succeeded (fail-closed broken)."
    }

    $text = [string]$Result.Output
    if ($text -notmatch '(?i)permission denied|not authorized|permission to perform|access denied|\b403\b') {
        $detail = if (Get-Command Protect-EvidenceText -ErrorAction SilentlyContinue) {
            Protect-EvidenceText $text
        }
        else {
            'redacted non-ACL diagnostic'
        }
        throw "$Context failed with a non-ACL error (exit $($Result.ExitCode)); refusing to treat transport/CLI failure as isolation success. $detail"
    }
}

function Assert-OpenBaoPrefixIsolation {
    param(
        [Parameter(Mandatory)][string]$RuntimeToken,
        [Parameter(Mandatory)][string]$AccessToken
    )

    Set-VerificationStage 'openbao-access-isolation'

    $runtimeAllowed = Invoke-OpenBaoPodRaw @(
        'kv', 'get', '-mount=secret', '-field=password', "$script:OpenBaoRuntimePrefix/redis-secret") -Token $RuntimeToken
    if ($runtimeAllowed.ExitCode -ne 0) {
        throw 'Runtime OpenBao identity could not read the allow-listed runtime redis-secret password field.'
    }
    Register-OpenBaoRedactionSecret $runtimeAllowed.Output.Trim()

    $runtimeDenied = Invoke-OpenBaoPodRaw @(
        'kv', 'get', '-mount=secret', '-field=access-telemetry-marker-key',
        "$script:OpenBaoAccessPrefix/access-telemetry-marker-key") -Token $RuntimeToken
    Assert-OpenBaoAclDenial -Result $runtimeDenied -Context 'Runtime OpenBao identity cross-prefix access-telemetry read'

    $accessAllowed = Invoke-OpenBaoPodRaw @(
        'kv', 'get', '-mount=secret', '-field=access-telemetry-marker-key',
        "$script:OpenBaoAccessPrefix/access-telemetry-marker-key") -Token $AccessToken
    if ($accessAllowed.ExitCode -ne 0) {
        throw 'Access-telemetry OpenBao identity could not read its allow-listed marker secret.'
    }
    Register-OpenBaoRedactionSecret $accessAllowed.Output.Trim()

    $accessDenied = Invoke-OpenBaoPodRaw @(
        'kv', 'get', '-mount=secret', '-field=password',
        "$script:OpenBaoRuntimePrefix/redis-secret") -Token $AccessToken
    Assert-OpenBaoAclDenial -Result $accessDenied -Context 'Access-telemetry OpenBao identity cross-prefix runtime read'
}

function Publish-OpenBaoBootstrapSecrets {
    param(
        [Parameter(Mandatory)][string]$ApplicationNamespace,
        [Parameter(Mandatory)][string]$RuntimeToken,
        [Parameter(Mandatory)][string]$AccessToken,
        [Parameter(Mandatory)][string]$CaPem,
        [Parameter(Mandatory)][hashtable]$Ownership
    )

    Set-VerificationStage 'openbao-bootstrap-secrets'
    $tempRoot = New-OpenBaoPrivateTempDirectory -Prefix 'openbao-bootstrap-'
    try {
        $caPath = Join-Path $tempRoot 'ca.pem'
        $runtimeTokenPath = Join-Path $tempRoot 'runtime.token'
        $accessTokenPath = Join-Path $tempRoot 'access.token'
        Write-OpenBaoPrivateFile -Path $caPath -Value $CaPem
        Write-OpenBaoPrivateFile -Path $runtimeTokenPath -Value $RuntimeToken
        Write-OpenBaoPrivateFile -Path $accessTokenPath -Value $AccessToken

        foreach ($pair in @(
                @{ Name = 'openbao-runtime-bootstrap'; TokenPath = $runtimeTokenPath },
                @{ Name = 'openbao-access-telemetry-bootstrap'; TokenPath = $accessTokenPath }
            )) {
            # Create only. An existing Secret belongs to another owner.
            $arguments = @(
                'create', 'secret', 'generic', $pair.Name,
                '--namespace', $ApplicationNamespace, '--request-timeout=15s',
                ('--from-file=token=' + $pair.TokenPath),
                ('--from-file=ca.pem=' + $caPath))
            $createOutput = @(& kubectl @arguments 2>&1)
            if ($LASTEXITCODE -ne 0) {
                # Keep the API status reason without recording a response that may
                # echo encoded Secret fields.
                $reason = [regex]::Match(($createOutput -join ' '), '\((AlreadyExists|Forbidden|Unauthorized|Timeout|ServerTimeout)\)')
                $detail = if ($reason.Success) { ", $($reason.Groups[1].Value)" } else { '' }
                throw "Failed to create bootstrap Secret/$($pair.Name) (exit $LASTEXITCODE$detail)."
            }
            $Ownership.BootstrapSecrets.Add($pair.Name)
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempRoot) {
            Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Invoke-DisposableOpenBaoBootstrap {
    param(
        [Parameter(Mandatory)][string]$ApplicationNamespace,
        [Parameter(Mandatory)][string]$ClusterName,
        [Parameter(Mandatory)][string]$EvidencePath,
        [Parameter(Mandatory)][hashtable]$Ownership,
        [string]$Image = $script:OpenBaoPinnedImage
    )

    Assert-DisposableClusterContext $ClusterName -RefusalPrefix 'Refusing to stage disposable OpenBao'
    Set-VerificationStage 'openbao-bootstrap'

    if ($Image -cne $script:OpenBaoPinnedImage) {
        throw "OPENBAO image argument '$Image' does not match the immutable pinned image '$script:OpenBaoPinnedImage'."
    }
    $Image = $script:OpenBaoPinnedImage

    $workDirectory = New-OpenBaoPrivateTempDirectory -Prefix 'openbao-verify-'
    $bootstrapRecord = [ordered]@{
        schemaVersion = 1
        image = $Image
        endpoint = "https://$script:OpenBaoServiceDns`:8200"
        tlsVerify = $true
        skipVerify = $false
        runtimePrefix = $script:OpenBaoRuntimePrefix
        accessTelemetryPrefix = $script:OpenBaoAccessPrefix
        runtimePolicy = $script:OpenBaoRuntimePolicy
        accessTelemetryPolicy = $script:OpenBaoAccessPolicy
        stages = @()
        seededSecretNames = @{
            runtime = @()
            accessTelemetry = @()
        }
        isolation = [ordered]@{
            runtimeAllowed = $false
            runtimeDeniedCrossPrefix = $false
            accessAllowed = $false
            accessDeniedCrossPrefix = $false
        }
        bootstrapSecretNames = @('openbao-runtime-bootstrap', 'openbao-access-telemetry-bootstrap')
        bootstrapSecretKeys = @('token', 'ca.pem')
    }

    try {
        $tls = New-OpenBaoTlsMaterial -WorkDirectory $workDirectory
        Deploy-DisposableOpenBaoService -TlsMaterial $tls -Image $Image -Ownership $Ownership
        $bootstrapRecord.stages += 'service-ready'

        $session = Initialize-DisposableOpenBao -CaPem $tls.CaPem
        $bootstrapRecord.stages += @('initialized', 'unsealed', 'kv-v2')

        Set-VerificationStage 'openbao-policies'
        Install-OpenBaoReadPolicy -RootToken $session.RootToken -PolicyName $script:OpenBaoRuntimePolicy -Prefix $script:OpenBaoRuntimePrefix
        Install-OpenBaoReadPolicy -RootToken $session.RootToken -PolicyName $script:OpenBaoAccessPolicy -Prefix $script:OpenBaoAccessPrefix
        $bootstrapRecord.stages += 'policies'

        Set-VerificationStage 'openbao-seed'
        $markerValue = 'verification-access-telemetry-marker'
        Register-OpenBaoRedactionSecret $markerValue

        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoRuntimePrefix -SecretName 'redis-secret' -Fields @{
            password = 'verification-redis-password'
            'falkordb-password' = 'verification-falkordb-password'
        }
        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoRuntimePrefix -SecretName 'llm-secret' -Fields @{
            OPENAI_API_KEY = 'verification-openai-key'
        }
        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoRuntimePrefix -SecretName 'google-embedding-api-key' -Fields @{
            'google-embedding-api-key' = 'verification-google-key'
        }
        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoRuntimePrefix -SecretName 'memories-embedding-client-secret' -Fields @{
            'memories-embedding-client-secret' = 'verification-embedding-secret'
        }
        $bootstrapRecord.seededSecretNames.runtime = @(
            'redis-secret', 'llm-secret', 'google-embedding-api-key', 'memories-embedding-client-secret'
        )

        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoAccessPrefix -SecretName 'redis-secret' -Fields @{
            password = 'verification-redis-password'
        }
        Set-OpenBaoSecretMap -RootToken $session.RootToken -Prefix $script:OpenBaoAccessPrefix -SecretName 'access-telemetry-marker-key' -Fields @{
            'access-telemetry-marker-key' = $markerValue
        }
        $bootstrapRecord.seededSecretNames.accessTelemetry = @('redis-secret', 'access-telemetry-marker-key')
        $bootstrapRecord.stages += 'seeded'

        Set-VerificationStage 'openbao-scoped-tokens'
        $runtimeToken = New-OpenBaoScopedToken -RootToken $session.RootToken -PolicyName $script:OpenBaoRuntimePolicy
        $accessToken = New-OpenBaoScopedToken -RootToken $session.RootToken -PolicyName $script:OpenBaoAccessPolicy
        $bootstrapRecord.stages += 'scoped-tokens'

        Assert-OpenBaoPrefixIsolation -RuntimeToken $runtimeToken -AccessToken $accessToken
        $bootstrapRecord.isolation.runtimeAllowed = $true
        $bootstrapRecord.isolation.runtimeDeniedCrossPrefix = $true
        $bootstrapRecord.isolation.accessAllowed = $true
        $bootstrapRecord.isolation.accessDeniedCrossPrefix = $true
        $bootstrapRecord.stages += 'isolation-verified'

        Publish-OpenBaoBootstrapSecrets `
            -ApplicationNamespace $ApplicationNamespace `
            -RuntimeToken $runtimeToken `
            -AccessToken $accessToken `
            -CaPem $session.CaPem `
            -Ownership $Ownership
        $bootstrapRecord.stages += 'bootstrap-secrets'

        Set-VerificationStage 'openbao-revoke-root'
        $revoke = Invoke-OpenBaoPodRaw @('token', 'revoke', '-self') -Token $session.RootToken
        if ($revoke.ExitCode -ne 0) {
            throw "OpenBao root-token revoke failed at stage openbao-revoke-root (exit $($revoke.ExitCode))."
        }
        $bootstrapRecord.stages += 'root-revoked'

        $bootstrapRecord | ConvertTo-Json -Depth 6 |
            Set-Content -LiteralPath (Join-Path $EvidencePath 'openbao-bootstrap.json') -Encoding utf8
        Write-Host 'Disposable TLS OpenBao staged, seeded, and bootstrap Secrets published.'
    }
    catch {
        $failureStage = $script:verificationStage
        $failure = Protect-EvidenceText $_.Exception.Message
        try {
            $bootstrapRecord.errorStage = $failureStage
            $bootstrapRecord.error = $failure
            $bootstrapRecord | ConvertTo-Json -Depth 6 |
                Set-Content -LiteralPath (Join-Path $EvidencePath 'openbao-bootstrap.json') -Encoding utf8
        }
        catch {
            Write-Warning "Unable to persist OpenBao bootstrap evidence: $(Protect-EvidenceText $_.Exception.Message)"
        }
        throw "Disposable OpenBao bootstrap failed at stage ${failureStage}: $failure"
    }
    finally {
        if (Test-Path -LiteralPath $workDirectory) {
            Remove-Item -LiteralPath $workDirectory -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

function Remove-DisposableOpenBao {
    param(
        [Parameter(Mandatory)][string]$ApplicationNamespace,
        [Parameter(Mandatory)][string]$ClusterName,
        [Parameter(Mandatory)][hashtable]$Ownership
    )

    if (-not $Ownership.NamespaceCreated -and $Ownership.BootstrapSecrets.Count -eq 0) {
        return
    }

    Assert-DisposableClusterContext $ClusterName -RefusalPrefix 'Refusing to clean up disposable OpenBao'
    $failures = @()
    foreach ($name in @($Ownership.BootstrapSecrets.ToArray())) {
        try {
            Invoke-Checked kubectl @('delete', 'secret', $name, '-n', $ApplicationNamespace,
                '--ignore-not-found', '--timeout=45s', '--request-timeout=50s') | Out-Null
            [void]$Ownership.BootstrapSecrets.Remove($name)
        }
        catch {
            $failures += "Secret/$name"
        }
    }
    if ($Ownership.NamespaceCreated) {
        try {
            Invoke-Checked kubectl @('delete', 'namespace', $script:OpenBaoNamespace,
                '--ignore-not-found', '--timeout=45s', '--request-timeout=50s') | Out-Null
            $Ownership.NamespaceCreated = $false
        }
        catch {
            $failures += "Namespace/$script:OpenBaoNamespace"
        }
    }
    if ($failures.Count -gt 0) {
        throw "Failed to clean up disposable OpenBao resources: $($failures -join ', ')."
    }
}
