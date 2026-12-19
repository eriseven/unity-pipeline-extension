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
| `Tools~/win-x64`, `Tools~/osx-arm64` | Self-contained Unity Dialog executable, SHA-256 checksum and third-party notices for offline installation |

All assemblies target the Editor. Keep the `com.unity.pipeline` version define and constraint in both Commands and Tests in sync. Keep Core free of Pipeline references. The official package and the 2022.3 backport share an ID. A mandatory registry dependency would interfere with host selection.

When moving a Unity asset, move its existing `.meta` with it. Import new files in the development Editor and include generated metadata in version control. Folders ending in `~` are ignored by normal asset import. Sample scripts compile when the user imports the sample into Assets.

## Build and verify a package

Use PowerShell 7.3 or newer (`System.Formats.Tar`), npm and tar. Run commands from the repository root. The package ID and version come from [package.json](../Packages/com.eriseven.unity-pipeline-extension/package.json). Start with an unused build directory.

```powershell
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpePackage.ps1
./Tools/Publish-Upe.ps1 -PackageOnly -BuildName candidate
$archive = (Get-Item ./dist/candidate/*.tgz).FullName
./Tools/Test-UpePackage.ps1 -Archive $archive
Get-FileHash $archive -Algorithm SHA256
Get-Content ./dist/candidate/SHA256SUMS
```

The package-only path needs no .NET SDK and runs neither payload. It reads the Windows PE product version, ignoring build metadata after `+`. A stale EXE with a matching checksum still fails. Update both platforms from the same version before assembling a release. Each native build checks its own `doctor` version against the UPM manifest.

Windows npm drops the Mac execute bit. The publisher restores mode `0755` on the Mac executable in the tar stream. Verification checks the manifest, changelog, samples, GUIDs, Editor assembly constraints, entry types, paths, file contents and that mode. Check the signature and launch the extracted tool on Apple Silicon separately. A failed build may leave a partial directory. Use a new build name on the next attempt. With no explicit build name, `-PackageOnly` uses the manifest version.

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

## Apple Silicon preview

Use a native arm64 shell and Unity 6000.6.9f1. See the [scope and acceptance criteria](macos-arm64-plan.md) and [current evidence](validation.md). Keep scripts in PowerShell 7. The Mac solution separates the shared tests and platform tests from the Windows Desktop projects. Rebuilding the Mac payload requires the .NET 10 SDK with its runtime notices. The AppKit host tests also use clang.

```powershell
dotnet build Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release -m:1
dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpeMacHost.ps1 -ReadOnly
```

The script first checks mutual exclusion and replay protection across two processes with a simulated dialog. Run this part alone after the Debug probe build with `dotnet Tools/UnityDialog/tests/MacHost/bin/Debug/net10.0/MacProbe.dll --receipts`. Use `--supervisor` instead to check a 1 MiB worker response and the nine-second timeout for a stalled answer. Both tests run without Accessibility permission.

The AppKit fixture has an independent deadline. The script verifies that it closes, that Release rejects its PID and that native references are released. Exit 4 means Accessibility was denied. Check the actual calling app in System Settings with the user. Do not continue to interactive response tests until the read-only round passes. Then run `./Tools/Test-UpeMacHost.ps1` for the isolated D05–D07 responses. Only Debug accepts a test host by explicit PID. AppKit may activate each new alert on startup. D07 checks activation events during the responses and requires at least one background host. Leave the test windows untouched until they close.

The default open-source build uses the SDK’s ad hoc signature. Developer ID and Apple notarization are optional for this channel. Verify the signature and publish the archive checksums with the matching source and build scripts. Warn users about Gatekeeper on first launch. A passing signature check alone does not guarantee Gatekeeper acceptance. The script only refreshes the current platform in the package, so verify the other platform's version before releasing.

```powershell
./Tools/Publish-Upe.ps1 -BuildName mac-preview
$archive = (Get-Item ./dist/mac-preview/*.tgz).FullName
$lab = ./Tools/New-UpeLab.ps1 -Name UpeLabMac -Archive $archive
$exe = (Resolve-Path ./dist/mac-preview/unity-dialog/unity-dialog).Path
& $exe doctor --json
./Tools/Test-UpeMacDoctor.ps1 -Exe $exe -Count 100
```

The startup test counts both valid access denials and granted responses. Check the totals before proceeding. Only a granted response permits the AX tests.

Open the isolated lab in the interactive Editor, check its console and record auto-tick. Enable auto-tick temporarily when necessary. Run the same Editor and Extended checks as on Windows. The lab excludes the template's startup tutorial and its LFS icon. For a real upgrade test, use a second trusted local Mac build with a different digest and run the following. It redirects the installer into a unique lab directory, verifies shell quoting, hash, execution and removal, and exits 4 if the authorized query remains blocked.

```powershell
./Tools/Test-UpeMacInstall.ps1 -Project $lab -PreviousTool $previousMacBuild
& $exe list --project-path $lab --json
```

After the host tests and access checks succeed, open a clean SampleScene in this lab. To test the installed copy, add `-TestInteraction` to the MacInstall command above. This runs `Test-UpeDialogs.ps1` and `Test-UpeBlocking.ps1` before uninstalling. For a standalone build, run those two scripts directly with `-Project $lab -Exe $exe`. The tests save or reload only their own disposable scenes. Restore auto-tick and verify the original scene and console before closing. A missing permission or unverified action blocks acceptance. See the Windows section for probe recovery.

For a channel requiring Developer ID, use `-SigningIdentity` on the full build with a Developer ID Application identity, complete Apple notarization, and verify the downloaded artifacts. Update the installer and package documentation to reflect that build. Repackage, recalculate hashes and repeat acceptance tests after changing the executable. Only describe a build as notarized after verifying it.

The [M5 release checklist](windows-release-acceptance.md) tracks the exact combined archive. Windows x64 and Apple Silicon passed with the same 0.4.0-preview.1 tarball. Preserve the archive bytes across machines, including the Windows-built tar headers.

For the [M5 handoff](macos-m5-handoff.md), use a fresh Git checkout. Two generated Windows files have explicit CRLF checkout rules so their bytes match the Windows ZIP and tgz even on Mac. A previous checkout can retain LF for unchanged files after a pull. The handoff script verifies the original transfer and archives before any interactive tests. Pass the verified Mac binary to `Test-UpeMacHost.ps1 -ReleaseExe` to test rejection of the live fixture with the actual candidate.

## Distribute a release

1. Update the semantic version in the package manifest and add a dated entry to its changelog. Keep the two pairs of READMEs, sample instructions and supported Editor matrix in sync. Preserve old validation records.
2. Build a fresh tarball. Test this exact file in both labs. Verify that the package includes the MIT license and only the approved executables in `Tools~/win-x64` and `Tools~/osx-arm64`. Exclude the host, build tools and test marker.
3. Commit the source, metadata, scripts, docs and relevant host lockfile changes. Keep generated outputs in the ignored `dist/` directory.
4. For direct UPM distribution, provide the tested `.tgz` and `SHA256SUMS`. For a tagged release on [eriseven/unity-pipeline-extension](https://github.com/eriseven/unity-pipeline-extension), push an annotated version tag after approval. Pin the [Git installation URL](../README.md#install) to that tag and verify it in a clean consumer project. Keep `?path=/Packages/com.eriseven.unity-pipeline-extension` before the revision.
5. Stage the accepted tarball, Windows ZIP and Apple Silicon tar.gz without repacking. Generate a separate `SHA256SUMS` for these three downloads. Keep the original handoff checksums intact. Upload the four files to a draft release, verify the assets and mark preview versions as prereleases. Download and check the published files.
6. For a private scoped registry, configure the registry and `com.eriseven` scope in the consuming project. Publish only the verified package to the intended registry. Check the resolved source and version in the consumer's lockfile. The local build scripts do not publish to a registry, create tags or upload releases.

## Optional Windows utility

Use Windows x64, an interactive desktop and .NET SDK 10 to rebuild the [dialog tool](../Tools/UnityDialog/README.md). Update its version in `Tools/UnityDialog/Directory.Build.props` when changing the CLI. Run `./Tools/Update-UpeDialog.ps1` to rebuild only the payload. The combined build below runs that script, validates the tarball and produces a separate ZIP with the same executable.

Commit the executable, checksum and runtime notices in `Tools~/win-x64` together with the source changes. Git installations and `-PackageOnly` builds use those files directly. The executable is stored as a regular Git binary so that Git installations do not depend on LFS for this file. The published EXE works on its own. Do not copy build folders into the package.

```powershell
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName windows
$archive = (Get-Item ./dist/windows/*.tgz).FullName
./Tools/Test-UpePackage.ps1 -Archive $archive -WindowsZip ./dist/windows/unity-dialog-win-x64.zip
Expand-Archive ./dist/windows/unity-dialog-win-x64.zip -DestinationPath ./Library/UpeWindows
$exe = (Resolve-Path ./Library/UpeWindows/unity-dialog/unity-dialog.exe).Path
& $exe doctor --json
./Tools/Test-UpeHost.ps1 -ReleaseExe $exe
```

The .NET 10.0.16 Windows Desktop runtime pack contains only LICENSE. When its separate notices file is absent, the build checks the original NuGet archive before accepting that layout. Keep the runtime packs and their nupkg files together. The Core runtime license and notices remain required.

For the full native regression, use both fresh labs above with English labels. In the empty backport lab, save the initial clean default scene as `Assets/Scenes/SampleScene.unity` first. The tests deliberately raise dialogs and can save or reload disposable test scenes. Record the previous auto-tick setting, temporarily enable it and restore it after the test to allow queued callbacks to run.

```powershell
$lab = $official # repeat with $legacy
unity --json command scene open --path Assets/Scenes/SampleScene.unity --project-path $lab
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeWindowsInstall.ps1 -Project $lab -PreviousTool $previousWindowsBuild -Exe $exe -TestInteraction
```

Set `$previousWindowsBuild` to a trusted, different local release saved before the rebuild. The Windows check opens the actual setup menu and redirects the two installers into a fresh lab profile. It tests installation, cancellation, confirmed replacement, Explorer selection, lookup without PATH and removal. With `-TestInteraction` it reruns Dialogs and Blocking from the installed copy. Keep the lab available until it finishes. Automatic agent selection requires a separate test in a fresh agent session.

If interrupted, inspect the current dialog and test run ID before cleanup. Once the action has finished, call `unity command upe.probe cleanup --run-id <run-id> --project-path <lab>` for that run.

## Optional Windows Native AOT build

The Windows default still uses the managed provider. To build the experimental backend separately, use x64 PowerShell 7.3+, .NET 10 SDK with NuGet restore, Visual Studio C++ x64 tools and the Windows SDK. Use an unused directory for every invocation. See the [Windows results](windows-native-aot-results.md) for exact tool versions and limits.

```powershell
$run = Join-Path $PWD "artifacts/windows-aot/$([guid]::NewGuid().ToString('N'))"
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpePackage.ps1
./Tools/Build-UpeWindowsAot.ps1 -Output "$run/debug" -Configuration Debug
./Tools/Build-UpeWindowsAot.ps1 -Output "$run/release"
$debugExe = "$run/debug/publish/unity-dialog.exe"
$exe = "$run/release/publish/unity-dialog.exe"
& $exe doctor --json
```

The script invokes MSVC and links UpeWinNative.lib directly into the worker executable. The same binary supervises its own worker. Only the EXE is needed at runtime. Keep symbols, compiler maps, imports and build.json alongside the evidence. For a size comparison, use `-Optimization Default` and `-Optimization Size` in separate directories. `-Stage Minimal`, `Cli` and `ReadOnly` are measurements. Only `Full` includes dispatch. The PE product name identifies the stage and configuration.

Before changing the protocol, save a trusted Debug directory built from the baseline, including its dependencies. Set `$legacyDebug` to its unity-dialog.exe. Use the same interactive session for the following tests. Debug accepts the disposable host only by explicit PID. Release must reject it. The fault tests intentionally stall a worker, test receipt reuse across versions and check the host's own call log. Let the hosts expire before rebuilding them.

```powershell
./Tools/Test-UpeWindowsRead.ps1 -DebugExe $debugExe -LegacyDebug $legacyDebug
./Tools/Test-UpeHost.ps1 -DebugExe $debugExe -ReleaseExe $exe -LegacyDebug $legacyDebug
./Tools/Measure-UpeWindows.ps1 -Project $lab -Baseline $previousWindowsBuild -Candidate $exe -Output "$run/bench"
```

Use an idle marked lab for measurement. The first invocation of each pair is separate from the 100 warm doctor and 30 warm list calls per version. CSV timings include both processes and output transport. Memory is the observed peak of the supervising process only. For both Editor versions create fresh labs with `-Archive` to avoid an older Editor rewriting metadata in a linked working package. Restore the original scene and auto-tick after each run. Never retry a lost answer.

### Assemble an AOT candidate

A full publish writes the package payload. Run it in a fresh source copy and keep the checked-in Windows and Mac tools unchanged in the development tree. The commands below include tracked files and non-ignored additions to the build scripts. Use the build directory whose EXE you tested. Keep its assets, link response file and NuGet cache for license collection. For an independent Windows build, omitting `-AotBuild` with `-WindowsAot` builds a new Full Release. Validate those new bytes separately.

```powershell
$src = (New-Item -ItemType Directory "$run/source").FullName
$pkg = 'Packages/com.eriseven.unity-pipeline-extension'
$files = git -c core.quotepath=false ls-files --cached --others --exclude-standard -- Tools $pkg contracts
if ($LASTEXITCODE) { throw 'File inventory failed' }
foreach ($file in $files) {
    $null = [IO.Directory]::CreateDirectory((Split-Path "$src/$file"))
    [IO.File]::Copy("$PWD/$file","$src/$file")
}
& "$src/Tools/Publish-Upe.ps1" -WindowsAot -AotBuild "$run/release" -BuildName aot
$out = "$src/dist/aot"
$archive = (Get-Item "$out/*.tgz").FullName
$zip = "$out/unity-dialog-win-x64.zip"
& "$src/Tools/Test-UpePackage.ps1" -WindowsAot -Archive $archive -WindowsZip $zip
./Tools/Test-UpeAotPackage.ps1 -Package "$src/$pkg" -Output "$run/negative"
Expand-Archive -LiteralPath $zip -DestinationPath "$run/zip"
$exe = "$run/zip/unity-dialog/unity-dialog.exe"
```

For a package-only rebuild of the staged AOT payload, pass both `-PackageOnly` and `-WindowsAot`. Offline checks on Mac also require `-WindowsAot` for this candidate. Repeat the two Editor tests, standalone and redirected installation workflows above with the same archive. Compare the installed hashes and Player contents. Never publish a different payload under the existing release version.

## Unity references

- [Package layout](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-layout.html)
- [Create package samples](https://docs.unity3d.com/6000.0/Documentation/Manual/cus-samples.html)
- [Git dependencies and subdirectories](https://docs.unity3d.com/6000.0/Documentation/Manual/upm-git.html)
