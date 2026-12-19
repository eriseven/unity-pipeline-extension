# Interactive acceptance only. Pass the trusted previous release and a freshly built CLI.
param([Parameter(Mandatory)][string]$Project, [Parameter(Mandatory)][string]$PreviousTool,
    [Parameter(Mandatory)][string]$Exe, [switch]$TestInteraction)
$ErrorActionPreference = 'Stop'
$lab = (Resolve-Path -LiteralPath $Project).Path
if (!$IsWindows -or !(Test-Path "$lab/Library/UpeTestLab")) { throw 'Require a disposable Windows lab' }
$run = 'UpeInstall' + [guid]::NewGuid().ToString('N')
$dir = Join-Path $lab "Library\$run"
$homeDir = "$dir\Test User"
$tool = "$homeDir\AppData\Local\UnityPipelineExtension\bin\unity-dialog.exe"
$skill = "$homeDir\.agents\skills\unity-dialog\SKILL.md"
New-Item -ItemType Directory -Path $dir | Out-Null
Write-Output "Lab profile: $homeDir"
$hash = (Get-FileHash -LiteralPath $Exe).Hash
$old = (Get-FileHash -LiteralPath $PreviousTool).Hash
if ($old -eq $hash) { throw 'Expected a different previous build' }
$target = & $Exe list --project-path $lab --json | ConvertFrom-Json
if ($LASTEXITCODE -or !$target.target.pid -or $target.dialogs.Count) { throw 'Expected idle lab' }
function Invoke-MenuScript {
    $raw = unity --json command --project-path $lab --caller plugin --skill unity-pipeline script eval @args
    if ($LASTEXITCODE) { throw "Menu check failed: $raw" }
    $raw | ConvertFrom-Json
}
# Redirect both private installer instances on the menu window. Recheck the
# destinations on the Editor thread immediately before every UI submission.
$script = @'
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
var root = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/RUN_ID"));
var home = Path.Combine(root, "Test User");
var folder = Path.Combine(home, "AppData","Local","UnityPipelineExtension","bin");
var type = typeof(Upe.ISafeClose).Assembly.GetType("Upe.DialogInstaller", true);
var setup = type.Assembly.GetType("Upe.DialogSetupWindow", true);
var w = (EditorWindow)Resources.FindObjectsOfTypeAll(setup).Single();
var flags = BindingFlags.NonPublic | BindingFlags.Instance;
var action = "ACTION_ID";
var toolField = setup.GetField("installer", flags);
var skillField = setup.GetField("skill", flags);
var source = type.GetField("Source", flags);
var destination = type.GetField("Destination", flags);
var tree = w.rootVisualElement;
if ((bool)setup.GetField("busy", flags).GetValue(w)) return new { busy = true };
if (action == "redirect")
{
    var bundle = Path.GetDirectoryName((string)source.GetValue(toolField.GetValue(w)));
    var tool = System.Activator.CreateInstance(type, flags, null, new object[] { bundle, folder }, null);
    var skill = type.GetMethod("ForAgentSkill", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { home });
    toolField.SetValue(w, tool);
    skillField.SetValue(w, skill);
    tree.Q<TextField>().value = (string)destination.GetValue(tool);
    action = "refresh";
}
bool IsLab() => (string)destination.GetValue(toolField.GetValue(w)) == Path.Combine(folder,"unity-dialog.exe") &&
    (string)destination.GetValue(skillField.GetValue(w)) == Path.Combine(home,".agents","skills","unity-dialog","SKILL.md");
if (!IsLab()) throw new System.Exception("Not redirected");
var install = tree.Q<Button>("install");
var skillButton = tree.Q<Button>("install-skill");
var state = new { busy = false, install = install.text, enabled = install.enabledInHierarchy,
    attempts = type.GetProperty("ReplaceAttempts", flags)?.GetValue(toolField.GetValue(w)),
    skill = skillButton.text, skillEnabled = skillButton.enabledInHierarchy,
    source = (string)source.GetValue(skillField.GetValue(w)), status = tree.Q<Label>("dialog-status").text };
if (action == "close") w.Close();
else if (action != "read")
{
    var button = tree.Query<Button>().ToList().Single(b => b.name == action || b.text == action);
    if (!button.enabledInHierarchy) throw new System.Exception("Disabled " + action);
    EditorApplication.delayCall += () => {
        if (!w || !IsLab() || button.panel == null || !button.enabledInHierarchy) return;
        using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
    };
}
return state;
'@
function Invoke-SetupAction([string]$action) {
    $script.Replace('RUN_ID',$run).Replace('ACTION_ID',$action) | Set-Content "$dir/Setup.cs" -Encoding utf8NoBOM
    for ($i=0; $i -lt 15; $i++) {
        Start-Sleep -Milliseconds 250
        $state = Invoke-MenuScript --file "Library/$run/Setup.cs"
        if ($state.busy -eq $false) { return $state }
    }
    throw "Installer busy: $action"
}
function Assert-MenuState($toolLabel,$skillLabel) {
    $state = Invoke-SetupAction read
    if ($toolLabel -eq 'Installed') { Write-Output "Menu ReplaceAttempts=$($state.attempts)" }
    if ($state.install -cne $toolLabel -or $state.skill -cne $skillLabel -or
        $state.enabled -ne ($toolLabel -ne 'Installed') -or $state.skillEnabled -ne ($skillLabel -ne 'Skill installed')) {
        throw "Unexpected menu state: $($state | ConvertTo-Json -Compress)"
    }
}
function Invoke-ReplaceChoice($control,$title,$path,$label) {
    $null = Invoke-SetupAction $control
    $editorPid = $target.target.pid
    $wait = & $Exe wait --project-path $lab --pid $editorPid --timeout 10 --json | ConvertFrom-Json
    if ($LASTEXITCODE -or $wait.dialogs.Count -ne 1) { throw "Inspect pending confirmation: $($wait.code)" }
    $check = & $Exe inspect $wait.dialogs[0].dialogId --project-path $lab --pid $editorPid --json | ConvertFrom-Json
    $d = $check.dialogs[0]
    $button = @($d.buttons | Where-Object label -CEQ $label)
    if ($LASTEXITCODE -or $check.target.session -ne $target.target.session -or $check.target.pid -ne $editorPid -or
        $check.dialogs.Count -ne 1 -or !$d.topmost -or $d.title -cne $title -or !$d.message.Contains($path) -or
        $button.Count -ne 1 -or !$button[0].enabled) { throw "Unexpected confirmation: $($d.title) $($d.message)" }
    if ($control -eq 'install' -and $label -eq 'Replace') {
        # The previous EXE was just run by this fixture. Detect sharing violations before authorizing.
        if ($path -ne $tool -or (Get-FileHash -LiteralPath $path).Hash -ne $old) { throw 'Unexpected upgrade input' }
        $probe = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::None)
        $probe.Dispose()
        Write-Output "PASS previous executable hash and exclusive read before Replace ($old)"
    }
    $consent = @()
    if ($button[0].risk -ne 'normal') { $consent += '--allow-data-loss' }
    $answer = & $Exe answer $d.dialogId --project-path $lab --pid $editorPid --button-id $button[0].buttonId @consent --json | ConvertFrom-Json
    if ($LASTEXITCODE -or !$answer.verified -or $answer.code -ne 'DIALOG_CLOSED') { throw "Inspect original action: $($answer.code)" }
}

if (!(Invoke-MenuScript 'return UnityEditor.EditorApplication.ExecuteMenuItem("Window/Unity Pipeline Extension/Unity Dialog");')) {
    throw 'Menu missing'
}
$initial = Invoke-SetupAction redirect
Assert-MenuState 'Install' 'Install skill'
$null = Invoke-SetupAction install-skill
Assert-MenuState 'Install' 'Skill installed'
$skillHash = (Get-FileHash -LiteralPath $initial.source).Hash
if ((Test-Path -LiteralPath $tool) -or (Get-FileHash -LiteralPath $skill).Hash -ne $skillHash) { throw 'Skill install failed' }
$null = Invoke-SetupAction install
Assert-MenuState 'Installed' 'Skill installed'
if ((Get-FileHash -LiteralPath $tool).Hash -ne $hash) { throw 'First installation failed' }
Write-Output 'PASS menu, opt-in skill, first installation, matching files disable both actions'
Copy-Item -LiteralPath $PreviousTool -Destination $tool -Force
if ((Get-FileHash -LiteralPath $tool).Hash -ne $old) { throw 'Previous copy mismatch' }
$oldDoctor = & $tool doctor --json | ConvertFrom-Json
if ($LASTEXITCODE -or $oldDoctor.status -ne 'ok') { throw 'Previous build failed' }
Write-Output "Previous doctor exited $(Get-Date -Format o) sha256=$old"
Add-Content -LiteralPath $skill -Value 'local edits'
$edited = (Get-FileHash -LiteralPath $skill).Hash
$null = Invoke-SetupAction refresh
Assert-MenuState 'Replace…' 'Replace skill…'
Invoke-ReplaceChoice install 'Replace Unity Dialog?' $tool Cancel
Invoke-ReplaceChoice install-skill 'Replace unity-dialog skill?' $skill Cancel
if ((Get-FileHash -LiteralPath $tool).Hash -ne $old -or (Get-FileHash -LiteralPath $skill).Hash -ne $edited) {
    throw 'Cancel changed files'
}
Write-Output "PASS Cancel preserves $($oldDoctor.version) and local skill edits"
Invoke-ReplaceChoice install 'Replace Unity Dialog?' $tool Replace
try { Assert-MenuState 'Installed' 'Replace skill…' }
finally {
    $actual = if (Test-Path -LiteralPath $tool) { (Get-FileHash -LiteralPath $tool).Hash }
    $extra = @(Get-ChildItem -LiteralPath (Split-Path $tool) -Force | Where-Object FullName -ne $tool)
    Write-Output "Upgrade $(Get-Date -Format o) sha256=$actual temp=$($extra.Count)"
}
if ($actual -ne $hash -or $extra.Count) { throw 'Upgrade or temporary file cleanup failed' }
Invoke-ReplaceChoice install-skill 'Replace unity-dialog skill?' $skill Replace
Assert-MenuState 'Installed' 'Skill installed'
if ((Get-FileHash -LiteralPath $tool).Hash -ne $hash -or (Get-FileHash -LiteralPath $skill).Hash -ne $skillHash) {
    throw 'Upgrade mismatch'
}
Write-Output 'PASS confirmed upgrade and skill replacement'
$shell = New-Object -ComObject Shell.Application
$existing = @($shell.Windows() | ForEach-Object { $_.HWND })
$null = Invoke-SetupAction 'Show bundled skill'
$shown = $false
for ($i=0; $i -lt 20 -and !$shown; $i++) {
    Start-Sleep -Milliseconds 300
    foreach ($window in $shell.Windows()) {
        if ($window.Document.Folder.Self.Path -ne (Split-Path $initial.source)) { continue }
        if ($initial.source -in @($window.Document.SelectedItems() | ForEach-Object { $_.Path })) {
            $shown = $true
            if ($window.HWND -notin $existing) { $window.Quit() }
        }
    }
}
$null = Invoke-SetupAction close
if (!$shown) { throw 'Show bundled skill selection not verified' }
Write-Output 'PASS Show bundled skill selected package SKILL.md'
# Check the installed instructions, then run their lookup with both profile
# roots redirected in this scope. Do not execute arbitrary Markdown.
$lines = Get-Content -LiteralPath $skill
$lookup = @'
$roots = @([Environment]::GetFolderPath('LocalApplicationData'))
if ($env:USERPROFILE) { $roots += Join-Path $env:USERPROFILE 'AppData\Local' }
$paths = @($roots | Where-Object { $_ } | Select-Object -Unique | ForEach-Object {
    Join-Path $_ 'UnityPipelineExtension\bin\unity-dialog.exe'
})
$dialog = $paths | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
'@
if (!(($lines -join "`n").Contains(($lookup -split '\r?\n') -join "`n"))) { throw 'Skill lookup changed' }
$savePath = $env:Path
$saveUser = $env:USERPROFILE
try {
    $env:Path = "$env:SystemRoot\System32;$env:SystemRoot"
    $env:USERPROFILE = $homeDir
    if (Get-Command unity-dialog -ErrorAction SilentlyContinue) { throw 'Unexpected PATH lookup' }
    foreach ($local in "$homeDir\AppData\Local", "$dir\Unavailable") {
        $roots = @($local)
        if ($env:USERPROFILE) { $roots += Join-Path $env:USERPROFILE 'AppData\Local' }
        $paths = @($roots | Where-Object { $_ } | Select-Object -Unique | ForEach-Object {
            Join-Path $_ 'UnityPipelineExtension\bin\unity-dialog.exe'
        })
        $dialog = $paths | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
        if ($dialog -ne $tool) { throw 'Wrong skill destination' }
        $doctor = & $dialog doctor --json | ConvertFrom-Json
        if ($LASTEXITCODE -or $doctor.status -ne 'ok' -or !$doctor.interactive -or $doctor.backend -ne 'windows-uia' -or
            $doctor.architecture -ne 'X64' -or $doctor.version -cne ([Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).ProductVersion.Split('+')[0])) {
            throw 'Doctor mismatch'
        }
    }
} finally { $env:Path = $savePath; $env:USERPROFILE = $saveUser }
$list = & $dialog list --project-path $lab --json | ConvertFrom-Json
if ($LASTEXITCODE -or $list.target.session -ne $target.target.session -or $list.dialogs.Count) { throw 'Expected idle lab' }
Write-Output "PASS isolated lookup and fallback, doctor $($doctor.version), list PID $($list.target.pid)"
if ($TestInteraction) {
    & "$PSScriptRoot/Test-UpeDialogs.ps1" -Project $lab -Exe $dialog
    & "$PSScriptRoot/Test-UpeBlocking.ps1" -Project $lab -Exe $dialog
}
if ((Get-FileHash -LiteralPath $tool).Hash -ne $hash -or (Get-FileHash -LiteralPath $skill).Hash -ne $skillHash) {
    throw 'Files changed before uninstall'
}
Remove-Item -LiteralPath $tool,$skill
if ((Test-Path -LiteralPath $tool) -or (Test-Path -LiteralPath $skill)) { throw 'Uninstall failed' }
Write-Output 'PASS removed tool and skill'
