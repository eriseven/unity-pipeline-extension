param([switch]$OnlyTimeout, [string]$ReleaseExe, [string]$DebugExe, [string]$LegacyDebug, [switch]$OnlyFaults,
    [string[]]$FaultCases=@('old-to-new','new-to-old','precheck','exit','lost','stall','hide',
        'zero','nonchild','foreign','disabled','hidden','changed','expired','invoke'))
# Use the debug-only allowlist for UpeTestHost. Release builds accept Unity Editor only.
$ErrorActionPreference = 'Stop'
$cli = "$PSScriptRoot/UnityDialog/src/Cli/bin/Debug/net10.0-windows/unity-dialog.exe"
if ($DebugExe) { $cli = (Resolve-Path $DebugExe).Path }
$testApp = "$PSScriptRoot/UnityDialog/tests/Host/bin/Debug/net10.0-windows/UpeTestHost.exe"
function Invoke-HostCheck([int]$expected, [string[]]$parameters) {
    $out = & $cli @parameters --json
    if ($LASTEXITCODE -ne $expected) { throw "Expected $expected, got $LASTEXITCODE. $(($out | ConvertFrom-Json).code)" }
    $schema = if ($expected -notin 0,7) { 'dialog-error' } elseif ($parameters[0] -eq 'answer') { 'dialog-answer' } else { 'dialog-list' }
    if (!(Test-Json -Json $out -SchemaFile "$PSScriptRoot/../contracts/v1/$schema.schema.json")) { throw $schema }
    $out | ConvertFrom-Json -ErrorAction Stop
}
function Get-HostDialog($process, $title) {
    $snapshot = Invoke-HostCheck 0 @('wait','--pid',$process.Id,'--timeout',5)
    if ($snapshot.target.pid -ne $process.Id -or $snapshot.dialogs.Count -ne 1 -or
        $snapshot.dialogs[0].title -ne $title -or !$snapshot.dialogs[0].topmost -or
        $snapshot.dialogs[0].message -notlike '*question*' -or $snapshot.dialogs[0].buttons.Count -ne 2) {
        throw "Unexpected host PID $($process.Id)"
    }
    $snapshot.dialogs[0]
}
function Get-CancelId($dialog) {
    $buttons = @($dialog.buttons | Where-Object { $_.label -in 'Cancel','取消' })
    if ($buttons.Count -ne 1) { throw 'Expected a unique Cancel action' }
    $buttons[0].buttonId
}
if ($OnlyFaults -and !$LegacyDebug) { throw 'Legacy Debug required' }
if (!$OnlyFaults) {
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
    if ($result.code -ne 'FOLLOWUP_DIALOG' -or !$result.dispatched -or $result.verified) { throw 'No follow-up' }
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
    $idle = Invoke-HostCheck 6 @('wait','--pid',$first.Id,'--timeout',1)
    if ($idle.code -ne 'WAIT_TIMEOUT' -or $idle.dispatched -ne $false -or $idle.verified) { throw 'Idle wait' }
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
if ($result.code -ne 'UNKNOWN_OUTCOME' -or $null -ne $result.dispatched -or $result.verified) {throw 'Expected an uncertain dispatch'}
$deadline = [datetime]::UtcNow.AddSeconds(15)
while ('resumed' -notin (Get-Content $log) -and [datetime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200 }
$null = Invoke-HostCheck 3 $action
if ($slow.HasExited -or ((Get-Content $log) -join ',') -ne 'ready,cancel,resumed') {throw 'Expected exactly one Cancel'}
Write-Output 'PASS D07 stalled native handler, bounded UNKNOWN_OUTCOME, exactly one Cancel, replay rejected'
}

# Cross-version tests use the original, frozen Debug CLI (Release never accepts hosts).
if ($LegacyDebug -and !$OnlyTimeout) {
    if (!$DebugExe -or !$ReleaseExe) { throw 'Pass both AOT executables' }
    foreach ($mode in $FaultCases) {
        $buttonTest = $mode -in 'zero','nonchild','foreign','disabled','hidden','changed','expired','invoke'
        $previousProbe = $env:UPE_BUTTON_TEST
        $fixture = if ($mode -eq 'hide') { 'hide' } else { 'manual' }
        $p = Start-Process $testApp -WindowStyle Hidden -ArgumentList $fixture -PassThru
        $log = Join-Path (Split-Path $testApp) "slow-$($p.Id).log"
        try {
            if ($buttonTest -and $mode -ne 'changed') { $env:UPE_BUTTON_TEST="$($p.Id):$mode" }
            $cli = if ($mode -in 'old-to-new','changed') { $LegacyDebug } else { $DebugExe }
            $dialog = Get-HostDialog $p 'UPE Test'
            if ((Get-Content $log -Raw).Trim() -ne 'ready') { throw 'Fixture not ready' }
            $cli = if ($mode -eq 'new-to-old') { $LegacyDebug } else { $DebugExe }
            $action = @('answer',$dialog.dialogId,'--pid',$p.Id,'--button-id',(Get-CancelId $dialog))
            if ($buttonTest) {
                $enabled = $mode -in 'changed','expired','invoke'
                if (($dialog.buttons.buttonId -join ',') -ne 'b0,b1' -or
                    @($dialog.buttons | Where-Object { $_.enabled -ne $enabled }).Count) {
                    throw "$mode expected enabled=$enabled got $($dialog.buttons.enabled)"
                }
                if ($mode -eq 'changed') { $env:UPE_BUTTON_TEST="$($p.Id):hidden" }
                $success = $mode -eq 'invoke'
                $expected = if ($success) { 'ready,cancel' } else { 'ready' }
                $code = switch ($mode) {
                    'changed' { 'STALE_TARGET' }
                    'expired' { 'PRECHECK_FAILED' }
                    'invoke'  { 'DIALOG_CLOSED' }
                    default   { 'BUTTON_DISABLED' }
                }
                $answer = Invoke-HostCheck ($success ? 0 : 3) $action
                if ($answer.code -ne $code -or $answer.dispatched -ne $success -or $answer.verified -ne $success) {
                    throw "$mode unexpected $($answer.code)"
                }
                Write-Output "$mode enabled=$enabled dispatched=$($answer.dispatched) verified=$($answer.verified)"
            } elseif ($mode -like '*-to-*') {
                $denied = Invoke-HostCheck 4 @('answer',$dialog.dialogId,'--pid',$p.Id,'--label','OK')
                if ($denied.code -ne 'CONFIRMATION_REQUIRED' -or $denied.dispatched -ne $false) { throw 'risk' }
                $answer = Invoke-HostCheck 0 $action
                if (!$answer.dispatched -or !$answer.verified -or $answer.code -ne 'DIALOG_CLOSED') { throw $mode }
                $expected='ready,cancel'
            } elseif ($mode -eq 'precheck') {
                $env:UPE_HOST_FAULT=$mode
                $answer = Invoke-HostCheck 3 $action
                if ($answer.code -ne 'PRECHECK_FAILED' -or $answer.dispatched -ne $false -or $answer.verified) { throw $mode }
                # The dialog is still open. Only the shared receipt can reject this legacy sender.
                $cli=$LegacyDebug
                if ((Invoke-HostCheck 3 $action).code -ne 'STALE_TARGET') { throw 'receipt' }
                $event=[Threading.EventWaitHandle]::OpenExisting("Upe.Test.Close.$($p.Id)")
                try { $null=$event.Set() } finally { $event.Dispose() }
                Start-Sleep -Milliseconds 400
                if ((Invoke-HostCheck 0 @('list','--pid',$p.Id)).dialogs.Count) { throw 'manual close' }
                $expected='ready,manual'
            } elseif ($mode -eq 'stall') {
                $info=[Diagnostics.ProcessStartInfo]::new($DebugExe)
                $info.RedirectStandardOutput=$true
                $info.UseShellExecute=$false
                $info.CreateNoWindow=$true
                $info.Environment['UPE_HOST_FAULT']='stall'
                foreach ($value in $action) { $info.ArgumentList.Add($value) }
                $watch=[Diagnostics.Stopwatch]::StartNew()
                $sender=[Diagnostics.Process]::Start($info)
                $response=$sender.StandardOutput.ReadToEndAsync()
                Start-Sleep -Seconds 3
                $cli=$LegacyDebug
                $busy=Invoke-HostCheck 3 $action
                if ($busy.code -ne 'BUSY' -or $busy.dispatched -ne $false) { throw 'cross-process mutex' }
                if (!$sender.WaitForExit(10000) -or $sender.ExitCode -ne 6 -or ($watch.Elapsed.TotalSeconds -lt 8.9 -or $watch.Elapsed.TotalSeconds -gt 13)) { throw 'watchdog' }
                $answer=$response.Result | ConvertFrom-Json
                $sender.Dispose()
                Write-Output "watchdog=$($watch.ElapsedMilliseconds)ms concurrent=BUSY"
                Start-Sleep -Seconds 10 # Even a surviving stalled worker would have fired now.
                $expected='ready'
            } else {
                $env:UPE_HOST_FAULT=$mode
                $answer=Invoke-HostCheck 6 $action
                $expected='ready,cancel'
            }
            if ($mode -in 'exit','lost','stall','hide' -and ($answer.code -ne 'UNKNOWN_OUTCOME' -or
                $null -ne $answer.dispatched -or $answer.verified -ne $false)) { throw $mode }
            if ($p.HasExited -or ((Get-Content $log) -join ',') -ne $expected) { throw "Unexpected host calls $mode" }
            Write-Output "PASS $mode $($answer.code) log=$expected pid=$($p.Id)"
        } finally {
            $env:UPE_BUTTON_TEST=$previousProbe
            $env:UPE_HOST_FAULT=$null
            if (!$p.HasExited) { $p.Kill(); $null=$p.WaitForExit(3000) }
            $p.Dispose()
        }
    }
}
