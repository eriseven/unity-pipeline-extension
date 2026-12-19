# Unity Pipeline Extension

**English** · [简体中文](README.zh-CN.md) · [Manual](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md) · [Changelog](Packages/com.eriseven.unity-pipeline-extension/CHANGELOG.md) · [Issues](https://github.com/eriseven/unity-pipeline-extension/issues) · [MIT license](Packages/com.eriseven.unity-pipeline-extension/LICENSE.md)

Control Unity Editor windows from Unity CLI. Find the right window even when titles repeat, query UI Toolkit controls, change a field, submit a button and verify the result. IMGUI clicks require an adapter on the target window.

**UPM package** `com.eriseven.unity-pipeline-extension` · **Minimum Editor** Unity 2022.3 · **Scope** Editor only

## Install

[Download 0.4.0-preview.1](https://github.com/eriseven/unity-pipeline-extension/releases/tag/v0.4.0-preview.1). For Unity Package Manager, choose the `.tgz` under **Assets**. It includes both native tools. The Windows ZIP and Apple Silicon tar.gz are optional standalone downloads. Compare your file's SHA-256 with `SHA256SUMS` before installing.

Install Unity CLI and one source of `com.unity.pipeline` first. Pipeline is optional at compile time. Without it, the core assembly loads and the CLI commands stay disabled.

| Target Editor | Pipeline source | Tested on Windows |
| --- | --- | --- |
| Unity 2022.3 | [Unity 2022.3 backport](https://github.com/eriseven/unity-pipeline-backport) | 2022.3.62f3 · Pipeline 1.1.0 · CLI 1.4.0 |
| Unity 6 | Official `com.unity.pipeline` 1.1.0 or later | 6000.6.9f1 · Pipeline 1.1.0 · CLI 1.4.0 |

**Upgrading from 0.1.x?** Back up local edits and remove `com.local.unity-pipeline-extension` first. Check for an embedded copy under `Packages/`. Replace the old ID in `testables` if present. The assembly names, existing GUIDs and `upe.*` command names are unchanged. Installing both IDs creates conflicts.

In **Window → Package Manager**, click **+** and choose one installation method.

| Source | What to select |
| --- | --- |
| Tarball | Install from tarball and select `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz`. [Build it locally](#build-the-upm-package) if needed. |
| Local checkout | Install from disk and select [the package manifest](Packages/com.eriseven.unity-pipeline-extension/package.json). This links the source directory. |
| GitHub | Choose **Install package from git URL** and paste the version-pinned URL below. |

```text
https://github.com/eriseven/unity-pipeline-extension.git?path=/Packages/com.eriseven.unity-pipeline-extension#v0.4.0-preview.1
```

The repository root is a Unity 6 development project. Use the package subdirectory for Git installs. Unity 2022.3 users can consume the package directly without opening the development project.

## First run

Run from the target project's root after the Editor finishes compiling.

```powershell
unity status --project-path .
unity command --query 'upe\.' --project-path .
unity --json command upe.window list --project-path .
```

For a reproducible write, import **Greeting Window** under the package's **Samples** tab. Open **Window → Unity Pipeline Extension → Greeting**. The [sample walkthrough](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#try-the-sample) enters `Ada`, submits once and reads back `Hello, Ada!`.

| Group | Commands | Important constraint |
| --- | --- | --- |
| `upe.window` | `list`, `inspect`, `focus`, `close` | Only windows implementing `Upe.ISafeClose` with no unsaved changes can close. |
| `upe.ui` | `tree`, `query`, `set`, `select`, `scroll`, `click` | Use a unique query for each write. IDs are single-use and expire after 30 seconds. |
| `upe.imgui` | `snapshot`, `click` | Use a focused `Upe.IImguiTarget` and a fresh frame within 10 seconds. |

A dispatched event may still need a business-state check. Read the result before retrying.

## Apple Silicon preview

Tested locally on native arm64 Unity 6000.6.9f1 with Pipeline 1.1.0 and CLI 1.4.0. The preview handled standard question, save and reload prompts with Accessibility permission. The open-source build uses an ad hoc signature without Apple notarization. Intel and Rosetta are outside this preview.

**First launch on macOS.** If macOS cannot verify the developer or check for malware, confirm the download source and compare its SHA-256 with a trusted release checksum. Only then consider **System Settings → Privacy & Security → Open Anyway** after the first blocked launch. Confirm and rerun the command. Stop on damage, malware or a checksum mismatch. See [Apple’s guidance](https://support.apple.com/en-us/102445).

Choose **Window → Unity Pipeline Extension → Unity Dialog → Install**, then paste **Copy command** into Terminal. On `ACCESS_DENIED`, review the calling app in **System Settings → Privacy & Security → Accessibility**. See the [Mac setup and removal guide](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-apple-silicon).

## Unity Dialog on Windows

Upgrading from 0.3.0? Click **Refresh**, check the install path and confirm **Replace**. Run `doctor --json` and verify version `0.4.0-preview.1`, architecture `X64` and backend `windows-uia`.

The package includes a self-contained Windows x64 executable for [native message boxes](Tools/UnityDialog/README.md). Before a dialog blocks the Editor, open **Window → Unity Pipeline Extension → Unity Dialog**. Click **Install**, then **Copy command** and paste into PowerShell to run the health check. This menu works without Pipeline.

The installer verifies SHA-256 and copies the tool to `%LOCALAPPDATA%\UnityPipelineExtension\bin\unity-dialog.exe`. It does not launch the tool, change PATH or download anything. All projects for this Windows user share that copy. After a package update, use **Refresh** and confirm **Replace** if needed. [Removal instructions](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-windows).

## Use with Codex

Click **Install skill** in the same window to install the [unity-dialog skill](Packages/com.eriseven.unity-pipeline-extension/Skills~/unity-dialog/SKILL.md) for the current user on Windows or Apple Silicon. It locates the installed tool without changing PATH. Try `$unity-dialog Check this Unity project for blocking dialogs without clicking anything.` For other agents, use **Show bundled skill** and copy the folder to the client's skills directory. [Setup, updates and removal](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#optional-agent-skill).

## Build the Apple Silicon tool from source

To build the Mac tool from reviewed source, install PowerShell 7 and the .NET 10 SDK and run `pwsh -NoProfile -File Tools/Update-UpeDialog.ps1` at the repository root. This updates the bundled Mac tool and its checksum before packaging.

## Build the UPM package

From the repository root with PowerShell 7.3+, npm and tar available, run

```powershell
./Tools/Publish-Upe.ps1 -PackageOnly
```

This creates the tarball and `SHA256SUMS` in `dist/0.4.0-preview.1/`. It verifies both bundled executables, metadata and archive contents, needs no .NET SDK, and uploads nothing. For another build, pass a fresh `-BuildName`.

## Repository guide

| Location | Purpose |
| --- | --- |
| [Packages/com.eriseven.unity-pipeline-extension](Packages/com.eriseven.unity-pipeline-extension/) | Single UPM source with Editor code, tests, sample, offline manual and license |
| `Assets/`, `ProjectSettings/`, `Packages/manifest.json` | Unity 6 development host |
| [Tools](Tools/) and [contracts/v1](contracts/v1/) | Build scripts, isolated test projects, optional native utility and JSON contracts |
| [Maintainer guide](docs/maintaining.md) | Development, verification, versioning and distribution |
| [Validation history](docs/validation.md) · [Design notes](docs/unity-editor-automation-design.md) | Test evidence and original design, in Chinese |
