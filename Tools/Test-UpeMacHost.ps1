# Debug-only fixture for D05-D07. Never pass a real Editor PID to this script.
param([switch]$ReadOnly, [string]$ReleaseExe)
$ErrorActionPreference = 'Stop'
if (!$IsMacOS -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'Arm64') {
    throw 'Run on Apple Silicon.'
}
$root = Split-Path $PSScriptRoot -Parent
$tools = "$PSScriptRoot/UnityDialog"
$out = "$root/artifacts/mac-host-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $out | Out-Null
$debug = "$tools/src/Cli/bin/Debug/net10.0/unity-dialog"
$release = if ($ReleaseExe) { (Resolve-Path -LiteralPath $ReleaseExe).Path }
    else { "$tools/src/Cli/bin/Release/net10.0/osx-arm64/unity-dialog" }
$probe = "$tools/tests/MacHost/bin/Debug/net10.0/MacProbe.dll"
clang -fobjc-arc -Wall -Werror -framework AppKit "$tools/tests/MacHost/main.m" -o "$out/UpeTestHost"
if ($LASTEXITCODE) { throw 'Host compile failed' }
foreach ($project in 'src/Cli/Cli.csproj','tests/MacHost/MacProbe.csproj') {
    dotnet build "$tools/$project" -c Debug -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw "Build failed: $project" }
}
if (!$ReleaseExe) {
    dotnet build "$tools/src/Cli/Cli.csproj" -r osx-arm64 -c Release -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw 'Release build failed' }
}
dotnet $probe --receipts
if ($LASTEXITCODE) { throw 'Cross-process dispatch test failed' }
dotnet $probe --supervisor
if ($LASTEXITCODE) { throw 'Worker supervision test failed' }

function Start-MacFixture([string]$mode) {
    $log = "$out/$mode.log"
    $proc = Start-Process "$out/UpeTestHost" -ArgumentList $mode -RedirectStandardOutput $log -PassThru
    $end = [DateTime]::UtcNow.AddSeconds(5)
    while ('ready' -notin @(Get-Content $log)) {
        if ($proc.HasExited -or [DateTime]::UtcNow -gt $end) { throw "Host not ready: $mode" }
        Start-Sleep -Milliseconds 100
    }
    Start-Sleep -Milliseconds 300
    $proc
}
function Invoke-MacCheck([int]$exitCode, [string]$tool, [string[]]$parameters) {
    $raw = & $tool @parameters --json
    $result = $raw | ConvertFrom-Json
    if ($LASTEXITCODE -ne $exitCode) { throw "Expected $exitCode. Got $LASTEXITCODE $raw" }
    $schema = if ($exitCode -notin 0,7) { 'dialog-error' }
        elseif ($parameters[0] -eq 'answer') { 'dialog-answer' } else { 'dialog-list' }
    if (!(Test-Json -Json $raw -SchemaFile "$root/contracts/v1/$schema.schema.json")) { throw $schema }
    $result
}
function Get-MacDialog($proc, [string]$label = 'UPE Test') {
    $snapshot = Invoke-MacCheck 0 $debug @('wait','--pid',$proc.Id,'--timeout',5)
    $d = $snapshot.dialogs[0]
    if ($snapshot.target.pid -ne $proc.Id -or $snapshot.dialogs.Count -ne 1 -or !$d.topmost -or
        !$d.message.Contains($label) -or !$d.message.Contains('Disposable question') -or
        $d.buttons.Count -ne 2 -or @($d.buttons | Where-Object { $_.label -ceq 'Cancel' -and $_.enabled }).Count -ne 1) {
        throw 'Unexpected test dialog'
    }
    $inspection = Invoke-MacCheck 0 $debug @('inspect',$d.dialogId,'--pid',$proc.Id)
    if ($inspection.dialogs[0].dialogId -ne $d.dialogId) { throw 'Unstable identity' }
    $d
}
function Assert-Count([string]$mode,[int]$count) {
    $events = @(Get-Content "$out/$mode.log")
    if ('other' -in $events -or @($events | Where-Object { $_ -eq 'cancel' }).Count -ne $count) {
        throw "Incorrect press count: $mode"
    }
}
function Get-MacFocus([string]$mode) {
    # AppKit can activate a new alert at startup. Observe changes only during the operation.
    $events = @(Get-Content "$out/$mode.log" | Where-Object { $_ -in 'active','inactive' })
    @{ Active = $events[-1] -eq 'active'; Count = @($events | Where-Object { $_ -eq 'active' }).Count }
}
function Assert-NoActivation([string]$mode,$before) {
    if ((Get-MacFocus $mode).Count -ne $before.Count) { throw "Fixture activated during operation: $mode" }
}

$deadline = Start-MacFixture deadline
if (!$deadline.WaitForExit(5000) -or 'deadline' -notin (Get-Content "$out/deadline.log")) { throw 'Host deadline failed' }
Write-Output 'PASS independent host deadline'
$first = Start-MacFixture follow
$initial = Get-MacFocus follow
$rejected = Invoke-MacCheck 3 $release @('list','--pid',$first.Id)
if ($first.HasExited -or $rejected.code -ne 'NOT_FOUND' -or $rejected.dispatched -ne $false) {
    throw 'Release rejection of a live fixture was not verified'
}
Write-Output 'PASS Release rejected fixture'
dotnet $probe $first.Id
$probeCode = $LASTEXITCODE
$doctor = & $debug doctor --json | ConvertFrom-Json
if ($LASTEXITCODE -eq 4 -and $doctor.code -eq 'ACCESS_DENIED' -and $probeCode -eq 4) {
    $denied = Invoke-MacCheck 4 $debug @('list','--pid',$first.Id)
    if ($denied.dispatched -ne $false -or $denied.code -ne 'ACCESS_DENIED') { throw 'Incorrect denial' }
    Assert-Count follow 0
    Assert-NoActivation follow $initial
    Write-Output 'PASS denial. BLOCKED authorized AX cases. Host exits independently.'
    exit 4
}
if ($LASTEXITCODE -or $probeCode -or $doctor.access -ne 'granted') { throw 'Check AX access and resource probe' }
$second = Start-MacFixture sheet
$a = Get-MacDialog $first
$b = Get-MacDialog $second
$null = Invoke-MacCheck 3 $debug @('inspect',$a.dialogId,'--pid',$second.Id)
Assert-Count follow 0
Assert-Count sheet 0
if ($ReadOnly) {
    $idleHost = Start-MacFixture idle
    $empty = Invoke-MacCheck 0 $debug @('list','--pid',$idleHost.Id)
    if ($empty.target.pid -ne $idleHost.Id -or $empty.dialogs.Count) { throw 'Expected idle fixture' }
    $timeout = Invoke-MacCheck 6 $debug @('wait','--pid',$idleHost.Id,'--timeout',1)
    if ($timeout.code -ne 'WAIT_TIMEOUT' -or $timeout.dispatched -ne $false) { throw 'Idle timeout failed' }
    Assert-Count idle 0
    Write-Output 'PASS M1 window, sheet, idle list, wait timeout and zero actions'
    return
}
$action = @('answer',$a.dialogId,'--pid',$first.Id,'--label','Cancel')
$result = Invoke-MacCheck 7 $debug $action
if ($result.code -ne 'FOLLOWUP_DIALOG') { throw 'Missing follow-up' }
$null = Invoke-MacCheck 3 $debug $action
$null = Invoke-MacCheck 0 $debug @('inspect',$b.dialogId,'--pid',$second.Id)
Assert-Count follow 1
Assert-Count sheet 0
$next = Get-MacDialog $first 'UPE Next'
$background = $false
foreach ($entry in @(@($first,$next,'follow'),@($second,$b,'sheet'))) {
    $before = Get-MacFocus $entry[2]
    $answer = Invoke-MacCheck 0 $debug @('answer',$entry[1].dialogId,'--pid',$entry[0].Id,'--label','Cancel')
    if (!$answer.verified -or $entry[0].HasExited) { throw 'Expected closure and live owner' }
    Assert-NoActivation $entry[2] $before
    if (!$before.Active) { $background = $true }
}
if (!$background) { throw 'D07 requires at least one response to an inactive host' }
Assert-Count follow 2
Assert-Count sheet 1
$idle = Invoke-MacCheck 6 $debug @('wait','--pid',$first.Id,'--timeout',1)
if ($idle.code -ne 'WAIT_TIMEOUT') { throw 'Idle timeout failed' }
Write-Output 'PASS D05/D06 isolation, stale token, follow-up, window and sheet'
$slow = Start-MacFixture slow
$dialog = Get-MacDialog $slow
Assert-Count slow 0
$before = Get-MacFocus slow
$unknown = Invoke-MacCheck 6 $debug @('answer',$dialog.dialogId,'--pid',$slow.Id,'--label','Cancel')
if ($unknown.code -ne 'UNKNOWN_OUTCOME' -or $null -ne $unknown.dispatched) { throw 'Uncertain action reported as known' }
Start-Sleep -Seconds 13
Assert-Count slow 1
Assert-NoActivation slow $before
if ('resumed' -notin (Get-Content "$out/slow.log") -or $slow.HasExited) { throw 'Host did not recover' }
Write-Output 'PASS D07 timed out, exactly one dispatch. Hosts exit independently after 45s.'
