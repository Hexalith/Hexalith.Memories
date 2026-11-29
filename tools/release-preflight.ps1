param(
    [string] $RepositoryPath = ".",
    [string] $RemoteName = "origin",
    [string] $TagFormat = 'v${version}',
    [string] $NextVersion,
    [string] $SemanticReleaseDryRunOutputPath,
    [switch] $CheckDestinations,
    [switch] $CheckTerminalTag
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# SemVer 2.0.0 restricts leading zeros in core numbers and numeric prerelease identifiers.
$numericIdentifier = '(?:0|[1-9][0-9]*)'
$prereleaseIdentifier = "(?:$numericIdentifier|[0-9]*[A-Za-z-][0-9A-Za-z-]*)"
$buildIdentifier = '[0-9A-Za-z-]+'
$script:SemverPattern = [regex]::new(
    "\A$numericIdentifier\.$numericIdentifier\.$numericIdentifier" +
    "(?:-$prereleaseIdentifier(?:\.$prereleaseIdentifier)*)?" +
    "(?:\+$buildIdentifier(?:\.$buildIdentifier)*)?\z")
$script:DryRunReportedStaleCheckout = $false

function Invoke-GitCommand {
    param(
        [Parameter(Mandatory)]
        [string[]] $Arguments,

        [int[]] $AllowedExitCodes = @(0)
    )

    $stdoutLines = [System.Collections.Generic.List[string]]::new()
    $stderrLines = [System.Collections.Generic.List[string]]::new()

    foreach ($item in (& git -C $script:ResolvedRepositoryPath @Arguments 2>&1)) {
        if ($item -is [System.Management.Automation.ErrorRecord]) {
            $stderrLines.Add($item.ToString())
        }
        else {
            $stdoutLines.Add([string]$item)
        }
    }

    $exitCode = $LASTEXITCODE
    if ($AllowedExitCodes -notcontains $exitCode) {
        $joinedOutput = (@($stdoutLines) + @($stderrLines)) -join [Environment]::NewLine
        $joinedOutput = $joinedOutput.Trim()
        if ([string]::IsNullOrWhiteSpace($joinedOutput)) {
            $joinedOutput = "<no output>"
        }

        throw "git $($Arguments -join ' ') failed with exit code $exitCode. Output: $joinedOutput"
    }

    [pscustomobject]@{
        ExitCode = $exitCode
        Output = $stdoutLines.ToArray()
        StdErr = $stderrLines.ToArray()
    }
}

function Get-ReleaseTagName {
    param(
        [Parameter(Mandatory)]
        [string] $Version,

        [Parameter(Mandatory)]
        [string] $Format
    )

    $token = '${version}'
    $tokenCount = [regex]::Matches($Format, [regex]::Escape($token)).Count
    if ($tokenCount -ne 1) {
        throw "TagFormat must contain the '$token' token exactly once. Current value: '$Format'."
    }

    $Format.Replace($token, $Version)
}

function Get-SemanticReleaseDryRunOutput {
    if (![string]::IsNullOrWhiteSpace($SemanticReleaseDryRunOutputPath)) {
        if (!(Test-Path -LiteralPath $SemanticReleaseDryRunOutputPath -PathType Leaf)) {
            throw "Semantic-release dry-run output file was not found: $SemanticReleaseDryRunOutputPath"
        }

        return Get-Content -Raw -LiteralPath $SemanticReleaseDryRunOutputPath
    }

    Push-Location -LiteralPath $script:ResolvedRepositoryPath
    try {
        $classificationFlag = [Environment]::GetEnvironmentVariable('HEXALITH_RELEASE_CLASSIFICATION_ONLY')
        try {
            $env:HEXALITH_RELEASE_CLASSIFICATION_ONLY = 'true'
            $output = & npm run release:dry-run --silent 2>&1
            $exitCode = $LASTEXITCODE
        }
        finally {
            if ($null -eq $classificationFlag) {
                Remove-Item Env:HEXALITH_RELEASE_CLASSIFICATION_ONLY -ErrorAction SilentlyContinue
            }
            else {
                $env:HEXALITH_RELEASE_CLASSIFICATION_ONLY = $classificationFlag
            }
        }

        if ($exitCode -ne 0) {
            throw "semantic-release dry-run failed with exit code $exitCode. Inspect the release preflight log and fix semantic-release configuration or repository credentials before publishing."
        }

        $output -join [Environment]::NewLine
    }
    finally {
        Pop-Location
    }
}

function Get-NextReleaseVersionFromDryRun {
    param(
        [Parameter(Mandatory)]
        [string] $DryRunOutput,

        [bool] $AllowBareTerminalRecords = $false
    )

    $ansiEscapePattern = "`e\[[0-?]*[ -/]*[@-~]"
    $normalizedDryRunOutput = [regex]::Replace($DryRunOutput, $ansiEscapePattern, "")
    $semanticReleaseLoggerPrefixPattern = '^\[[^\]\r\n]+\] \[semantic-release\] › ℹ  (?<message>.*)$'
    $nextVersionPrefix = "The next release version is"
    $firstReleaseVersionPrefix = "There is no previous release, the next release version is"
    $versionMarkerPattern = "\A(?:$nextVersionPrefix|$firstReleaseVersionPrefix) (?<version>.*)\z"
    $noReleaseSentence = "There are no relevant changes, so no new version is released."
    $staleCheckoutSentence = "The local branch main is behind the remote one, therefore a new version won't be published."
    $parsedVersions = [System.Collections.Generic.List[string]]::new()
    $malformedVersionMarkers = [System.Collections.Generic.List[string]]::new()
    $noReleaseMatchCount = 0
    $staleCheckoutMatchCount = 0

    foreach ($line in ($normalizedDryRunOutput -split "\r?\n")) {
        $message = $null
        $prefixMatch = [regex]::Match($line, $semanticReleaseLoggerPrefixPattern)
        if ($prefixMatch.Success) {
            $message = $prefixMatch.Groups["message"].Value
        }
        elseif ($AllowBareTerminalRecords) {
            $message = $line
        }

        if ($null -eq $message) {
            continue
        }

        if ($message.StartsWith($nextVersionPrefix, [System.StringComparison]::Ordinal) -or
            $message.StartsWith($firstReleaseVersionPrefix, [System.StringComparison]::Ordinal)) {
            $versionMatch = [regex]::Match($message, $versionMarkerPattern)
            $candidate = $versionMatch.Groups["version"].Value
            if ($versionMatch.Success -and $script:SemverPattern.IsMatch($candidate)) {
                $parsedVersions.Add($candidate)
            }
            else {
                $malformedVersionMarkers.Add($message)
            }
        }
        elseif ($message -ieq $noReleaseSentence) {
            $noReleaseMatchCount++
        }
        elseif ($message -ceq $staleCheckoutSentence) {
            $staleCheckoutMatchCount++
        }
    }

    $distinctVersions = @($parsedVersions | Select-Object -Unique)
    if ($distinctVersions.Count -gt 1) {
        $candidates = $distinctVersions -join ', '
        throw "semantic-release dry-run reported multiple distinct next-release versions ($candidates). The release preflight refuses to choose between them; resolve the semantic-release output before publishing."
    }

    $terminalOutcomes = [System.Collections.Generic.List[string]]::new()
    if ($distinctVersions.Count -eq 1) {
        $terminalOutcomes.Add("next release version $($distinctVersions[0])")
    }

    if ($noReleaseMatchCount -gt 0) {
        $terminalOutcomes.Add("no release")
    }

    if ($staleCheckoutMatchCount -gt 0) {
        $terminalOutcomes.Add("stale checkout")
    }

    if ($malformedVersionMarkers.Count -gt 0) {
        $markers = $malformedVersionMarkers -join "', '"
        $detectedOutcomes = if ($terminalOutcomes.Count -eq 0) { "none" } else { $terminalOutcomes -join ', ' }
        throw "semantic-release dry-run reported malformed next-release marker(s) ('$markers') alongside recognized terminal outcomes: $detectedOutcomes. Expected 'The next release version is <version>' or 'There is no previous release, the next release version is <version>' with a valid semantic version."
    }

    if ($terminalOutcomes.Count -eq 0) {
        throw "semantic-release dry-run completed, but its terminal outcome could not be parsed. Expected exactly one semantic-release logger record (or exact bare fixture record) containing: 'The next release version is <version>', 'There is no previous release, the next release version is <version>', 'There are no relevant changes, so no new version is released.', or 'The local branch main is behind the remote one, therefore a new version won't be published.'."
    }

    if ($terminalOutcomes.Count -gt 1) {
        $outcomes = $terminalOutcomes -join ', '
        throw "semantic-release dry-run reported multiple terminal outcomes ($outcomes). The release preflight requires exactly one recognized outcome before publishing."
    }

    if ($staleCheckoutMatchCount -gt 0) {
        $script:DryRunReportedStaleCheckout = $true
        return $null
    }

    if ($noReleaseMatchCount -gt 0) {
        return $null
    }

    $distinctVersions[0]
}

function Test-LocalTagCollision {
    param([Parameter(Mandatory)][string] $TagRef)

    try {
        $result = Invoke-GitCommand -Arguments @("show-ref", "--verify", "--quiet", $TagRef) -AllowedExitCodes @(0, 1)
    }
    catch {
        [Console]::Error.WriteLine("Local tag-ref probe failed for $TagRef. Inspect the repository ref state and repair the Git error before publishing; tag absence has not been established.")
        throw
    }
    if ($result.ExitCode -eq 0) {
        throw "$TagRef already exists locally. Delete the stale local tag or choose a new semantic-release version before running release publish work."
    }
}

function Test-RemoteTagCollision {
    param(
        [Parameter(Mandatory)]
        [string] $TagRef,

        [Parameter(Mandatory)]
        [string] $Remote,

        [switch] $RequireRemote
    )

    # Git can report a missing remote as exit 2 or 128. Only the regular preflight
    # supports running without a configured remote.
    $remoteResult = Invoke-GitCommand -Arguments @("remote", "get-url", $Remote) -AllowedExitCodes @(0, 2, 128)
    if ($remoteResult.ExitCode -ne 0) {
        if ($RequireRemote) {
            throw "Remote '$Remote' is not configured; tag absence has not been established."
        }
        Write-Warning "Remote '$Remote' is not configured; skipping remote stale-tag check."
        return
    }

    $result = Invoke-GitCommand -Arguments @("ls-remote", "--tags", $Remote, $TagRef)
    foreach ($line in $result.Output) {
        $fields = "$line" -split "\s+"
        if ($fields.Count -lt 2) {
            continue
        }

        $refField = $fields[1].TrimEnd()
        if ($refField -eq $TagRef -or $refField -eq "$TagRef^{}") {
            throw "$TagRef already exists on remote '$Remote'. Delete the stale remote tag only after release-owner review, or choose a new semantic-release version before running release publish work."
        }
    }
}

try {
    $hasNextVersion = $PSBoundParameters.ContainsKey('NextVersion')
    if ($CheckTerminalTag -and (!$hasNextVersion -or $CheckDestinations)) {
        throw '-CheckTerminalTag requires -NextVersion and cannot be combined with -CheckDestinations.'
    }
    if ($hasNextVersion -and !$script:SemverPattern.IsMatch($NextVersion)) {
        throw "NextVersion '$NextVersion' does not match the expected semver shape '<major>.<minor>.<patch>[-prerelease][+build]'. Pass the bare semver value (no leading 'v') or omit -NextVersion to let semantic-release dry-run compute it."
    }

    # Semantic Release invokes verifyReleaseCmd during classification dry-runs. The caller's
    # outer preflight performs the real tag and destination checks after classification.
    if (!$CheckTerminalTag -and $hasNextVersion -and $env:HEXALITH_RELEASE_CLASSIFICATION_ONLY -ceq 'true') {
        Write-Host 'Semantic-release classification only; live release preflight is deferred to the caller.'
        exit 0
    }

    # Force a known LASTEXITCODE baseline so the Invoke-GitCommand wrapper cannot inherit a stale
    # value from a prior step in the same pwsh session if the first git invocation fails to launch.
    $global:LASTEXITCODE = 0

    $repositoryPathGuidance = "RepositoryPath '$RepositoryPath' must name an existing Git working directory. Pass -RepositoryPath <path> with the release checkout directory."
    if ([string]::IsNullOrWhiteSpace($RepositoryPath) -or
        !(Test-Path -LiteralPath $RepositoryPath -PathType Container)) {
        throw $repositoryPathGuidance
    }

    $script:ResolvedRepositoryPath = (Resolve-Path -LiteralPath $RepositoryPath).Path
    try {
        Invoke-GitCommand -Arguments @("rev-parse", "--git-dir") | Out-Null
    }
    catch {
        [Console]::Error.WriteLine($repositoryPathGuidance)
        throw
    }

    $version = $NextVersion
    if (!$hasNextVersion) {
        $dryRunOutput = Get-SemanticReleaseDryRunOutput
        $allowBareTerminalRecords = ![string]::IsNullOrWhiteSpace($SemanticReleaseDryRunOutputPath)
        $version = Get-NextReleaseVersionFromDryRun -DryRunOutput $dryRunOutput -AllowBareTerminalRecords $allowBareTerminalRecords
    }

    if ([string]::IsNullOrWhiteSpace($version)) {
        if ($script:DryRunReportedStaleCheckout) {
            if ($CheckDestinations) {
                throw 'semantic-release dry-run reported a stale checkout; guarded release preflight refuses to treat this as a successful no-release result.'
            }
            Write-Host "semantic-release dry-run reported a stale checkout; release preflight passed with no release or tag check required."
        }
        else {
            Write-Host "semantic-release dry-run reported no release; release preflight passed with no tag check required."
        }

        exit 0
    }

    $tagName = Get-ReleaseTagName -Version $version -Format $TagFormat
    $tagRef = "refs/tags/$tagName"

    Test-LocalTagCollision -TagRef $tagRef
    Test-RemoteTagCollision -TagRef $tagRef -Remote $RemoteName -RequireRemote:$CheckTerminalTag

    if ($CheckDestinations) {
        Push-Location -LiteralPath $script:ResolvedRepositoryPath
        try {
            & python3 ./tools/check-release-destinations.py --version $version
            if ($LASTEXITCODE -ne 0) {
                throw "The external version floor and exact NuGet and image destination absence were not proved for $version."
            }
        }
        finally {
            Pop-Location
        }
    }

    if (!$CheckTerminalTag -and ![string]::IsNullOrWhiteSpace($env:GITHUB_OUTPUT)) {
        Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "next-version=$version"
    }

    Write-Host "No stale release tag found for $tagRef."
    exit 0
}
catch {
    [Console]::Error.WriteLine($_.Exception.ToString())
    [Console]::Error.WriteLine($_.ScriptStackTrace)
    exit 1
}
