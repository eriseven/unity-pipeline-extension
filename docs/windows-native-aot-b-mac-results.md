# unity-dialog Windows Native AOT B 批次 2 · Apple Silicon 实机验收

**M1 原包和 M2 独立构建均完成功能验收。正式发布仍阻塞。** 本轮沿用 [Windows 第 2 批冻结候选](windows-native-aot-stabilization-results.md)，按 [Mac 交接单](windows-native-aot-b-mac.md)执行。M1 和 M2 是同一台 Apple Silicon 设备上的两轮测试。两轮工具版本均为 `0.4.0-preview.1`，结论分别对应下表的二进制。

2026-12-20，Asia/Shanghai。Apple M5 Pro，macOS 26.7.3 (25G342)，arm64，Unity 6000.6.9f1，官方 registry Pipeline 1.1.0，Test Framework 1.8.0，Unity CLI 1.4.0，PowerShell 7.6.11，.NET SDK 10.0.107。

## 输入与构建

| 对象 | 实测 SHA-256 |
|---|---|
| 交接 ZIP | `2F9C6849507BCC0A5145E8CE264DB08E010A384E1DC1D99CD6B76A768C27CB9E` |
| INPUTS.sha256 | `F01EA4566C1E3D457DBB805EDD6315D30749948069A3FF60A359712F685C61A8` |
| Windows 冻结 tgz | `91B043818D77F96090B57A90B8A48865174A2C3CBE4A4F3A6B11631E4D343EDC` |
| Windows 独立 ZIP | `21F470383DCD9F271A83ED81BF0D37D4266BD903A8570E08D14C545FDDF63EAA` |
| Windows Native AOT Full Release EXE | `8DD0CBE1B010F421CB436BC22228EC99FC35FA7FA43DBE701D9C193EF8DF2BCD` |
| Mac 0.3.0 升级夹具 | `94FDEF696BBEA4556AA7EE28522284616994A12E6DBE085FE12CBE59CCCB0291` |
| M1 原包工具及升级安装版 | `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770` |
| M2 本机 Release 及升级安装版 | `F097A4C1A3821AC1DBC9A9339C47E8EB378026F43E2BA3C2FB748D9B4A3A7ADD` |

交接 ZIP 与清单两项独立校验值匹配。清单覆盖的 11 项文件及双归档校验通过。两次分别在空目录还原 `67f4337353a2ce23f65e4187ae875c4f4b329cb4` 的基线和 10 项变更，各通过 `SOURCE.sha256` 的 235/235 项检查。未重复应用 `source.diff`。

- **M1** 用 `Test-UpePackage.ps1 -WindowsAot` 验证 76 个包文件、36 个 GUID 和 ZIP 内 4 项文件。独立 EXE、ZIP 和 tgz 中的 EXE 字节一致。PE 为 x64 Full Release，3,832,832 字节，无托管元数据，仅系统导入。用 `New-UpeLab.ps1 -Archive` 创建工程，确认工程内 tgz 与冻结输入一致，PackageCache 中的 Mac 工具与解压版一致。
- **M2** 在独立源码树对 `UnityDialog.MacOS.slnx` 运行 Release 构建、单元测试，再运行契约检查和 `Update-UpeDialog.ps1`。构建后对照原清单，仅 Mac 可执行文件和对应 `.sha256` 变化。用不带 `-Archive` 的 `New-UpeLab.ps1` 创建第二个工程，核对运行时包路径及 Arm64 架构。未重新打包或替换 M1 输入。

## 验收矩阵

| 项目 | M1 原包 | M2 本机重建 |
|---|---|---|
| 工程及来源 | UpeLabMacB1，local-tarball | UpeLabMacB2，local |
| Editor PID、启动时间 | 43464，00:42:16 | 45403，00:48:02 |
| 编译、单元及契约 | 原包直接运行，Debug 宿主构建通过 | Release 零警告、零错误，Core 14/14、Mac 11/11、契约 9/9 |
| doctor、AX 枚举、CF 引用清理 | 各 100/100，AX 已授权 | 各 100/100，AX 已授权 |
| PID 与工程冲突 | 退出 3，STALE_TARGET，零分发 | 同左 |
| Release 拒绝宿主、窗口及 Sheet 只读 | PASS | PASS |
| MacProbe 跨进程登记、监督 | PASS，1 MiB 响应、9.03 秒超时 | PASS，1 MiB 响应、9.02 秒超时 |
| D05–D07 | 按计划在 M2 执行 | PASS，跨 PID、失效令牌、后续框、后台响应、慢宿主恢复 |
| Unity EditMode | 首轮 20/21，聚焦后 21/21 | 首轮 21/21 |
| Editor、Extended、双语菜单、Greeting | PASS，回读 `Hello, Ada!` | PASS，回读 `Hello, Ada!` |
| 安装、升级、技能定位、验签、命令转义、卸载 | 功能通过，升级后 0700，观察器缺口见下 | PASS，初装及升级后均为 0700 |
| 五个原生分支，直用 / 安装版 | 5/5、5/5 | 5/5、5/5 |
| D04 直用 / 安装版，毫秒 | 478 / 505 | 473 / 396 |
| D08 两轮代码加载计数 | 3 → 4 → 5 | 3 → 4 → 5 |

20 个不同的 runId 均验证目标执行 1 次、对照执行 0 次。Question 返回 false。Cancel 保留脏场景和磁盘原值。Save 写入内存值并清除脏标记。Ignore 保留内存修改和外部磁盘值。Reload 加载外部值。四次 D04 均退出 5 / UNSUPPORTED，模态自行关闭。四次 D08 均退出 6 / WAIT_TIMEOUT，零分发，同一进程与会话恢复。D07 故意制造的慢响应返回 UNKNOWN_OUTCOME，宿主仅记录一次 cancel，随后 resumed，未重放。

两轮都从已验签的本地 0.3.0 夹具升级，使用含空格和单引号的临时用户目录。技能在隔离 HOME 和系统 PATH 下定位成功。两套包的 `DialogInstaller.cs` 字节一致。M2 实际编译的 `Upe.Core.dll` 中，`ReplaceVerified` 先核对目标再执行一次 `File.Replace`，不含 Windows 重试循环。观察到一次 inode 变化，未做系统调用追踪。两轮均通过确认后改写保护测试。

## 异常与恢复

- M1 首次启动的 Editor 在就绪后退出，原因未确认。核实无进程或锁持有者、场景哈希未变且尚未交互后，改用 `open --wait`。首次 EditMode 的 `AdaptedWindowCanBeFocusedAndClosed` 失败时 Editor 未激活、焦点为空。聚焦实验 SceneView 后整组通过。M2 先核实焦点再运行。
- M1 菜单尺寸探针使用已弃用 API 导致编译失败，改读标题后完成检查。安装观察器因缺少 Python `os.listxattr` 退出 1。原 PowerShell 脚本继续执行至卸载成功，另行核实升级版权限、签名、哈希及目录无残留。未捕获子进程退出码及旧版初装权限，未重发操作。M2 改用系统 `xattr` 并捕获完整退出码。
- M2 恢复默认场景后，连续两次只读 `list` 返回 UNSUPPORTED，均未分发。首次观察器因缺少 dialogs 字段报错，第二次直接调用退出 5。随后独立 AX 枚举只看到一个标准非模态窗口、无 Sheet。同一 PID 和会话连续两次恢复空列表。瞬态拒绝原因尚未确认。
- 两个工程均恢复初始未命名场景、两个根对象、无脏数据、停止播放、auto-tick 关闭、自动刷新开启。SampleScene 哈希未变，控制台零警告、零错误。移除示例、临时安装和测试窗口，正常退出后复查 PID、锁和实验标记，清理两个临时工程。未修改实际安装、全局 PATH 或系统安全设置。

## 后续工作

1. 按 [Windows 实测报告](windows-native-aot-stabilization-results.md) 的 B4 分别补齐干净 Windows x64 启动和交互式 Editor 只读验证。独立 Agent 自动选择技能仍未验证。
2. 两版 Mac 工具均为 arm64、0755、Ad Hoc 严格验签通过。Gatekeeper 已启用，`spctl` 均退出 3 / rejected。文件无下载隔离属性，实机可运行。带隔离属性的首次启动待测。建议在场景切换后记录 AX 窗口类型和时间，定位只读拒绝。
3. 保持默认托管后端和已发布预览包。若采纳新构建，另定版本并重新冻结、回归双端产物。本轮未变更版本或发布候选。
