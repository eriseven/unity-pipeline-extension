# Run on a fresh, marked, idle lab with auto-tick enabled. Never retry an answer.
param(
    [Parameter(Mandatory)][string]$Project,
    [Parameter(Mandatory)][string]$PreviousTool,
    [Parameter(Mandatory)][string]$PreviousHash,
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$PackageHash,
    [Parameter(Mandatory)][string]$Evidence,
    [ValidateSet('Normal','Locked','Changed','Cancel')][string]$Case='Normal'
)
$ErrorActionPreference='Stop'
$lab=(Resolve-Path -LiteralPath $Project).Path
$marker="$lab/Library/UpeTestLab"
if (!$IsWindows -or !(Test-Path -LiteralPath $marker -PathType Leaf) -or
    (Get-FileHash -LiteralPath $PreviousTool).Hash -ne $PreviousHash -or
    $PackageHash -notmatch '^[0-9A-F]{64}$' -or $PreviousHash -eq $PackageHash) { throw 'Lab or inputs' }
$editor=(Get-Content "$lab/Library/Pipeline/.unity-pipeline-port" -Raw | ConvertFrom-Json).pid
$session=(Get-Process -Id $editor).StartTime.ToUniversalTime().Ticks.ToString()
function Assert-UpgradeTarget {
    if (!(Test-Path -LiteralPath $marker) -or
        (Get-Content "$lab/Library/Pipeline/.unity-pipeline-port" -Raw|ConvertFrom-Json).pid -ne $editor -or
        (Get-Process -Id $editor).StartTime.ToUniversalTime().Ticks.ToString() -ne $session) { throw 'Target changed' }
}
function Invoke-UpgradeEditor {
    Assert-UpgradeTarget
    $raw=unity --json command --project-path $lab --caller plugin --skill unity-pipeline @args
    if ($LASTEXITCODE) { throw "Editor refused: $raw" }
    $raw | ConvertFrom-Json
}
$status=Invoke-UpgradeEditor editor status
$idle=& $Exe list --project-path $lab --pid $editor --json | ConvertFrom-Json
if ($LASTEXITCODE -or $idle.target.session -ne $session -or $idle.target.pid -ne $editor -or $idle.dialogs.Count -or
    !$status.autoTick -or $status.status -ne 'ready' -or $status.sceneDirty -or $status.projectPath -ne $lab) { throw 'Not idle' }

$run='UpeUpgrade'+[guid]::NewGuid().ToString('N')
$root=(New-Item -ItemType Directory "$lab/Library/$run").FullName
$bin=(New-Item -ItemType Directory "$root/bin").FullName
$tool="$bin/unity-dialog.exe"
Copy-Item -LiteralPath $PreviousTool -Destination $tool
if ((Get-FileHash -LiteralPath $tool).Hash -ne $PreviousHash) { throw 'Copy' }

# Call the package's real installer from a worker as in DialogSetupWindow.
# Separate confirmation lets the test change the target *after* consent and
# capture the underlying exception, which the normal UI reduces to a message.
$code=@'
using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
var library = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library"));
var dir = Path.Combine(library, "RUN_ID");
var bin = Path.Combine(dir, "bin");
var path = Path.Combine(bin, "unity-dialog.exe");
var type = typeof(Upe.ISafeClose).Assembly.GetType("Upe.DialogInstaller", true);
var flags = BindingFlags.NonPublic | BindingFlags.Instance;
var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly);
var source = Path.Combine(package.resolvedPath, "Tools~", "win-x64");
var tool = Activator.CreateInstance(type, flags, null, new object[] { source, bin }, null);
var expected = (string)type.GetMethod("CheckBundle", flags).Invoke(tool, null);
var previous = (string)type.GetMethod("InstalledDigest", flags).Invoke(tool, null);
bool Safe() => File.Exists(Path.Combine(library, "UpeTestLab")) &&
    (string)type.GetField("Destination", flags).GetValue(tool) == path &&
    System.Diagnostics.Process.GetCurrentProcess().Id == EDITOR_ID;
if (!Safe() || previous != "OLD_HASH" || expected != "NEW_HASH") throw new Exception("Unexpected destination or bytes");
var mode = "MODE_ID";
EditorApplication.delayCall += () => {
    if (!Safe()) return;
    var consent = EditorUtility.DisplayDialog("UPE upgrade", "REQUEST_ID\n" + path, "Replace", "Cancel");
    if (!Safe()) return;
    Task.Run(() => {
        string result = "Cancelled";
        try {
            if (consent) {
                if (mode == "Changed") File.WriteAllText(path, "local edit");
                type.GetMethod("Install", flags).Invoke(tool, new object[] { expected, previous });
                result = "Installed";
            }
        } catch (Exception error) {
            var e = error.GetBaseException();
            result = "Failed|" + e.GetType().FullName + "|" + e.HResult.ToString("X8") + "|" + e.Message;
        }
        var attempts = type.GetProperty("ReplaceAttempts", flags)?.GetValue(tool);
        File.WriteAllText(Path.Combine(dir, "REQUEST_ID.tmp"), (attempts ?? "unknown") + "|" + result);
        File.Move(Path.Combine(dir, "REQUEST_ID.tmp"), Path.Combine(dir, "REQUEST_ID.txt"));
    });
};
return true;
'@
function Invoke-UpgradeRequest($mode) {
    $request=[guid]::NewGuid().ToString('N')
    $scriptFile="Library/$run/$request.cs"
    $code.Replace('RUN_ID',$run).Replace('REQUEST_ID',$request).Replace('MODE_ID',$mode).
        Replace('EDITOR_ID',"$editor").Replace('OLD_HASH',$PreviousHash.ToUpperInvariant()).
        Replace('NEW_HASH',$PackageHash.ToUpperInvariant()) | Set-Content "$lab/$scriptFile" -Encoding utf8NoBOM
    $record=[ordered]@{time=Get-Date -Format o;run=$run;request=$request;mode=$mode;editor=$editor;session=$session
        previous=$PreviousHash;expected=$PackageHash;doctor=$doctor.version;state='Pending'}
    "Starting $mode $run $request"
    try {
        if ((Invoke-UpgradeEditor script eval --file $scriptFile) -ne $true) { throw 'Setup failed' }
        $wait=& $Exe wait --project-path $lab --pid $editor --timeout 10 --json | ConvertFrom-Json
        if ($LASTEXITCODE -or $wait.dialogs.Count -ne 1) { throw "Check pending request $request" }
        $check=& $Exe inspect $wait.dialogs[0].dialogId --project-path $lab --pid $editor --json | ConvertFrom-Json
        $d=$check.dialogs[0]
        $label=if ($mode -eq 'Cancel') {'Cancel'} else {'Replace'}
        $button=@($d.buttons | Where-Object label -CEQ $label)
        if ($LASTEXITCODE -or $check.target.session -ne $session -or $check.target.pid -ne $editor -or
            $check.dialogs.Count -ne 1 -or !$d.topmost -or $d.title -cne 'UPE upgrade' -or
            !$d.message.Contains($request) -or !$d.message.Contains([IO.Path]::GetFullPath($tool)) -or
            $button.Count -ne 1 -or !$button[0].enabled) { throw 'Unexpected confirmation' }
        $consent=@()
        if ($button[0].risk -ne 'normal') { $consent+='--allow-data-loss' }
        Assert-UpgradeTarget
        $answer=& $Exe answer $d.dialogId --project-path $lab --pid $editor --button-id $button[0].buttonId @consent --json | ConvertFrom-Json
        if ($LASTEXITCODE -or !$answer.dispatched -or !$answer.verified -or $answer.code -ne 'DIALOG_CLOSED') { throw 'Inspect original action' }
        $record.choice=$label
        $result="$root/$request.txt"
        for ($i=0; $i -lt 100 -and !(Test-Path $result); $i++) { Start-Sleep -Milliseconds 100 }
        $fields=(Get-Content $result -Raw) -split '\|',5
        $record.attempts=$fields[0]
        $record.state=$fields[1]
        $record.exception=$fields[2]
        $record.hresult=$fields[3]
        $record.message=$fields[4]
    } finally {
        $record.end=Get-Date -Format o
        $record.actual=if (Test-Path $tool) { (Get-FileHash $tool).Hash }
        $record.temp=@(Get-ChildItem $bin -Force | Where-Object Name -ne 'unity-dialog.exe' | ForEach-Object Name)
        $record | ConvertTo-Json -Compress | Add-Content -LiteralPath $Evidence
    }
    if ($record.temp.Count) { throw 'Temporary files remain' }
    $ok=switch ($mode) {
        'Locked' { $record.state -eq 'Failed' -and $record.exception -like 'System.*Exception' -and
            $record.hresult -and $record.actual -eq $PreviousHash }
        'Changed' { $record.state -eq 'Failed' -and $record.message -like 'The installed file changed*' -and
            (Get-Content $tool -Raw) -ceq 'local edit' }
        'Cancel' { $record.state -eq 'Cancelled' -and $record.actual -eq $PreviousHash }
        default { $record.state -eq 'Installed' -and $record.actual -eq $PackageHash }
    }
    if (!$ok) { throw "Unexpected $mode result. Inspect $Evidence" }
    "PASS $mode $($record.state) $($record.exception) $($record.hresult) $($record.actual) attempts=$($record.attempts)"
}
# Synchronous native invocation drains stdout and waits for exit. No exclusive probe or sleep.
$doctor=& $tool doctor --json | ConvertFrom-Json
if ($LASTEXITCODE -or $doctor.status -ne 'ok') { throw 'Previous doctor' }
if ($Case -eq 'Locked') {
    $lock=[IO.File]::OpenRead($tool)
    try { Invoke-UpgradeRequest Locked } finally { $lock.Dispose() }
    Invoke-UpgradeRequest Recovery
} else {
    Invoke-UpgradeRequest $Case
}
