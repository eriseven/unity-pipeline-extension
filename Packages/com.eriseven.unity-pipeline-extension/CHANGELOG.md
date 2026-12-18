# Changelog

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
