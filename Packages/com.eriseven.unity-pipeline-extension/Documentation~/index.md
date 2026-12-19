# Unity Pipeline Extension manual

[Quick start](../README.md) · [简体中文](../README.zh-CN.md) · [Changes](../CHANGELOG.md)

Run commands from the project directory in PowerShell 7. Use `--project-path` with the intended project if you run them elsewhere. Keep the interactive Editor open. A blocked main thread cannot service requests.

## Unity Dialog on Apple Silicon

For native arm64 Editors only. The default open-source build uses an ad hoc signature and has no Apple notarization. The installer checks that the executable matches the bundled SHA-256. That check alone cannot establish who published the package.

Before a modal appears, choose **Window → Unity Pipeline Extension → Unity Dialog → Install**. The installer checks SHA-256, installs the executable for the current user and sets its execute bit. It does not launch it, change PATH or enable Accessibility. **Show in Finder** selects the copy. Run **Copy command** in Terminal or use zsh from the project root.

```sh
dialog="$HOME/Library/Application Support/UnityPipelineExtension/bin/unity-dialog"
"$dialog" doctor --json
"$dialog" list --project-path "$PWD" --json
```

**First launch.** If macOS cannot verify the developer or cannot check for malware, confirm the source and compare the archive’s SHA-256 with a checksum obtained from a trusted release channel. If the source is uncertain, the digest differs, or macOS reports damage or malware, stop. Do not remove quarantine or disable system protections.

After a blocked launch of a verified, trusted copy, you can choose **System Settings → Privacy & Security → Open Anyway**, confirm and rerun the command. If the option is unavailable on a managed Mac, consult your administrator. You can also build from reviewed source with PowerShell 7 and the .NET 10 SDK by running `pwsh -NoProfile -File Tools/Update-UpeDialog.ps1` at the repository root. See [Apple’s first-launch instructions](https://support.apple.com/en-us/102445).

**Accessibility.** Check for `macos-ax`, `Arm64`, `interactive: true` and `access: granted`. If denied (exit 4), review the actual calling application under **System Settings → Privacy & Security → Accessibility**. Only the user can grant access. Recheck from the same terminal or agent after changing permissions or replacing a build. Stop if access is still unavailable.

Use `wait` with a positive timeout for a newly appearing alert. It samples the dialog until its identity stabilizes. Use `inspect` to recheck the PID, dialog and enabled button. If a window cannot be uniquely identified, the tool refuses high-risk actions even with `--allow-data-loss`. Respond only once to an explicitly authorized standard message. File pickers, login prompts and custom windows require manual handling. An empty list does not exclude other blocking windows. Never replay an uncertain action.

Use **Refresh** and confirm **Replace** for a changed build or missing execute permission. **Install skill** separately installs `~/.agents/skills/unity-dialog/SKILL.md`. To uninstall, remove only the installed tool and optional skill file via Finder after preserving local edits. Review any Accessibility grant separately. All projects for this user share the installation.

## Unity Dialog on Windows

On Windows x64, open **Window → Unity Pipeline Extension → Unity Dialog**. The installer works independently of the Pipeline commands. Open it before a modal window blocks the Editor.

1. Click **Install** to copy the self-contained executable into the current user's local application data. The package includes the .NET runtime in this file. Importing the package alone never installs or launches it.
2. Click **Copy command** and paste into PowerShell. The command runs `doctor --json`. Check for `status: "ok"`, `interactive: true`, version `0.4.0-preview.1`, architecture `X64` and backend `windows-uia`. If you still see `0.3.0`, use **Refresh** and review **Replace** before continuing. **Show in Explorer** selects the installed file.
3. Run the following with the target Unity project open, from its root, in the same Windows user session.

```powershell
$dialog = Join-Path $env:LOCALAPPDATA 'UnityPipelineExtension\bin\unity-dialog.exe'
& $dialog doctor --json
& $dialog list --project-path . --json
```

The tool only recognizes supported native message boxes. An empty list cannot rule out other modal windows. Inspect the target, message and button before any answer. Never replay an action with an unknown outcome.

**Updates.** All projects for the current user share this installation. **Refresh** compares the installed file to the bundled SHA-256. **Replace** asks for confirmation if the files differ. Close any active tool processes first. The checksum detects a damaged copy. Install only packages from a trusted source.

**Removal.** Uninstalling the UPM package leaves the independent tool in place. To remove it, delete only the installed `unity-dialog.exe` shown above. PATH is unchanged. Other platforms can use the Editor extension without this tool.

### Optional agent skill

Installing the EXE and teaching an agent how to find it are independent actions. Select **Show bundled skill** to review [SKILL.md](../Skills~/unity-dialog/SKILL.md). Click **Install skill** to copy only that file to `%USERPROFILE%\.agents\skills\unity-dialog\SKILL.md` for the current Windows user. Codex scans this [user skill location](https://developers.openai.com/codex/skills/). If it does not appear, restart Codex. Other clients can use **Show bundled skill** and copy the entire `unity-dialog` folder to their own skills location.

Try `$unity-dialog Inspect native dialogs blocking the Unity project in this directory. Do not press any buttons.` The skill gives the agent the full tool path and steps for a read-only check. It cannot grant access to another desktop session or bypass a sandbox. A user must authorize the intended action before the agent answers a prompt.

If `doctor` succeeds but `list` reports `ACCESS_DENIED`, the tool is installed. Check whether the agent can access the Editor in the same interactive Windows session. Changing PATH will not grant that access.

**Refresh** checks for a different skill. **Replace skill** asks for confirmation and overwrites only the installed SKILL.md. Back up local edits first. Removing the package leaves the skill in place. To remove it separately, delete the installed SKILL.md after checking for your own edits.

## Try the sample

In Package Manager, find **Unity Pipeline Extension → Samples → Greeting Window** and select **Import**. Wait for compilation, then open **Window → Unity Pipeline Extension → Greeting**. The sample keeps all state in its own Editor window. It needs no test assembly, lab marker or scene.

Run the following in one PowerShell session. It looks up the sample by its full type name, changes the field, submits once and reads a separate label.

```powershell
function Invoke-GreetingCommand {
    $raw = unity --json command --project-path . @args
    if ($LASTEXITCODE) { throw "Unity CLI failed. $raw" }
    $raw | ConvertFrom-Json
}

$windows = (Invoke-GreetingCommand upe.window list).windows
$target = @($windows | Where-Object type -eq 'Upe.Samples.GreetingWindow')
if ($target.Count -ne 1) { throw 'Open exactly one Greeting window.' }
$wid = $target[0].windowId

function Get-GreetingControl($selector) {
    $q = Invoke-GreetingCommand upe.ui query --window-id $wid --selector $selector
    if ($q.truncated -or $q.matches.Count -ne 1) { throw "Expected one match for $selector" }
    $q.matches[0]
}

$field = Get-GreetingControl '#recipient'
$write = Invoke-GreetingCommand upe.ui set --window-id $wid --element-id $field.elementId --value Ada
if (!$write.verified) { throw 'Check the name field before continuing.' }
$button = Get-GreetingControl '#greet'
Invoke-GreetingCommand upe.ui click --window-id $wid --element-id $button.elementId
(Get-GreetingControl '#greeting').text
```

The last line should print **Hello, Ada!**. A successful click reports `dispatched`. Reading the label confirms the callback ran. Close the sample manually or run `Invoke-GreetingCommand upe.window close --window-id $wid`.

## Command reference

Use `unity --json command <group> <action>` followed by the flags below. All actions except `list` need `--window-id`. The PowerShell example above assigns it to `$wid`.

| Group | Action | Additional arguments and behavior |
| --- | --- | --- |
| `upe.window` | `list` | Returns loaded windows with type, title, attachment, focus and ID. Titles can repeat. |
| | `inspect` | Reports geometry, scale, UI type and available window actions. |
| | `focus` | Requests focus and checks the focused window. |
| | `close` | Requires `Upe.ISafeClose` and no unsaved changes. |
| `upe.ui` | `tree` | Optional `--root-id` continues from a tree node. Each response is capped at 500 nodes and depth 12. |
| | `query` | `--selector '#recipient'` returns up to 500 matches and their available actions. |
| | `set` | `--element-id ID --value Ada` for editable, immediate text. Use `true` or `false` for a toggle. |
| | `select` | `--element-id ID --option Mobile` selects an exact, unique dropdown choice. |
| | `scroll` | `--element-id ID --y 60` sets a ScrollView offset within range. Requery all controls in that window afterwards. |
| | `click` | `--element-id ID` sends one submit event to a button. |
| `upe.imgui` | `snapshot` | Returns live dimensions, scale, allowed action bounds and a frame ID for a focused adapter. |
| | `click` | `--frame-id ID --x X --y Y` sends a mouse press and release within those bounds. |

### IDs and selectors

- List windows again after a domain reload or a window closes. Check the type and attachment before choosing a target.
- Select by name (`#recipient`), USS class (`.toolbar`) or exact type (`Button`). A space matches descendants. `.toolbar > Button` matches direct children. Use one token per element. Combined CSS selectors and pseudo-classes are unsupported.
- A write requires exactly one match from a new query. Check `actions` and `truncated`. Tree IDs are for traversal. A write ID expires after 30 seconds and is single-use. Hidden or disabled controls, virtualized rows and password fields are not writable.
- Reparenting, changed selectors and rebinding can invalidate an ID. Unity 6 checks `dataSource` and binding path. Unity 2022.3 checks the binding instance and path. If those stay unchanged while the underlying object changes, query again before acting.
- A response with `verified: true` confirms the immediate check. For `dispatched` or `unknown`, inspect the business result before retrying any action.

### Adapting an Editor window

Reference `Upe.Core` from an Editor-only assembly. Implement the marker `Upe.ISafeClose` only on windows safe to close programmatically. Keep `hasUnsavedChanges` accurate. The sample demonstrates this opt-in.

An IMGUI adapter implements `Upe.IImguiTarget`. Publish `PixelScale`, `Zoom` and `ActionBounds` from the current layout, increment `Revision` when the layout or visibility changes, and increment `ActivationCount` once per successful action. Coordinates are GUI points from the content area's top left. A frame is single-use and expires after 10 seconds. Moving, resizing, retitling or defocusing the window can invalidate it. A snapshot describes geometry and contains no image. Arbitrary IMGUI windows cannot be clicked.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No `upe.*` commands | Check `unity status --project-path .`, compilation, and the resolved `com.unity.pipeline` version. Without Pipeline only the core assembly builds. |
| Duplicate assembly names | Remove the old `com.local` package and any duplicate embedded source. Keep exactly one copy of Pipeline. |
| `STALE_WINDOW`, `STALE_ELEMENT` or `STALE_FRAME` | Reacquire the window, control or frame. Verify its identity and current state. |
| `DETACHED_WINDOW` or `ELEMENT_UNAVAILABLE` | Focus the intended tab and check that the control is visible, enabled and writable. |
| `UNAVAILABLE_FRAME` | Check adapter support, focus and the first layout pass. |
| CLI waits while a modal dialog is open | Resolve the dialog in the Editor. Inspect the pending action before submitting again. |

To remove the package, first remove any imported Greeting Window sample from the project's Samples folder and any custom references to `Upe.Core`. Remove the extension in Package Manager. Pipeline has an independent installation lifecycle.
