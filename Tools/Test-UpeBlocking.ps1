param([string]$Project = "$PSScriptRoot/../Library/UpeLab",
    [string]$Exe)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path $Project).Path
if (!(Test-Path "$projectPath/Library/UpeTestLab")) { throw 'Require an isolated lab' }
if (!$Exe) {
    $binary = if ($IsMacOS) { 'net10.0/unity-dialog' } else { 'net10.0-windows/unity-dialog.exe' }
    $Exe = "$PSScriptRoot/UnityDialog/src/Cli/bin/Debug/$binary"
}
if ($IsMacOS) {
    $doctor = & $Exe doctor --json | ConvertFrom-Json
    if ($LASTEXITCODE -or $doctor.access -ne 'granted' -or $doctor.backend -ne 'macos-ax') {
        throw "Native tests blocked before creating any dialog: $($doctor.code)"
    }
}
function Invoke-BlockingCheck {
    $raw = unity --json command --project-path $projectPath --caller plugin --skill unity-pipeline @args
    if ($LASTEXITCODE) {throw "Pipeline failed: $raw"}
    $raw | ConvertFrom-Json
}
$pre = & $Exe list --project-path $projectPath --json | ConvertFrom-Json
if ($LASTEXITCODE -or $pre.dialogs.Count) {throw 'Expected an idle editor'}
$editorPid = $pre.target.pid
# This fixture needs an active Editor update loop for delayCall and repaint.
# No focus changes are made by the native provider or during D07.
$null = Invoke-BlockingCheck editor focus
$null = Invoke-BlockingCheck upe.probe timed
$deadline = [datetime]::UtcNow.AddSeconds(10)
do {
    Start-Sleep -Seconds 1
    $probe = Invoke-BlockingCheck upe.probe timed_status
} until ($probe.closed -or [datetime]::UtcNow -ge $deadline)
if (!$probe.closed) {throw 'Self-close check failed'}
$null = Invoke-BlockingCheck upe.probe timed --modal true
Start-Sleep -Milliseconds 1200
$timer = [Diagnostics.Stopwatch]::StartNew()
$os = & $Exe list --pid $editorPid --json | ConvertFrom-Json
$code = $LASTEXITCODE
$age = (Invoke-BlockingCheck console status).groundTruth.ageMs
Write-Output "D04 code=$code reason=$($os.code) sampleAge=$age duration=$($timer.ElapsedMilliseconds)"
if ($os.dialogs.Count -or $code -notin 0,5 -or $age -lt 750) {throw 'Modal detection inconclusive'}
Start-Sleep -Seconds 14
if (!(Invoke-BlockingCheck upe.probe timed_status).closed) {throw 'Modal failed to recover'}
Write-Output 'PASS D04 bounded read, no write, modal self-closed'
$before = Invoke-BlockingCheck editor status
$start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path $Exe).Path)
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
foreach ($arg in 'wait','--pid',"$editorPid",'--timeout','10','--json') { $start.ArgumentList.Add($arg) }
$observer = [Diagnostics.Process]::Start($start)
$response = $observer.StandardOutput.ReadToEndAsync()
Start-Sleep -Seconds 2
if ($observer.HasExited) { throw 'Observer stopped before requesting reload' }
$null = Invoke-BlockingCheck script eval 'UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorUtility.RequestScriptReload(); return true;'
if (!$observer.WaitForExit(15000)) {throw 'Observer timeout'}
$os = $response.GetAwaiter().GetResult() | ConvertFrom-Json
Write-Output "D08 exit=$($observer.ExitCode) code=$($os.code) dispatched=$($os.dispatched) count=$($os.dialogs.Count)"
# The top-level Editor can be temporarily disabled by the reload progress window.
# macOS can invalidate AX elements during reload. Accept a stale read only
# during this interval and require the original Editor session below.
$noAction = ($observer.ExitCode -eq 6 -and $os.code -eq 'WAIT_TIMEOUT') -or
    ($observer.ExitCode -eq 5 -and $os.code -eq 'UNSUPPORTED') -or
    ($IsMacOS -and $observer.ExitCode -eq 3 -and $os.code -eq 'STALE_TARGET')
if (!$noAction -or $os.dialogs.Count -or $os.dispatched -ne $false -or $os.verified -ne $false) {
    throw 'Unexpected dialog during reload'
}
$observer.Dispose()
Start-Sleep -Seconds 2
unity status --project-path $projectPath --until-ready --timeout 60
if ($LASTEXITCODE) {throw 'Readiness timeout'}
$after = Invoke-BlockingCheck editor status
$post = & $Exe list --pid $editorPid --project-path $projectPath --json | ConvertFrom-Json
if ($LASTEXITCODE -or $post.dialogs.Count -or $post.target.pid -ne $editorPid -or
    !$pre.target.session -or $post.target.session -ne $pre.target.session) {
    throw 'Expected original idle Editor session after reload'
}
if ($after.status -ne 'ready' -or $after.codeLoadCount -le $before.codeLoadCount) {
    throw 'Domain reload not demonstrated'
}
Write-Output "PASS D08 code loads $($before.codeLoadCount) -> $($after.codeLoadCount), no native answer sent"
