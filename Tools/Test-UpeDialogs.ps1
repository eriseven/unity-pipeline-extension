param(
    [string]$Project = "$PSScriptRoot/../Library/UpeLab",
    [string]$Exe,
    [ValidateSet('Question','Cancel','Save','Ignore','Reload')]
    [string[]]$Cases = @('Question','Cancel','Save','Ignore','Reload')
)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path $Project).Path
if (!(Test-Path "$projectPath/Library/UpeTestLab")) { throw 'Isolated test project required' }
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
function Invoke-LabCommand {
    $raw = unity --json command --project-path $projectPath --caller plugin --skill unity-pipeline @args
    if ($LASTEXITCODE) { throw "Pipeline failed: $raw" }
    $raw | ConvertFrom-Json
}
function Find-LabControl($name) {
    $query = Invoke-LabCommand upe.ui query --window-id $pair.targetId --selector "#$name"
    if ($query.matches.Count -ne 1) { throw "No unique $name" }
    $query.matches[0].elementId
}
$baseline = Invoke-LabCommand scene list_open
if ($baseline.path -ne 'Assets/Scenes/SampleScene.unity' -or $baseline.isDirty -or !$baseline.isActive) {
    throw 'Use a clean isolated SampleScene'
}
$original = Join-Path $projectPath $baseline.path
$hash = (Get-FileHash $original).Hash
$target = & $Exe list --project-path $projectPath --json | ConvertFrom-Json
if ($LASTEXITCODE -or $target.dialogs.Count) { throw 'Check native backend before opening a modal' }
$editorPid = $target.target.pid
$null = Invoke-LabCommand editor focus
foreach ($case in $Cases) {
    $kind = if ($case -eq 'Question') {'question'} elseif ($case -in 'Cancel','Save') {'save'} else {'reload'}
    $label = if ($case -eq 'Question') {'Cancel'} else {$case}
    $pair = Invoke-LabCommand upe.probe setup
    $runId = $pair.runId
    Write-Output "Start $case run=$runId"
    $armed = Invoke-LabCommand upe.probe arm --run-id $runId --kind $kind
    if ($armed.state -ne 'armed') { throw 'Probe not armed' }
    $null = Invoke-LabCommand upe.ui set --window-id $pair.targetId --element-id (Find-LabControl 'output-path') --value Probe
    $button = Find-LabControl 'apply'
    $start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path $Exe).Path)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    foreach ($a in 'wait','--pid',"$editorPid",'--timeout','25','--json') { $start.ArgumentList.Add($a) }
    $observer = [Diagnostics.Process]::Start($start)
    $response = $observer.StandardOutput.ReadToEndAsync()
    $click = Invoke-LabCommand upe.ui click --window-id $pair.targetId --element-id $button
    if (!$click.dispatched -or !$observer.WaitForExit(32000)) { throw 'Inspect the pending operation' }
    $observed = $response.GetAwaiter().GetResult() | ConvertFrom-Json
    $observer.Dispose()
    if ($observed.dialogs.Count -ne 1) { throw "Inspect original dialog: $($observed.code)" }
    $d = $observed.dialogs[0]
    $choice = @($d.buttons | Where-Object label -eq $label)
    if ($observed.target.pid -ne $editorPid -or $observed.dialogs.Count -ne 1 -or !$d.topmost -or
        !$d.message.Contains($runId) -or $choice.Count -ne 1 -or !$choice[0].enabled) {
        throw "Unexpected dialog. Do not replay. $($observed.code) $($d.title) $($d.buttons.label)"
    }
    if ($IsMacOS) { Start-Sleep -Milliseconds 250 } # Allow AppKit to finish presenting.
    # Recheck identity and session on both platforms before the single dispatch.
    $check = & $Exe inspect $d.dialogId --pid $editorPid --project-path $projectPath --json | ConvertFrom-Json
    if ($LASTEXITCODE -or $check.target.pid -ne $editorPid -or $check.target.session -ne $target.target.session -or
        $check.dialogs.Count -ne 1 -or !$check.dialogs[0].topmost -or
        $check.dialogs[0].dialogId -cne $d.dialogId) { throw "Unstable dialog: $($check.code)" }
    # Only unique per-run disposable fixture data can reach this point.
    $consent = @()
    if ($choice[0].risk -ne 'normal') { $consent += '--allow-data-loss' }
    $action = & $Exe answer $d.dialogId --pid $editorPid --project-path $projectPath --button-id $choice[0].buttonId @consent --json | ConvertFrom-Json
    if ($LASTEXITCODE -or !$action.verified -or !$action.dispatched -or $action.code -ne 'DIALOG_CLOSED') {
        throw "Inspect original action: $($action.code)"
    }
    $report = Invoke-LabCommand upe.probe report --run-id $runId
    Write-Output ($report | ConvertTo-Json -Compress)
    if ($report.state -ne 'returned' -or $report.count -ne 1 -or $report.other -ne 0 -or $report.value -ne 'Probe') {
        throw 'Original submission not verified'
    }
    try {
        $passed = switch ($case) {
            'Question' { $report.answer -eq $false }
            'Cancel' { $report.answer -eq $false -and $report.dirty -and $report.memory[0] -eq 'UpeMemoryMarker' -and $report.disk -eq 'm_Name: UpeDiskMarker' }
            'Save' { $report.answer -eq $true -and !$report.dirty -and $report.memory[0] -eq 'UpeMemoryMarker' -and $report.disk -eq 'm_Name: UpeMemoryMarker' }
            'Ignore' { $report.dirty -and $report.memory[0] -eq 'UpeMemoryMarker' -and $report.disk -eq 'm_Name: UpeExternalMarker' }
            'Reload' { !$report.dirty -and $report.memory[0] -eq 'UpeExternalMarker' -and $report.disk -eq 'm_Name: UpeExternalMarker' }
        }
        if (!$passed) { throw "$case business condition failed" }
    } finally {
        $null = Invoke-LabCommand upe.probe cleanup --run-id $runId
    }
    $scene = Invoke-LabCommand scene list_open
    if ($scene.path -ne $baseline.path -or $scene.isDirty -or !$scene.isActive -or
        (Get-FileHash $original).Hash -ne $hash -or (Test-Path "$projectPath/Assets/UpeProbe*")) {
        throw 'Cleanup verification failed'
    }
    Write-Output "PASS $case, original scene restored"
}
