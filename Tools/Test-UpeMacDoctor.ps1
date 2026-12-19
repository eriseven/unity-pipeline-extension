# Exercise the published supervisor and worker together, without requiring AX access.
param(
    [Parameter(Mandatory)][string]$Exe,
    [ValidateRange(1,1000)][int]$Count = 100
)
$ErrorActionPreference = 'Stop'
if (!$IsMacOS) { throw 'Run on Apple Silicon.' }
$tool = (Resolve-Path -LiteralPath $Exe).Path
$denied = 0
for ($i = 1; $i -le $Count; $i++) {
    $raw = & $tool doctor --json
    $code = $LASTEXITCODE
    if ($code -notin 0,4 -or @($raw).Count -ne 1) { throw "doctor run $i failed with exit $code" }
    $result = $raw | ConvertFrom-Json
    if ($result.schemaVersion -ne 1 -or $result.platform -ne 'macos' -or
        $result.architecture -ne 'Arm64' -or $result.backend -ne 'macos-ax') {
        throw "Unexpected platform on run $i"
    }
    if ($code -eq 4) {
        if ($result.code -ne 'ACCESS_DENIED' -or $result.access -ne 'denied' -or
            $result.dispatched -ne $false -or $result.verified -ne $false -or $result.status -ne 'error') {
            throw "Invalid access denial on run $i"
        }
        $denied++
    } elseif ($result.access -ne 'granted' -or $result.status -ne 'ok') {
        throw "Invalid access result on run $i"
    }
}
Write-Output "PASS doctor $Count/$Count, denied=$denied, granted=$($Count - $denied)"
