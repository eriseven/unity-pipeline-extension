# Changelog

## [0.4.0-preview.1] - 2026-12-19

- Add an Apple Silicon preview of Unity Dialog, its offline installer and zsh instructions. Verified native question, save and reload dialogs locally on arm64 Unity 6000.6.9f1. The default build uses ad hoc signing without Apple notarization. The installer includes English and Chinese first-launch and Accessibility guidance.
- Separate the .NET dialog tests from the Windows backend. Rebuild the self-contained Windows x64 tool for 0.4.0-preview.1.
- Reject mismatched Windows tool versions during packaging and preserve the Mac executable bit in archives built on Windows.

## [0.3.0] - 2026-12-19

### Added

- Added an optional `unity-dialog` agent skill and a separate install action in the Unity Dialog window. The skill resolves the executable without PATH.
- Bundled the Windows x64 `unity-dialog.exe` as a self-contained single file. Use **Window → Unity Pipeline Extension → Unity Dialog** to install or update it for the current user. Installation is optional and offline.
- Added integrity checks for the bundled executable and the installed copy. The standalone tool's `doctor` response now includes its version.

## [0.2.0] - 2026-12-18

### Changed

- **Package ID change.** Remove `com.local.unity-pipeline-extension` before installing `com.eriseven.unity-pipeline-extension`. Replace the old ID in any project `testables` list. Assembly names, command names and schema version 1 are unchanged.
- Publish the Editor extension separately from the optional Windows dialog utility.

### Added

- Importable Greeting Window sample, offline command reference, English and Chinese quick starts, and MIT license.

## [0.1.1] - 2026-12-18

- Support Unity 2022.3 with the Pipeline backport. Check the binding instance on older Editors and the data source on Unity 6 before writing to a control.

## [0.1.0] - 2026-12-17

- Introduced Editor window discovery, UI Toolkit queries and actions, and IMGUI frame validation for adapted windows.
