# Unity Pipeline Extension

**English** · [简体中文](README.zh-CN.md) · [Manual](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md) · [Changelog](Packages/com.eriseven.unity-pipeline-extension/CHANGELOG.md) · [Issues](https://github.com/eriseven/unity-pipeline-extension/issues) · [MIT license](Packages/com.eriseven.unity-pipeline-extension/LICENSE.md)

Control Unity Editor windows from Unity CLI. Find the right window even when titles repeat, query UI Toolkit controls, change a field, submit a button and verify the result. IMGUI clicks require an adapter on the target window.

**UPM package** `com.eriseven.unity-pipeline-extension` · **Minimum Editor** Unity 2022.3 · **Scope** Editor only

## Install

Install Unity CLI and one source of `com.unity.pipeline` first. Pipeline is optional at compile time. Without it, the core assembly loads and the CLI commands stay disabled.

| Target Editor | Pipeline source | Tested on Windows |
| --- | --- | --- |
| Unity 2022.3 | [Unity 2022.3 backport](https://github.com/eriseven/unity-pipeline-backport) | 2022.3.62f3 · Pipeline 1.1.0 · CLI 1.4.0 |
| Unity 6 | Official `com.unity.pipeline` 1.1.0 or later | 6000.6.9f1 · Pipeline 1.1.0 · CLI 1.4.0 |

**Upgrading from 0.1.x?** Back up local edits and remove `com.local.unity-pipeline-extension` first. Check for an embedded copy under `Packages/`. Replace the old ID in `testables` if present. The assembly names, existing GUIDs and `upe.*` command names are unchanged. Installing both IDs creates conflicts.

In **Window → Package Manager**, click **+** and choose one installation method.

| Source | What to select |
| --- | --- |
| Tarball | Install from tarball and select `com.eriseven.unity-pipeline-extension-0.2.0.tgz`. [Build it locally](#build-the-upm-package) if needed. |
| Local checkout | Install from disk and select [the package manifest](Packages/com.eriseven.unity-pipeline-extension/package.json). This links the source directory. |
| GitHub | Install from Git URL and paste the URL below to use the [main branch](https://github.com/eriseven/unity-pipeline-extension/tree/main). For a reproducible install, replace `main` with a full commit SHA. |

```text
https://github.com/eriseven/unity-pipeline-extension.git?path=/Packages/com.eriseven.unity-pipeline-extension#main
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

A dispatched event may still need a business-state check. Read the result before retrying. For native Windows message boxes, see the [separate dialog utility](Tools/UnityDialog/README.md). The utility ships outside UPM.

## Build the UPM package

From the repository root with PowerShell 7, npm and tar available, run

```powershell
./Tools/Publish-Upe.ps1 -PackageOnly
```

This creates the tarball and `SHA256SUMS` in `dist/0.2.0/`. It checks metadata and archive contents, needs no .NET SDK, and uploads nothing. For another build, pass a fresh `-BuildName`.

## Repository guide

| Location | Purpose |
| --- | --- |
| [Packages/com.eriseven.unity-pipeline-extension](Packages/com.eriseven.unity-pipeline-extension/) | Single UPM source with Editor code, tests, sample, offline manual and license |
| `Assets/`, `ProjectSettings/`, `Packages/manifest.json` | Unity 6 development host |
| [Tools](Tools/) and [contracts/v1](contracts/v1/) | Build scripts, isolated test projects, optional native utility and JSON contracts |
| [Maintainer guide](docs/maintaining.md) | Development, verification, versioning and distribution |
| [Validation history](docs/validation.md) · [Design notes](docs/unity-editor-automation-design.md) | Test evidence and original design, in Chinese |
