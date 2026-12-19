# Unity Pipeline Extension

English · [简体中文](README.zh-CN.md) · [Command reference](Documentation~/index.md) · [Changelog](CHANGELOG.md)

Use Unity CLI to inspect Editor windows, submit UI Toolkit controls and click buttons in IMGUI windows that explicitly support automation. All assemblies are Editor-only. The package includes optional native dialog tools for Windows x64 and Apple Silicon (preview).

## Install

In **Window → Package Manager**, choose **+ → Install package from Git URL** to install from [GitHub](https://github.com/eriseven/unity-pipeline-extension). Use this URL for the extension in step 3.

```text
https://github.com/eriseven/unity-pipeline-extension.git?path=/Packages/com.eriseven.unity-pipeline-extension#main
```

1. Install Unity CLI and **one** source of `com.unity.pipeline` 1.1.0 or later. Use the [2022.3 backport](https://github.com/eriseven/unity-pipeline-backport) on Unity 2022.3 or the official package on Unity 6. UPM does not install Pipeline automatically.
2. Upgrading from 0.1.x? Remove `com.local.unity-pipeline-extension` first, including any embedded copy. Update any `testables` entry to `com.eriseven.unity-pipeline-extension`. Both IDs contain the same assemblies.
3. Use the Git URL above, install from tarball with the extension's `.tgz`, or install from disk with this folder's `package.json`. Unity 2022.3 labels these actions **Add**.
4. Wait for compilation. Run these commands in the target project with the Editor open.

```powershell
unity status --project-path .
unity command --query 'upe\.' --project-path .
unity --json command upe.window list --project-path .
```

## Apple Silicon preview

Tested locally on native arm64 Unity 6000.6.9f1 with Pipeline 1.1.0 and CLI 1.4.0. The preview handled standard question, save and reload prompts with Accessibility permission. The open-source build uses an ad hoc signature without Apple notarization. Intel and Rosetta are outside this preview.

**First launch on macOS.** If macOS cannot verify the developer or check for malware, confirm the download source and compare its SHA-256 with a trusted release checksum. Only then consider **System Settings → Privacy & Security → Open Anyway** after the first blocked launch. Confirm and rerun the command. Stop on damage, malware or a checksum mismatch. See [Apple’s guidance](https://support.apple.com/en-us/102445).

Choose **Window → Unity Pipeline Extension → Unity Dialog → Install**, then paste **Copy command** into Terminal. On `ACCESS_DENIED`, review the calling app in **System Settings → Privacy & Security → Accessibility**. See the [Mac setup and removal guide](Documentation~/index.md#unity-dialog-on-apple-silicon).

## Install Unity Dialog on Windows

Upgrading from 0.3.0? Click **Refresh**, check the install path and confirm **Replace**. Run `doctor --json` and verify version `0.4.0-preview.1`, architecture `X64` and backend `windows-uia`.

Open **Window → Unity Pipeline Extension → Unity Dialog** and click **Install**. Choose **Copy command** and paste it into PowerShell to check the installation. No network access, .NET installation or PATH change is required. The [offline guide](Documentation~/index.md#unity-dialog-on-windows) covers replacement and removal.

For Codex, click **Install skill** in the same window. Try `$unity-dialog Check this project for blocking dialogs without clicking anything.` See [skill setup](Documentation~/index.md#optional-agent-skill) for other clients, updates and removal.

## Try a complete interaction

Import **Greeting Window** from this package's **Samples** tab. Open **Window → Unity Pipeline Extension → Greeting**. Follow the [walkthrough](Documentation~/index.md#try-the-sample) to set a name, submit the button once and read back the greeting.

Use fresh IDs from a unique query for every write. The Editor must be responsive. A native modal dialog can block all three command groups.

[MIT license](LICENSE.md)
