# Maintaining Unity Pipeline Extension

[English overview](../README.md) · [简体中文](../README.zh-CN.md) · [Validation history](validation.md)

## Source layout

Open the repository root in the Editor specified by [ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt). Unity discovers the embedded package automatically. Edit [the package directory](../Packages/com.eriseven.unity-pipeline-extension/) directly. The host has its own render pipeline, input configuration and scene. Do not export the whole project or downgrade it to test an older Editor.

| Package path | Responsibility |
| --- | --- |
| `package.json` | Package identity, minimum Unity version, sample catalog and npm file allowlist |
| `Editor/Core` | Window and element identity, selectors, UI actions and IMGUI frame checks in `Upe.Core` |
| `Editor/Commands` | One command class per CLI group and a shared result/error handler in `Upe.Commands` |
| `Tests/Editor` | EditMode tests in `Upe.Tests`. The `Probes/` folder contains test windows and lab commands. |
| `Samples~/GreetingWindow` | Importable example with its own Editor-only assembly |
| `Documentation~/index.md` | Offline reference and executable quick start |
| `Skills~/unity-dialog/SKILL.md` | Standalone agent instructions. Keep the lookup path, command examples, token lifetime and risk handling aligned with the installed tool. |
| `Tools~/win-x64` | Self-contained Unity Dialog executable, SHA-256 checksum and third-party notices for offline installation |

All assemblies target the Editor. Keep the `com.unity.pipeline` version define and constraint in both Commands and Tests in sync. Keep Core free of Pipeline references. The official package and the 2022.3 backport share an ID. A mandatory registry dependency would interfere with host selection.

When moving a Unity asset, move its existing `.meta` with it. Import new files in the development Editor and include generated metadata in version control. Folders ending in `~` are ignored by normal asset import. Sample scripts compile when the user imports the sample into Assets.

## Build and verify a package

Use PowerShell 7, npm and tar. Run commands from the repository root. The package ID and version come from [package.json](../Packages/com.eriseven.unity-pipeline-extension/package.json). Start with an unused build directory.

```powershell
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpePackage.ps1
./Tools/Publish-Upe.ps1 -PackageOnly -BuildName candidate
$archive = (Get-Item ./dist/candidate/*.tgz).FullName
./Tools/Test-UpePackage.ps1 -Archive $archive
Get-FileHash $archive -Algorithm SHA256
Get-Content ./dist/candidate/SHA256SUMS
```

The package-only path skips .NET. It checks the manifest, changelog, samples, GUIDs, Editor assembly constraints and actual tar entries. A failed build may leave a partial directory. Use a new build name on the next attempt. With no explicit build name, `-PackageOnly` uses the manifest version.

## Test both Editors

Use a Windows desktop session with Unity CLI and both Editor versions installed. Supply a checkout of the [2022.3 Pipeline backport](https://github.com/eriseven/unity-pipeline-backport) containing its embedded package. Use a fresh lab name for each run.

```powershell
$official = ./Tools/New-UpeLab.ps1 -Name UpeLabOfficial -Archive $archive
$port = Read-Host 'Path to the Unity 2022.3 backport project'
$legacy = ./Tools/New-UpeLab.ps1 -Name UpeLabBackport -Archive $archive -BackportProject $port
```

Each lab lives under `Library/` and enables package tests via `testables`. Omitting `-Archive` links the working source for iteration. The legacy lab reads the Editor version and built-in module list from the backport host and links its Pipeline directory. It starts with empty Assets. Keep `Library/UpeTestLab` confined to disposable labs. It enables commands that can create test windows, change test scenes and raise modal dialogs.

Open each lab in the matching interactive Editor. Run this block once per lab, setting `$lab` to `$official` and then `$legacy`. Keep the target available for focus changes.

```powershell
$lab = $official
unity status --project-path $lab --until-ready
unity --json command console status --project-path $lab
unity command --query 'upe\.' --project-path $lab
unity --json command test run --project-path $lab -- --mode editor --filter-type assembly --filter Upe.Tests
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
unity --json command console status --project-path $lab
```

Expect all EditMode cases to pass, both scripts to finish and no compilation or console errors. Check the [sample walkthrough](../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#try-the-sample) from the lab root after importing the sample, then close the window and Editor. Record versions, results and gaps in [validation.md](validation.md).

## Distribute a release

1. Update the semantic version in the package manifest and add a dated entry to its changelog. Keep the two pairs of READMEs, sample instructions and supported Editor matrix in sync. Preserve old validation records.
2. Build a fresh tarball. Test this exact file in both labs. Verify that the package includes the MIT license and only the approved executable in `Tools~/win-x64`. Exclude the host, build tools and test marker.
3. Commit the source, metadata, scripts, docs and relevant host lockfile changes. Keep generated outputs in the ignored `dist/` directory.
4. For direct UPM distribution, provide the tested `.tgz` and `SHA256SUMS`. For a tagged release on [eriseven/unity-pipeline-extension](https://github.com/eriseven/unity-pipeline-extension), push an annotated version tag after approval. Replace `#main` in the [Git installation URL](../README.md#install) with the published tag and verify it in a clean consumer project. Keep `?path=/Packages/com.eriseven.unity-pipeline-extension` before the revision.
5. For a private scoped registry, configure the registry and `com.eriseven` scope in the consuming project. Publish only the verified package to the intended registry. Check the resolved source and version in the consumer's lockfile. The local build scripts do not publish to a registry, create tags or upload releases.

## Optional Windows utility

Use Windows x64, an interactive desktop and .NET SDK 10 to rebuild the [dialog tool](../Tools/UnityDialog/README.md). Update its version in `Tools/UnityDialog/Directory.Build.props` when changing the CLI. Run `./Tools/Update-UpeDialog.ps1` to rebuild only the payload. The combined build below runs that script, validates the tarball and produces a separate ZIP with the same executable.

Commit the executable, checksum and runtime notices in `Tools~/win-x64` together with the source changes. Git installations and `-PackageOnly` builds use those files directly. The executable is stored as a regular Git binary so that Git installations do not depend on LFS for this file. The published EXE works on its own. Do not copy build folders into the package.

```powershell
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName windows
Expand-Archive ./dist/windows/unity-dialog-win-x64.zip -DestinationPath ./Library/UpeWindows
$exe = './Library/UpeWindows/unity-dialog/unity-dialog.exe'
& $exe doctor --json
```

For the full native regression, use a fresh Unity 6 lab, open its SampleScene and run the following with English dialog labels. The tests deliberately raise dialogs and can save or reload disposable test scenes. For a background Editor, record the previous auto-tick setting, temporarily enable it and restore it after the test to allow queued callbacks to run.

```powershell
unity --json command scene open --path Assets/Scenes/SampleScene.unity --project-path $official
./Tools/Test-UpeDialogs.ps1 -Project $official -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $official -Exe $exe
```

If interrupted, inspect the current dialog and test run ID before cleanup. Once the action has finished, call `unity command upe.probe cleanup --run-id <run-id> --project-path <lab>` for that run.

## Unity references

- [Package layout](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-layout.html)
- [Create package samples](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-samples.html)
- [Git dependencies and subdirectories](https://docs.unity3d.com/6000.0/Documentation/Manual/upm-git.html)
