param(
    [Parameter(Mandatory)][string]$DebugExe,
    [Parameter(Mandatory)][string]$LegacyDebug,
    [string[]]$Cases=@('plain','unicode','covered','disabled','password','complex','idle')
)
$ErrorActionPreference = 'Stop'
$app = "$PSScriptRoot/UnityDialog/tests/Host/bin/Debug/net10.0-windows/UpeTestHost.exe"
function Read-Fixture($exe,$process,$arguments,$expected) {
    $out = & $exe @arguments --pid $process.Id --json
    $exit = $LASTEXITCODE
    if ($out -match 'UPE_SYNTHETIC_CANARY') { throw 'Sensitive value exposed' }
    $obj = $out | ConvertFrom-Json
    if ($exit -ne $expected -or $process.HasExited) { throw "Expected $expected, exit=$exit $($obj.code)" }
    if ($exit -and ($obj.dispatched -ne $false -or $obj.verified -ne $false)) { throw 'Dispatch flags' }
    if (!$exit -and $obj.target.pid -ne $process.Id) { throw 'PID mismatch' }
    $obj
}
function ConvertTo-StableSnapshot($response) {
    foreach ($d in $response.dialogs) {
        $claims = [Text.Encoding]::UTF8.GetString([Convert]::FromHexString($d.dialogId)) | ConvertFrom-Json
        if ($claims.Target.Pid -ne $response.target.pid -or "$($claims.Target.Started)" -ne $response.target.session -or
            $claims.Fingerprint -cnotmatch '^[A-F0-9]{64}$' -or
            [math]::Abs([datetimeoffset]::UtcNow.ToUnixTimeMilliseconds()-$claims.Time) -gt 30000) { throw 'Claims' }
        $claims.Time = 0
        $d.dialogId = $claims
    }
    $response | ConvertTo-Json -Compress -Depth 10
}
foreach ($case in $Cases) {
    $p = Start-Process $app -WindowStyle Hidden -PassThru -ArgumentList $case
    $other = if ($case -eq 'plain') { Start-Process $app -WindowStyle Hidden -PassThru -ArgumentList plain }
    $log = Join-Path (Split-Path $app) "slow-$($p.Id).log"
    try {
        Start-Sleep -Milliseconds 1000
        if ($case -ne 'idle' -and (Get-Content $log -First 1) -ne 'ready') { throw 'Not ready' }
        $expected = if ($case -in 'password','complex') {5} else {0}
        $old = Read-Fixture $LegacyDebug $p @('list') $expected
        $new = Read-Fixture $DebugExe $p @('list') $expected
        if ($expected) {
            if ($old.code -ne 'UNSUPPORTED' -or $new.code -ne $old.code) { throw $case }
        } elseif ($case -eq 'idle') {
            foreach ($exe in $LegacyDebug,$DebugExe) {
                if ((Read-Fixture $exe $p @('wait','--timeout','1') 6).code -ne 'WAIT_TIMEOUT') { throw $case }
            }
            if ($old.dialogs.Count -or $new.dialogs.Count) { throw 'Expected idle' }
        } else {
            if (!$new.dialogs.Count -or ($case -eq 'disabled' -and $new.dialogs[0].buttons[0].enabled) -or
                ($case -eq 'unicode' -and !$new.dialogs[0].message.Contains('中文😀')) -or
                ($case -eq 'covered' -and ($new.dialogs.Count -ne 2 -or $new.dialogs[1].topmost))) { throw $case }
            if ($case -eq 'plain') {
                foreach ($entry in @(@($DebugExe,$old),@($LegacyDebug,$new))) {
                    $id = $entry[1].dialogs[0].dialogId
                    if ((Read-Fixture $entry[0] $p @('inspect',$id) 0).dialogs[0].dialogId -cne $id) { throw 'inspect' }
                }
                $control = Read-Fixture $DebugExe $other @('list') 0
                if ($control.dialogs[0].title -ne $new.dialogs[0].title -or
                    (Read-Fixture $DebugExe $other @('inspect',$old.dialogs[0].dialogId) 3).code -ne 'STALE_TARGET') { throw 'Cross PID' }
                $env:UPE_READ_PROBE='100'
                try { $null = Read-Fixture $DebugExe $p @('wait','--timeout','15') 0 }
                finally { $env:UPE_READ_PROBE=$null }
            }
            # Native UIA can include the owned modal's buttons in the disabled
            # parent's subtree. They are not children of that dialog.
            $tightened = $case -eq 'covered' -and $old.dialogs[1].buttons.Count -eq 4
            if ($tightened) {
                $parent = $old.dialogs[1]
                if (($parent.buttons.enabled -join ',') -ne 'True,True,False,False' -or
                    ($new.dialogs[1].buttons.enabled -join ',') -ne 'False,False,False,False' -or
                    (Read-Fixture $DebugExe $p @('inspect',$parent.dialogId) 3).code -ne 'STALE_TARGET') {
                    throw 'Expected disabled non-children and stale parent token'
                }
                $parent.buttons[0].enabled = $parent.buttons[1].enabled = $false
            }
            $a=ConvertTo-StableSnapshot $old
            $b=ConvertTo-StableSnapshot $new
            if ($tightened) {
                $before = $parent.dialogId.Fingerprint
                $after = $new.dialogs[1].dialogId.Fingerprint
                if ($before -eq $after) { throw 'Parent fingerprint unchanged' }
                $a = $a.Replace($before,$after)
                Write-Output 'PASS covered parent non-children disabled, old token rejected'
            }
            if ($a -cne $b) { throw "Different $a / $b" }
            Write-Output "pid=$($p.Id) session=$($new.target.session) fingerprint=$($new.dialogs[0].dialogId.Fingerprint)"
        }
        if ($case -ne 'idle' -and ((Get-Content $log) -join ',') -ne 'ready') { throw 'Unexpected click' }
        Write-Output "PASS $case exit=$expected clicks=0"
    } finally {
        if (!$p.HasExited) { $p.Kill(); $null=$p.WaitForExit(3000) }
        $p.Dispose()
        if ($other -and !$other.HasExited) { $other.Kill(); $null=$other.WaitForExit(3000); $other.Dispose() }
    }
}
