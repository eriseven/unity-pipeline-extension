# M5　Windows x64 回归与最终组合包验收

**2026-12-19 · Windows x64 通过，双平台 M5 待 Apple Silicon 复验。** 本轮候选为 `dist/windows-m5` 下的 `0.4.0-preview.1`，未发布。完整命令、哈希和限制见[验证记录](validation.md)。当前 Windows 结论只对应下列文件。

| 文件 | SHA-256 |
|---|---|
| `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | `F4F05A66BA9AA7D4C2ACCEA485BFD375817DB0FEEE4DEB6D904A2B178118B7A8` |
| `unity-dialog-win-x64.zip` | `E17AAFEEA6BEFF9F254779D37953B476722234B2E9B13C66937AAA999F43DA8A` |

两个版本各通过 18 项交互式 EditMode、Editor、Extended、安装器、Greeting 示例和 Windows Player 构建。ZIP 解压版和安装版各在两台编辑器实例中通过 5 个真实应答分支与 D04、D08。Agent 自动选择技能未验证。基线 `2bfc675` 的旧 Windows 0.3.0 已替换，Mac 可执行文件与 r4 哈希相同。

## 下一步在 Apple Silicon 上复验

使用 [Mac 交接任务书](macos-m5-handoff.md)。将 Windows 的 `dist/upe-m5-f4f05a66.zip` 原样复制到 Mac 的 `~/Downloads/`。在干净工作树运行 `Tools/Test-UpeM5Handoff.ps1`，验证后使用其中的原始 tgz。

1. 将上表原始 tgz 和校验值带到原生 arm64 环境。先核对整包，避免用重新打包的文件替代。核对独立 Mac 归档和包内工具的字节、声明文件、`0755`、`codesign --verify --strict` 和 Ad Hoc 身份。开源渠道未公证，记录实际下载隔离、Gatekeeper 和辅助功能状态。
2. 用该 tgz 创建新工程，在 6000.6.9f1、Pipeline 1.1.0 上跑全部 EditMode、Editor、Extended、Greeting 和 M4 隔离安装、升级、权限诊断、技能、卸载。用安装文件完成 M3 五个分支、D04、D08 和清理。复核 Release 拒绝宿主与 M2 证据。参见[维护指南](maintaining.md#apple-silicon-preview)。
3. 记录结果后再判定组合包。正式版须同步修改 UPM 与 CLI 版本、文档及变更记录，在各自平台重建两端工具和独立包，生成最终 tgz 与校验值，并对实际正式产物重新验收。提交、打标签和发布均需另行授权。

## Windows 起步

在 Windows x64 交互式桌面使用 PowerShell 7.3+ 和 .NET 10 SDK。先保留可信的前版 Windows EXE 供升级测试。从仓库根目录依次执行，失败时保留现场并停止依赖该步骤的操作。打包前核对版本与渠道，选择未使用的构建目录名。

```powershell
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName windows-m5-next
$archive = (Get-Item ./dist/windows-m5-next/*.tgz).FullName
./Tools/Test-UpePackage.ps1 -Archive $archive -WindowsZip ./dist/windows-m5-next/unity-dialog-win-x64.zip
```

按[维护指南](maintaining.md#optional-windows-utility)解压独立 ZIP 并检查 doctor。用新 tgz 创建带测试标记的隔离工程，运行交互式 EditMode、Editor、Extended、Dialogs 和 Blocking 验收，验证安装、替换与卸载。只对本轮临时场景执行保存和重载。恢复原场景及 auto-tick，并核对控制台。

## 验收清单

**前置**　M0–M4 已通过。Windows 工具更新后，使用同一份最终 tgz 在 Windows 和 Apple Silicon 两端复核，核对各自独立工具与包内工具一致。

1. 确定候选版本，更新包与工具版本、变更记录、双语 README、离线手册、维护说明及支持矩阵。开源分发默认使用 Ad Hoc 临时签名，必须保留签名完整性检查、SHA-256、源码和本地构建脚本。安装窗口和文档说明首次启动警告与辅助功能权限。明确标注未经 Apple 公证，记录分发渠道与签名类型。
2. 在干净环境复核最终独立包与 tgz 的清单、哈希、签名、执行权限、安装、升级与授权。用最终安装文件通过 M3 和 M4 的适用用例。Release 必须拒绝测试宿主。M2 故障测试保留同源 Debug 宿主证据。
3. 对受影响的 Windows 路径回归。改 CLI 或 Core 时跑 Windows 构建、通用测试、宿主及受影响的原生用例。改 Editor 或安装器时跑 Windows 交互式测试和安装替换。改打包时核对 Windows 文件、哈希及独立启动。逐项记录通过或基于差异说明未受影响的理由。
4. 在[验证记录](validation.md)写明源码版本、最终文件名、SHA-256、环境、实际命令、断言结果与清理状态。确认 M5 所有必做项通过且现场恢复后，记录为发布就绪。本计划不包含上传、推送标签或对外发布。

**可选的分发优化**　Developer ID Application 签名与 Apple 公证不作为默认开源版的 M5 门槛。若选择要求 Developer ID 的渠道，须完成其签名、公证和验证流程，更新安装界面与文档的签名说明，再生成归档、校验值并复验。仅对验证通过的产物声明已公证。
