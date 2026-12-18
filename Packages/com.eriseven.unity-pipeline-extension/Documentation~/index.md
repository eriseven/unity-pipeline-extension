# Unity Pipeline Extension manual

[Quick start](../README.md) · [简体中文](../README.zh-CN.md) · [Changes](../CHANGELOG.md)

Run commands from the project directory in PowerShell 7. Use `--project-path` with the intended project if you run them elsewhere. Keep the interactive Editor open. A blocked main thread cannot service requests.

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
