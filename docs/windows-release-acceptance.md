# M5　Windows x64 回归与最终组合包验收

**2026-12-19 · 双平台 M5 通过，Windows x64 与 Apple Silicon 的开源预览候选已就绪。** 本轮使用 `dist/windows-m5` 下的原始组合包。[GitHub 预览版](https://github.com/eriseven/unity-pipeline-extension/releases/tag/v0.4.0-preview.1) 随附两端独立工具和三份归档的统一校验清单。完整命令、哈希和限制见[验证记录](validation.md)。两端结论仅适用于已验证的候选文件。

| 文件 | SHA-256 |
|---|---|
| `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | `F4F05A66BA9AA7D4C2ACCEA485BFD375817DB0FEEE4DEB6D904A2B178118B7A8` |
| `unity-dialog-win-x64.zip` | `E17AAFEEA6BEFF9F254779D37953B476722234B2E9B13C66937AAA999F43DA8A` |
| `unity-dialog-osx-arm64.tar.gz` | `C9529A387C8732DC9C61514BDDA38AE6AE72C3A7B44A6B2079013626A5BF73BE` |
| GitHub `SHA256SUMS`（三份归档，保留 Windows 交接清单原件） | `74B10CEC3FBA6E8F11414DAF3FA02015C4149C6EC5C4CCC221B5B8F2228E2524` |

Windows 上的 Unity 2022.3.62f3 和 6000.6.9f1 各通过 18 项交互式 EditMode、Editor、Extended、安装器、Greeting 示例和 Windows Player 构建。ZIP 解压版和安装版各在两台编辑器实例中通过 5 个真实应答分支与 D04、D08。Agent 自动选择技能未验证。基线 `2bfc675` 的旧 Windows 0.3.0 已替换，Mac 可执行文件与 r4 哈希相同。

## Apple Silicon 复验与结论

按[交接任务书](macos-m5-handoff.md)在提交 `6d407625b49bb3bb57c9cc227e275e77a9c06ca9` 的独立工作树执行。Windows 交接 ZIP 的 SHA-256 为 `494DEE6AD2F49BC7B618ABB8AEBAE83FEAD180B0AE2CF90CE4B0CBE4452FF022`。`Tools/Test-UpeM5Handoff.ps1 -MacArchive` 通过，工程内 tgz 与上表原始文件逐字节相同。Mac 独立归档只用于比对。命令、完整哈希、故障注入和恢复证据见[验证记录](validation.md)。

| Apple Silicon 实机项目 | 结果 |
|---|---|
| macOS 26.7.3，Unity 6000.6.9f1 arm64，官方 Pipeline 1.1.0 | local-tarball，EditMode 20/20，Editor、Extended 通过，Greeting 标签回读 `Hello, Ada!` |
| 构建、契约与宿主 | Release 构建零警告和错误，.NET 22/22、契约 9/9、doctor 100/100，辅助功能已授权。真实 Release 拒绝宿主，同源 Debug 只读及 D05–D07 通过 |
| 菜单与安装器 | 中英文提示通过。临时用户目录内 0.3.0 初装、升级至 0.4.0-preview.1、签名、权限、技能定位和卸载通过 |
| 真实 Unity 弹窗 | 包内工具与升级安装版各 5/5，每次目标 1、对照 0。两轮 D04 自恢复、D08 未分发，同一会话恢复 |
| 现场恢复 | 场景、哈希、auto-tick 已恢复，控制台零错误、零警告，无遗留测试窗口、弹窗或进程。真实用户工具和技能未变 |

**渠道限制。** Mac 工具为 arm64，归档内 0755，安装后 0700，Ad Hoc 严格验签通过，未经 Apple 公证。Gatekeeper 开启，spctl 评估为 rejected。本次文件没有下载隔离属性，实际可执行，未覆盖带隔离属性的首次启动。未更改系统安全设置。两端均使用显式技能，未验证 Agent 自动选择。

**复验范围。** 本轮只更新两份验收文档，无需返回 Windows 重测。若更改 CLI、Core、Editor、安装器、打包方式或发布文件，按下方清单生成新候选，回归受影响的 Windows 路径，并用同一新 tgz 复核两端。正式版须同步修改 UPM 与 CLI 版本、文档和变更记录，在各自平台重建工具和独立包，生成最终 tgz 与校验值，再对正式产物重新验收。提交、打标签和发布均需另行授权。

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
