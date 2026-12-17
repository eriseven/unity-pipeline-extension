param([string]$Project = "$PSScriptRoot/../Library/UpeLab")
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path $Project).Path
if (!(Test-Path "$projectPath/Library/UpeTestLab")) { throw 'Isolated test project required' }
function Invoke-Extension {
    $raw = unity --json command --project-path $projectPath --caller plugin --skill unity-pipeline @args
    if ($LASTEXITCODE) { throw "Pipeline failed: $raw" }
    $data = $raw | ConvertFrom-Json
    if ($args[0] -eq 'script' -and $data -is [bool] -and $data) { return $data }
    if ($data.status -notin 'ok','verified','dispatched') { throw "Check result $raw" }
    $data
}
function Get-ControlResult($selector) {
    $q = Invoke-Extension upe.ui query --window-id $wid --selector $selector
    if ($q.truncated -or $q.matches.Count -ne 1) {throw "Not unique: $selector"}
    $q.matches[0]
}
function Assert-Rejected($code) {
    $raw = unity --json command --project-path $projectPath --caller plugin --skill unity-pipeline @args 2>$null
    $result = $raw | ConvertFrom-Json
    if (!$LASTEXITCODE -or $result.code -ne $code -or $result.dispatched -ne $false) {
        throw "Expected $code without dispatch, got $raw"
    }
}
$pair = Invoke-Extension upe.probe setup
try {
    $wid = $pair.targetId
    $null = Invoke-Extension upe.window focus --window-id $wid
    $w = Invoke-Extension upe.window inspect --window-id $wid
    if (!$w.focused -or $w.ui -ne 'contains-imgui') {throw 'Inspect failed'}
    $tree = Invoke-Extension upe.ui tree --window-id $wid
    if (($tree | ConvertTo-Json -Depth 15) -match 'NeverExport' -or 'immediate' -notin $tree.nodes.name) { throw 'Tree failed' }
    $t = Get-ControlResult '.options-panel > Toggle'
    $null = Invoke-Extension upe.ui set --window-id $wid --element-id $t.elementId --value true
    $option = Get-ControlResult '#options DropdownField'
    $null = Invoke-Extension upe.ui select --window-id $wid --element-id $option.elementId --option Mobile
    $scroll = Get-ControlResult '#scroll'
    $null = Invoke-Extension upe.ui scroll --window-id $wid --element-id $scroll.elementId --y 60
    if ((Get-ControlResult '#scroll').value -ne 60 -or (Get-ControlResult '#platform').value -ne 'Mobile' -or
        (Get-ControlResult '#enabled').value -ne $true) { throw 'Readback failed' }
    Write-Output 'PASS inspect, focus, mixed tree, password masking, toggle, select and scroll readback'
    $row = Get-ControlResult '#row-0'
    if ($row.actions.Count) { throw 'Unstable row exposed writable actions' }
    $script = 'var w = UnityEditor.EditorWindow.focusedWindow; if (w.GetType().FullName != "Upe.Tests.ProbeWindow") throw new System.Exception("Wrong focus"); UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.ListView>(w.rootVisualElement, "rows").ScrollToItem(90); return true;'
    $null = Invoke-Extension script eval $script
    $rows = (Invoke-Extension upe.ui query --window-id $wid --selector '#rows Button').matches
    if ('row-90' -notin $rows.name -or 'row-0' -in $rows.name) {throw "List did not recycle: $($rows.name)"}
    Assert-Rejected STALE_ELEMENT upe.ui click --window-id $wid --element-id $row.elementId
    Write-Output 'PASS virtual list scrolled to row 90, old row rejected'
} finally {
    $null = Invoke-Extension upe.probe cleanup --run-id $pair.runId
}
foreach ($zoom in 1,2) {
    $gui = Invoke-Extension upe.probe gui --zoom $zoom
    try {
        $frame = Invoke-Extension upe.imgui snapshot --window-id $gui.windowId
        if ($frame.zoom -ne $zoom -or $frame.pixelWidth -le 0) { throw 'Invalid frame' }
        $result = Invoke-Extension upe.imgui click --window-id $gui.windowId --frame-id $frame.frameId --x (60*$zoom) --y (40*$zoom)
        if (!$result.verified) { throw 'GUI.Button did not activate exactly once' }
        Write-Output "PASS GUI.Button at zoom $zoom, pixels per point $($frame.pixelScale)"
        $frame = Invoke-Extension upe.imgui snapshot --window-id $gui.windowId
        $script = 'var w = UnityEditor.EditorWindow.focusedWindow; if (w.GetType().FullName != "Upe.Tests.GuiProbe") throw new System.Exception("Wrong focus"); w.titleContent = new UnityEngine.GUIContent("Changed"); return true;'
        $null = Invoke-Extension script eval $script
        Assert-Rejected STALE_FRAME upe.imgui click --window-id $gui.windowId --frame-id $frame.frameId --x (60*$zoom) --y (40*$zoom)
        Write-Output 'PASS changed title invalidates frame'
    } finally {
        $null = Invoke-Extension upe.window close --window-id $gui.windowId
    }
}
