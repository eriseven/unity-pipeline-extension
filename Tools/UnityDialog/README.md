# Unity Dialog

**English** · [简体中文](README.zh-CN.md) · [Extension](../../README.md) · [Validation history](../../docs/validation.md)

Optional standalone tool for standard native Unity Editor message boxes in the same user session. Windows x64 uses UIA. The Apple Silicon AX preview was tested locally with native Unity dialogs. The default build uses an ad hoc signature without Apple notarization. Build from reviewed source on Apple Silicon with PowerShell 7 and the .NET 10 SDK using `pwsh -NoProfile -File Tools/Update-UpeDialog.ps1` from the repository root. See [Mac setup](../../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-apple-silicon).

## Windows x64 setup

Upgrading from 0.3.0? Click **Refresh**, check the install path and confirm **Replace**. Run `doctor --json` and verify version `0.4.0-preview.1`, architecture `X64` and backend `windows-uia`.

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
