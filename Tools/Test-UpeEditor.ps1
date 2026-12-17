param([string]$Project = "$PSScriptRoot/../Library/UpeLab")
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path $Project).Path
if (!(Test-Path "$projectPath/Library/UpeTestLab")) { throw 'Isolated test project required' }
function Invoke-UpeCheck {
    $raw = unity --json command --project-path $projectPath --caller plugin --skill unity-pipeline @args
    if ($LASTEXITCODE) { throw "Pipeline failed: $raw" }
    $name = $args[1]
    if ($args[0] -ne 'upe.probe') {
        $schema = "$PSScriptRoot/../contracts/v1/$name.schema.json"
        if (!(Test-Json -Json ($raw -join "`n") -SchemaFile $schema)) { throw $name }
    }
    $raw | ConvertFrom-Json
}
function Get-UpeField($id,$name) {
    $r = Invoke-UpeCheck upe.ui query --window-id $id --selector "#$name"
    if ($r.truncated -or $r.matches.Count -ne 1) { throw "Not unique: $name" }
    return $r.matches[0]
}
function Assert-UpeState($id,$count,$value) {
    $label = (Get-UpeField $id 'apply-count').text
    $inputValue = (Get-UpeField $id 'output-path').value
    $submitted = (Get-UpeField $id 'applied-value').text
    if ($label -ne "$count" -or $inputValue -ne $value -or $submitted -ne $value) {
        throw "Incorrect count, input or submitted value: $label/$inputValue/$submitted"
    }
    Write-Output "PASS count=$label value='$value'"
}

$pair = Invoke-UpeCheck upe.probe setup
if (!$pair.runId) { throw "Missing run" }
try {
    $wid = $pair.targetId
    $other = $pair.controlId
    $windows = @((Invoke-UpeCheck upe.window list).windows | Where-Object type -eq Upe.Tests.ProbeWindow)
    if ($windows.Count -ne 2 -or $wid -eq $other -or $wid -notin $windows.windowId -or
        $other -notin $windows.windowId -or $windows[0].title -ne $windows[1].title) { throw "Invalid pair" }
    Assert-UpeState $wid 0 ''
    Assert-UpeState $other 0 ''
    $field = (Get-UpeField $wid 'output-path').elementId
    $null = Invoke-UpeCheck upe.ui set --window-id $wid --element-id $field --value Probe
    $button = (Get-UpeField $wid 'apply').elementId
    $null = Invoke-UpeCheck upe.ui click --window-id $wid --element-id $button
    Assert-UpeState $wid 1 'Probe'
    Assert-UpeState $other 0 ''
} finally {
    $null = Invoke-UpeCheck upe.probe cleanup --run-id $pair.runId
    if ((Invoke-UpeCheck upe.window list).windows.windowId | Where-Object { $_ -in @($wid,$other) }) {
        throw "Test window remains"
    }
}

foreach ($case in 'hidden','disabled','duplicate','wrong-id') {
    $pair = Invoke-UpeCheck upe.probe setup
    try {
        $wid = $pair.targetId
        $selector = if ($case -eq 'wrong-id') { '#apply' } else { "#$case" }
        $q = Invoke-UpeCheck upe.ui query --window-id $wid --selector $selector
        $expected = if ($case -eq 'duplicate') { 2 } else { 1 }
        if ($q.truncated -or $q.matches.Count -ne $expected) { throw "Unexpected count for $case" }
        $eid = if ($case -eq 'wrong-id') { 'e_invalid' } else { $q.matches[0].elementId }
        $raw = unity --json command upe.ui click --project-path $projectPath --caller plugin --skill unity-pipeline --window-id $wid --element-id $eid 2>$null
        $result = $raw | ConvertFrom-Json
        $code = if ($case -in 'duplicate','wrong-id') { 'STALE_ELEMENT' } else { 'ELEMENT_UNAVAILABLE' }
        if (!$LASTEXITCODE -or $result.code -ne $code -or $result.dispatched -ne $false) {
            throw "Unexpected $case result $raw"
        }
        Assert-UpeState $wid 0 ''
        Assert-UpeState $pair.controlId 0 ''
        Write-Output "PASS $case rejected without dispatch"
    } finally {
        $null = Invoke-UpeCheck upe.probe cleanup --run-id $pair.runId
    }
}
