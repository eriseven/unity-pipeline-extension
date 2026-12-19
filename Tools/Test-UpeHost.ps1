param([switch]$OnlyTimeout, [string]$ReleaseExe)
# Use the debug-only allowlist for UpeTestHost. Release builds accept Unity Editor only.
$ErrorActionPreference = 'Stop'
$cli = "$PSScriptRoot/UnityDialog/src/Cli/bin/Debug/net10.0-windows/unity-dialog.exe"
$testApp = "$PSScriptRoot/UnityDialog/tests/Host/bin/Debug/net10.0-windows/UpeTestHost.exe"
function Invoke-HostCheck([int]$expected, [string[]]$parameters) {
    $out = & $cli @parameters --json
    if ($LASTEXITCODE -ne $expected) { throw "Expected $expected, got $LASTEXITCODE. $out" }
    $schema = if ($expected -notin 0,7) { 'dialog-error' } elseif ($parameters[0] -eq 'answer') { 'dialog-answer' } else { 'dialog-list' }
    if (!(Test-Json -Json $out -SchemaFile "$PSScriptRoot/../contracts/v1/$schema.schema.json")) { throw $schema }
    $out | ConvertFrom-Json -ErrorAction Stop
}
function Get-HostDialog($process, $title) {
    $snapshot = Invoke-HostCheck 0 @('wait','--pid',$process.Id,'--timeout',5)
    if ($snapshot.target.pid -ne $process.Id -or $snapshot.dialogs.Count -ne 1 -or
        $snapshot.dialogs[0].title -ne $title -or !$snapshot.dialogs[0].topmost -or
        $snapshot.dialogs[0].message -notlike '*question*' -or $snapshot.dialogs[0].buttons.Count -ne 2) {
        throw "Unexpected host: $($snapshot | ConvertTo-Json -Depth 6)"
    }
    $snapshot.dialogs[0]
}
function Get-CancelId($dialog) {
    $buttons = @($dialog.buttons | Where-Object { $_.label -in 'Cancel','取消' })
    if ($buttons.Count -ne 1) { throw 'Expected a unique Cancel action' }
    $buttons[0].buttonId
}
if (!$OnlyTimeout) {
    $first = Start-Process -FilePath $testApp -WindowStyle Hidden -ArgumentList follow -PassThru
    $second = Start-Process -FilePath $testApp -WindowStyle Hidden -PassThru
    $a = Get-HostDialog $first 'UPE Test'
    $b = Get-HostDialog $second 'UPE Test'
    if ($ReleaseExe) {
        $raw = & $ReleaseExe list --pid $first.Id --json
        $code = $LASTEXITCODE
        $denied = $raw | ConvertFrom-Json
        if ($first.HasExited -or $code -ne 3 -or $denied.code -ne 'NOT_FOUND' -or
            $denied.dispatched -ne $false -or $denied.verified -ne $false -or
            !(Test-Json -Json $raw -SchemaFile "$PSScriptRoot/../contracts/v1/dialog-error.schema.json")) {
            throw "Release must reject the live test host: $raw"
        }
        Write-Output 'PASS Release rejects live Debug host'
    }
    $null = Invoke-HostCheck 3 @('inspect',$a.dialogId,'--pid',$second.Id)
    $action = @('answer',$a.dialogId,'--pid',$first.Id,'--button-id',(Get-CancelId $a))
    $result = Invoke-HostCheck 7 $action
    if ($result.code -ne 'FOLLOWUP_DIALOG') { throw 'No follow-up' }
    $null = Invoke-HostCheck 3 $action
    $next = Get-HostDialog $first 'UPE Next'
    $unchanged = Invoke-HostCheck 0 @('inspect',$b.dialogId,'--pid',$second.Id)
    if ($unchanged.dialogs[0].title -ne 'UPE Test') { throw 'Other instance changed' }
    Write-Output 'PASS D05/D06 two PIDs, stale ID, follow-up and untouched control'
    foreach ($p in $first,$second) {
        $d = if ($p.Id -eq $first.Id) {$next} else {$b}
        $result = Invoke-HostCheck 0 @('answer',$d.dialogId,'--pid',$p.Id,'--button-id',(Get-CancelId $d))
        if (!$result.verified -or $p.HasExited) { throw 'Failed to verify close' }
    }
    $null = Invoke-HostCheck 6 @('wait','--pid',$first.Id,'--timeout',1)
    Write-Output 'PASS background action and idle wait timeout. Test hosts expire independently after 45s.'
}
$slow = Start-Process -FilePath $testApp -WindowStyle Hidden -ArgumentList slow -PassThru
$log = Join-Path (Split-Path $testApp) "slow-$($slow.Id).log"
$deadline = [datetime]::UtcNow.AddSeconds(5)
while ((!(Test-Path $log) -or 'ready' -notin (Get-Content $log)) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 100 }
if ('ready' -notin (Get-Content $log)) {throw 'Slow host not ready'}
$d = Get-HostDialog $slow 'UPE Test'
$action = @('answer',$d.dialogId,'--pid',$slow.Id,'--button-id',(Get-CancelId $d))
$result = Invoke-HostCheck 6 $action
if ($result.code -ne 'UNKNOWN_OUTCOME' -or $result.dispatched -eq $false) {throw 'Expected an uncertain dispatch'}
$deadline = [datetime]::UtcNow.AddSeconds(15)
while ('resumed' -notin (Get-Content $log) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
$null = Invoke-HostCheck 3 $action
if ($slow.HasExited -or ((Get-Content $log) -join ',') -ne 'ready,cancel,resumed') {throw 'Expected exactly one Cancel'}
Write-Output 'PASS D07 stalled native handler, bounded UNKNOWN_OUTCOME, exactly one Cancel, replay rejected'
