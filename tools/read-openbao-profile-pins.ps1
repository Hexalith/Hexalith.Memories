function Read-OpenBaoProfilePins {
    param(
        [string]$Path = (Join-Path $PSScriptRoot '../deploy/openbao/profile-pins.json')
    )

    $pins = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    $digestTag = '\A[0-9]+\.[0-9]+\.[0-9]+@sha256:[a-f0-9]{64}\z'
    $kvPrefix = '\Ahexalith/memories/[a-z-]+\z'
    if ($pins.imageRepository -isnot [string] -or $pins.imageRepository -cne 'quay.io/openbao/openbao' -or
        $pins.developmentTag -isnot [string] -or $pins.developmentTag -cnotmatch $digestTag -or
        $pins.qualificationTag -isnot [string] -or $pins.qualificationTag -cnotmatch $digestTag -or
        $pins.runtimeKvPrefix -isnot [string] -or $pins.runtimeKvPrefix -cnotmatch $kvPrefix -or
        $pins.accessTelemetryKvPrefix -isnot [string] -or $pins.accessTelemetryKvPrefix -cnotmatch $kvPrefix -or
        $pins.runtimeKvPrefix -ceq $pins.accessTelemetryKvPrefix) {
        throw 'OpenBao profile pins require pinned image tags and distinct runtime and access-telemetry KV prefixes.'
    }

    return $pins
}
