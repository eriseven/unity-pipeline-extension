# Unity Dialog

**English** · [简体中文](README.zh-CN.md) · [Extension](../../README.md) · [Validation history](../../docs/validation.md)

This optional process inspects recognized native Unity message boxes in your Windows session. It can work while a modal dialog blocks Pipeline. The UPM package includes a Windows x64 self-contained EXE. There is no macOS backend.

Open **Window → Unity Pipeline Extension → Unity Dialog** and click **Install**. Use **Copy command** for an absolute PowerShell command. The standalone ZIP also contains the same single executable. Keep its notices for redistribution.

Codex users can select **Install skill** in the same window for [PATH-independent discovery](../../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#optional-agent-skill). To use the short commands below manually, add the installed directory to the current PowerShell session only.

```powershell
$env:Path = "$env:LOCALAPPDATA\UnityPipelineExtension\bin;$env:Path"
```

## Identify a dialog

```powershell
unity-dialog doctor --json
unity-dialog list --project-path . --json
```

Choose the intended Unity Editor process. Replace the PowerShell variables below with values from the response. Use the actual process ID and fresh dialog and button IDs.

```powershell
unity-dialog wait --pid $editorPid --timeout 30 --json
unity-dialog inspect $dialogId --pid $editorPid --json
```

An empty result does not rule out a managed modal, custom window, file picker or other blockage. The release build targets Unity Editors only. It cannot elevate permissions.

## Answer once

Verify the process, message and exact button before submitting. Reinspect if anything changes or the 30-second token expires.

```powershell
unity-dialog answer $dialogId --pid $editorPid --button-id $buttonId --json
```

Alternatively use a unique, exact, case-sensitive `--label`. Only pass `--allow-data-loss` after authorizing the specific action. Buttons other than Cancel or 取消 can require this flag. On `UNKNOWN_OUTCOME`, check the original job and state before taking further action. On `FOLLOWUP_DIALOG`, inspect the new dialog separately.

See [build and test instructions](../../docs/maintaining.md#optional-windows-utility) and [JSON contracts](../../contracts/v1/).
