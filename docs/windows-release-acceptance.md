# M5　Windows x64 回归与最终组合包验收

**状态**　待 Windows x64 交互式环境。此任务独立于已完成的 [macOS 本机开发](macos-arm64-plan.md)，仍是正式发布的前置条件。

**交接基线**　[验证记录](validation.md) 中的 r4 为 0.4.0-preview.1 候选。包内 Windows 工具仍是 0.3.0，须从当前源码原生重建。Mac 上的交叉编译仅证明能构建。

## Windows 起步

在 Windows x64 交互式桌面使用 PowerShell 7 和 .NET 10 SDK。从仓库根目录依次执行，失败时先保留现场并停止后续步骤。打包前核对版本与渠道，选择未使用的构建目录名。

```powershell
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName windows-m5
```

按[维护指南](maintaining.md#optional-windows-utility)解压独立 ZIP 并检查 doctor。用新 tgz 创建带测试标记的隔离工程，运行交互式 EditMode、Editor、Extended、Dialogs 和 Blocking 验收，验证安装、替换与卸载。只对本轮临时场景执行保存和重载。恢复原场景及 auto-tick，并核对控制台。

## 验收清单

**前置**　M0–M4 已通过。Windows 工具更新后，使用同一份最终 tgz 在 Windows 和 Apple Silicon 两端复核，核对各自独立工具与包内工具一致。

1. 确定候选版本，更新包与工具版本、变更记录、双语 README、离线手册、维护说明及支持矩阵。开源分发默认使用 Ad Hoc 临时签名，必须保留签名完整性检查、SHA-256、源码和本地构建脚本。安装窗口和文档说明首次启动警告与辅助功能权限。明确标注未经 Apple 公证，记录分发渠道与签名类型。
2. 在干净环境复核最终独立包与 tgz 的清单、哈希、签名、执行权限、安装、升级与授权。用最终安装文件通过 M3 和 M4 的适用用例。Release 必须拒绝测试宿主。M2 故障测试保留同源 Debug 宿主证据。
3. 对受影响的 Windows 路径回归。改 CLI 或 Core 时跑 Windows 构建、通用测试、宿主及受影响的原生用例。改 Editor 或安装器时跑 Windows 交互式测试和安装替换。改打包时核对 Windows 文件、哈希及独立启动。逐项记录通过或基于差异说明未受影响的理由。
4. 在[验证记录](validation.md)写明源码版本、最终文件名、SHA-256、环境、实际命令、断言结果与清理状态。确认 M5 所有必做项通过且现场恢复后，记录为发布就绪。本计划不包含上传、推送标签或对外发布。

**可选的分发优化**　Developer ID Application 签名与 Apple 公证不作为默认开源版的 M5 门槛。若选择要求 Developer ID 的渠道，须完成其签名、公证和验证流程，更新安装界面与文档的签名说明，再生成归档、校验值并复验。仅对验证通过的产物声明已公证。
