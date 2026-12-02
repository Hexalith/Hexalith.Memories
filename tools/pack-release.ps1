[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Version,

    [string]$OutputDirectory = "artifacts/packages/release",

    [string]$Configuration = "Release",

    [string]$ContainerOutputDirectory = "artifacts/containers/release",

    [string]$DeploymentOutputPath = "artifacts/deployment/hexalith-memories-production.yaml",

    [switch]$PackageOnly,
    [switch]$PrivateConsumerValidation,

    [string]$PowerShellExecutable = "pwsh"
)

$ErrorActionPreference = 'Stop'

function Invoke-ReleaseBuild {
    param([string[]]$Arguments, [string]$FailureMessage)

    $publicationCredentials = @(
        'GITHUB_TOKEN', 'GH_TOKEN', 'CR_PAT', 'NUGET_API_KEY',
        'HEXALITH_ZOT_USERNAME', 'HEXALITH_ZOT_API_KEY',
        'ACTIONS_ID_TOKEN_REQUEST_TOKEN', 'ACTIONS_ID_TOKEN_REQUEST_URL'
    )
    $credentials = @(Get-ChildItem Env: | Where-Object { $_.Name -in $publicationCredentials })
    try {
        foreach ($credential in $credentials) {
            [Environment]::SetEnvironmentVariable($credential.Name, [NullString]::Value)
        }
        # Keep the native output on PowerShell streams so callers can redirect it.
        & dotnet @Arguments --disable-build-servers
        if ($LASTEXITCODE -ne 0) {
            throw $FailureMessage
        }
    }
    finally {
        foreach ($credential in $credentials) {
            [Environment]::SetEnvironmentVariable($credential.Name, $credential.Value)
        }
    }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$inventoryPath = Join-Path $repoRoot "tools/release-packages.json"
$outputPath = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory
}
else {
    Join-Path $repoRoot $OutputDirectory
}

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' is not a valid semantic version."
}

$privateArtifacts = $null
if ($PrivateConsumerValidation) {
    if (-not $PackageOnly -or $Version -cne '0.0.0-ci-test' -or $Configuration -cne 'Release') {
        throw 'Private consumer validation requires PackageOnly, Release and version 0.0.0-ci-test.'
    }
    if ($OutputDirectory -match '(^|[\\/])\.\.($|[\\/])') {
        throw 'Private consumer output path must not contain parent traversal.'
    }
    $outputPath = [System.IO.Path]::GetFullPath($outputPath, $repoRoot)
    if (Get-Item -LiteralPath $outputPath -Force -ErrorAction SilentlyContinue) {
        throw 'Private consumer output directory must not exist.'
    }
}

Push-Location $repoRoot
try {
    & $PowerShellExecutable -NoLogo -NoProfile -File ./tools/validate-release-packages.ps1
    if ($LASTEXITCODE -ne 0) {
        throw "Project/package inventory validation failed."
    }

    if (-not $PrivateConsumerValidation -and (Test-Path -LiteralPath $outputPath)) {
        Remove-Item -LiteralPath $outputPath -Recurse -Force
    }

    New-Item -ItemType Directory -Path $outputPath | Out-Null

    $inventory = Get-Content -LiteralPath $inventoryPath -Raw | ConvertFrom-Json

    # Single solution-wide build with the release version pinned, so transitive dependency
    # assemblies share a consistent embedded version. Then pack each package without rebuilding.
    Write-Host "Building solution with Version=$Version"
    $buildProperties = @("-p:Version=$Version", "-p:PackageVersion=$Version", '-p:ContinuousIntegrationBuild=true')
    if ($PrivateConsumerValidation) {
        $privateArtifacts = [System.IO.Directory]::CreateTempSubdirectory('hexalith-memories-ci-pack-')
        $buildProperties += @('--artifacts-path', $privateArtifacts.FullName)
    }
    $buildArguments = @('build', 'Hexalith.Memories.slnx', '--configuration', $Configuration) + $buildProperties
    Invoke-ReleaseBuild -Arguments $buildArguments -FailureMessage 'dotnet build failed for Hexalith.Memories.slnx.'

    foreach ($package in @($inventory.packages)) {
        Write-Host "Packing $($package.id)"
        $packArguments = @('pack', $package.project, '--configuration', $Configuration, '--no-build', '--output', $outputPath) + $buildProperties
        Invoke-ReleaseBuild -Arguments $packArguments -FailureMessage "dotnet pack failed for $($package.id)."
    }

    $validationArguments = @('-PackageDirectory', $outputPath, '-Version', $Version)
    if ($PrivateConsumerValidation) {
        $validationArguments += '-PrivateConsumerValidation'
    }
    & $PowerShellExecutable -NoLogo -NoProfile -File ./tools/validate-release-packages.ps1 @validationArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Generated package validation failed."
    }

    if ($PackageOnly) {
        Write-Host "Package-only validation completed successfully."
        return
    }

    & $PowerShellExecutable -NoLogo -NoProfile -File ./tools/publish-containers.ps1 `
        -Version $Version `
        -PublicationContract `
        -OutputDirectory $ContainerOutputDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "Release container preparation failed."
    }

    # The container build freezes setSha256. Record every already-packed byte against
    # that identity before semantic-release can publish either family.
    & python3 ./tools/container-publication-contract.py --phase package-identity --version $Version --package-directory $outputPath
    if ($LASTEXITCODE -ne 0) {
        throw "Pre-publication package identity could not be recorded."
    }

    $containerOutput = if ([System.IO.Path]::IsPathRooted($ContainerOutputDirectory)) {
        $ContainerOutputDirectory
    }
    else {
        Join-Path $repoRoot $ContainerOutputDirectory
    }
    $deploymentOutput = if ([System.IO.Path]::IsPathRooted($DeploymentOutputPath)) {
        $DeploymentOutputPath
    }
    else {
        Join-Path $repoRoot $DeploymentOutputPath
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $deploymentOutput) -Force | Out-Null
    Copy-Item `
        -LiteralPath (Join-Path $containerOutput "production-deployment.yaml") `
        -Destination $deploymentOutput `
        -Force
}
finally {
    Pop-Location
    if ($null -ne $privateArtifacts) {
        $privateArtifacts.Delete($true)
    }
}
