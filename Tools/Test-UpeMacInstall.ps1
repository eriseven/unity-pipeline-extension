# Exercise the actual installed UPM assembly. Both CLI inputs must be trusted local builds.
param([Parameter(Mandatory)][string]$Project, [Parameter(Mandatory)][string]$PreviousTool,
    [switch]$TestInteraction)
$ErrorActionPreference = 'Stop'
$lab = (Resolve-Path -LiteralPath $Project).Path
if (!$IsMacOS -or !(Test-Path "$lab/Library/UpeTestLab")) { throw 'Require a disposable Mac lab' }
$name = 'UpeInstall' + [guid]::NewGuid().ToString('N')
$dir = "$lab/Library/$name"
$profile = "$dir/User's Home"
$tool = "$profile/Library/Application Support/UnityPipelineExtension/bin/unity-dialog"
$skill = "$profile/.agents/skills/unity-dialog/SKILL.md"
New-Item -ItemType Directory -Path "$dir/old" | Out-Null
Copy-Item -LiteralPath $PreviousTool -Destination "$dir/old/unity-dialog"
$old = (Get-FileHash -LiteralPath "$dir/old/unity-dialog").Hash
$old | Set-Content "$dir/old/unity-dialog.sha256" -Encoding ascii
$script = @'
using System.IO;
using System.Reflection;
var root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Library/INSTALL_ID"));
var home = Path.Combine(root, "User's Home");
var type = typeof(Upe.ISafeClose).Assembly.GetType("Upe.DialogInstaller", true);
var instance = BindingFlags.Instance | BindingFlags.NonPublic;
var factory = BindingFlags.Static | BindingFlags.NonPublic;
var package = type.GetMethod("ForCurrentUser", factory).Invoke(null, null);
var source = (string)type.GetField("Source", instance).GetValue(package);
var skill = type.GetMethod("ForAgentSkill", factory).Invoke(null, new object[] { home });
var skillSource = (string)type.GetField("Source", instance).GetValue(skill);
var skillHash = (string)type.GetMethod("Digest", factory).Invoke(null, new object[] { skillSource });
var install = type.GetMethod("Install", instance);
var folder = Path.Combine(home, "Library", "Application Support", "UnityPipelineExtension", "bin");
bool upgrade = File.Exists(Path.Combine(folder, "unity-dialog"));
var bundle = upgrade ? Path.GetDirectoryName(source) : Path.Combine(root, "old");
var tool = System.Activator.CreateInstance(type, instance, null, new object[] { bundle, folder }, null);
var expected = (string)type.GetMethod("CheckBundle", instance).Invoke(tool, null);
var previous = (string)type.GetMethod("InstalledDigest", instance).Invoke(tool, null);
if (!upgrade) install.Invoke(skill, new object[] { skillHash, null });
if (upgrade && previous == expected) throw new System.Exception("Need different builds");
install.Invoke(tool, new object[] { expected, previous });
return new { expected, skillHash, upgrade, command = (string)type.GetProperty("DoctorCommand", instance).GetValue(tool) };
'@
$script.Replace('INSTALL_ID', $name) | Set-Content "$dir/Install.cs" -Encoding utf8NoBOM
foreach ($upgrade in $false,$true) {
    $raw = unity --json command script eval --project-path $lab --caller plugin --skill unity-pipeline --file "Library/$name/Install.cs"
    if ($LASTEXITCODE) { throw "Installer failed: $raw" }
    $result = $raw | ConvertFrom-Json
    if ($result.upgrade -ne $upgrade -or (Get-FileHash -LiteralPath $tool).Hash -ne $result.expected -or
        (Get-FileHash -LiteralPath $skill).Hash -ne $result.skillHash -or ($upgrade -eq ($result.expected -eq $old))) {
        throw "Install mismatch: $raw"
    }
    # Compare the copied command rather than executing arbitrary script output.
    $quoted = $tool.Replace("'", "'\''")
    if ($result.command -cne "'$quoted' doctor --json") { throw 'Incorrect zsh quoting' }
    & /usr/bin/codesign --verify --strict $tool
    if ($LASTEXITCODE) { throw 'Invalid tool signature' }
    $check = & /bin/zsh -f -c "'$quoted' doctor --json" | ConvertFrom-Json
    $denied = $LASTEXITCODE -eq 4 -and $check.code -eq 'ACCESS_DENIED'
    if ((!$denied -and ($LASTEXITCODE -or $check.access -ne 'granted')) -or $check.backend -ne 'macos-ax') {
        throw 'Unexpected doctor result'
    }
    Write-Output "PASS upgrade=$upgrade tool=$($check.version) access=$($check.access) hash=$($result.expected)"
}
$locate = 'dialog="$HOME/Library/Application Support/UnityPipelineExtension/bin/unity-dialog"'
if ($locate -cnotin (Get-Content -LiteralPath $skill)) { throw 'Skill location differs from installer' }
$lookup = & /usr/bin/env "HOME=$profile" 'PATH=/usr/bin:/bin' 'DOTNET_ROOT=/nonexistent' /bin/zsh -f -c (
    $locate + ' && test -x "$dialog" && "$dialog" doctor --json') | ConvertFrom-Json
if ($LASTEXITCODE -ne $(if ($denied) {4} else {0}) -or !$lookup.version -or
    $lookup.version -ne $check.version -or $lookup.access -ne $check.access) {
    throw 'Skill could not locate and run the upgraded tool'
}
Write-Output 'PASS standalone skill lookup with isolated HOME and system PATH'
$list = & $tool list --project-path $lab --json | ConvertFrom-Json
if ($denied) {
    if ($LASTEXITCODE -ne 4 -or $list.code -ne 'ACCESS_DENIED' -or $list.dispatched -ne $false) { throw 'Expected access denial' }
    Write-Output 'BLOCKED authorized list'
} elseif ($LASTEXITCODE -or !$list.target.pid -or $list.dialogs.Count) { throw 'Expected idle lab' }
if (!$denied -and $TestInteraction) {
    & "$PSScriptRoot/Test-UpeDialogs.ps1" -Project $lab -Exe $tool
    & "$PSScriptRoot/Test-UpeBlocking.ps1" -Project $lab -Exe $tool
}
# Remove only files created by the installer in this unique disposable profile.
foreach ($path in $tool,$skill) { Remove-Item -LiteralPath $path }
if ((Test-Path -LiteralPath $tool) -or (Test-Path -LiteralPath $skill)) { throw 'Uninstall failed' }
Write-Output 'PASS removed both files from isolated home'
if ($denied) { exit 4 }
