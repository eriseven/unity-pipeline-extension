# Windows unity-dialog Native AOT 开发任务书

本文件可直接作为新会话的 `/goal` 目标。请实际实现、编译、运行、修复、打包并记录证据。通过一个阶段后自动进入下一个阶段，不在原型、方案或单元测试通过时提前结束。按下文的验收条件和停止条件收尾。

## 1. 目标与范围

在 Windows x64 上交付一个可重复构建、可选择启用的 **.NET 10 Native AOT + 原生 COM UI Automation** 后端。保留 C# CLI、工作进程监督、授权与结果验证。用 Windows SDK 和 MSVC 构建小型 C++ 静态库，经 C ABI 静态链接 UIA 与本地 WMI 访问逻辑。实现完整的 doctor、list、inspect、wait、answer。保留原发布路径供回归与回退。

| 验收项 | 本轮完成条件 |
|---|---|
| 大小 | 完整 Release win-x64 EXE ≤ 10,485,760 字节。按未压缩 EXE 计算。6 MiB 仅作观察，达到 10 MiB 后停止以减小体积为目的的优化 |
| 交付 | 运行只需单个 EXE 和 Windows 系统组件。无私有运行时目录、自制 DLL、外部 .NET 或需另装的 VC 运行库。归档保留许可、声明、校验文件，调试符号单独留档 |
| 兼容 | 现有 CLI 参数、JSON v1、退出码、权限、风险分类、令牌和防重复执行机制兼容。新旧工具可交叉使用。默认 Windows 构建和现有 Mac 构建入口仍可用 |
| 交付物 | 源码、构建和验证脚本、自动化测试、复现说明、实测报告、独立 Windows ZIP、含原 Mac 工具的本地候选 tgz、SHA256SUMS、后续复验清单 |

本轮到 **Windows 候选验收与交接** 为止。候选保持当前版本号，仅用独立目录、构建标识和哈希区分，禁止作为同版本更新对外分发。正式切换默认后端、升级包版本、Mac 实机复验及公开发布留待后续决定。当前用户项目和已安装工具保持原样。

## 2. 启动与续跑

- 工作目录 `E:\source\unity-pipeline-extension`，PowerShell 7。先读取[技术设计](windows-native-aot-design.md)、[Windows 验收](windows-release-acceptance.md)、[维护说明](maintaining.md)、[验证记录](validation.md)中的 M5 Windows 部分，以及本地适用的 AGENTS.md。通读 `Tools/UnityDialog` 的源代码、脚本和 `contracts/v1`。技术细节以实测及现有契约为准，本任务书规定本轮范围。
- 参考基线 `32eb77d` / `0.4.0-preview.1`。先记录 `git status --short --branch`、实际 HEAD、相关未提交改动和工具链版本。保留已有工作及未跟踪文档，不要求重置或清空工作树。若基线不同，先确认差异并记录实际基线。
- 参考文件 `Packages/com.eriseven.unity-pipeline-extension/Tools~/win-x64/unity-dialog.exe` 为 65,211,690 字节，SHA-256 为 `21FD6F1C94E5962336A1ECE76BA92180B97302F36176F2E58C2AAD4ACED0863A`。验证来源后复制到本轮基线目录，用作 A/B 和升级夹具。记录 Mac 工具、原包内文件的初始哈希。哈希不符时查明原因，不运行来源不明的文件。
- 在 `artifacts/windows-aot/<run-id>/` 保存基线、独立构建、日志和报告。每轮用唯一目录，禁止复用失败的输出。维护 `artifacts/windows-aot/current.md`，记录活动目录、输入版本、阶段表、关键命令、证据路径、失败原因、已尝试修复、下一步和待恢复现场。每阶段结束、长测试启动前和中断前更新。不要写入凭据、完整进程命令行或有效令牌。
- 恢复时先查记录、工作树、进程和文件哈希。仅重跑受变化影响的检查。未知结果的应答不得续发，使用新的隔离夹具。切换机器时单独带上未提交源码及文档，不能假定 Git 已包含它们。

## 3. 执行顺序

### A0　基线、构建与大小验证

先在仓库根目录执行下列基线检查，记录既有失败，区分环境问题和新增回归。

```powershell
dotnet --info
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpePackage.ps1
```

1. 核对 VS C++、Windows SDK、匹配的 ILCompiler 和还原源。增加一个明确的 Windows AOT 构建入口，支持 Debug、Release 和指定全新输出目录。隔离 obj、bin、发布目录与默认构建，构建脚本应能从干净工作目录运行。
2. 依次测最小 AOT、带真实 CLI / JSON / 父子进程的 AOT、再加入原生 UIA / WMI 查询的只读版本。比较默认和 Size 配置。记录字节、依赖、编译警告和映射。检查实际 PE 导入表、版本资源和 doctor。禁止全局压制 AOT 或裁剪警告。
3. AOT 依赖图排除 WPF、托管 UIA 和 System.Management，保留现有 System.CommandLine，除非实测证明必须调整。改用显式 DTO 和 JSON 源生成。先加旧版固定时钟样本，分别锁定 Web 响应和内部 Claims / Fingerprint 的字段顺序、大小写、转义及字节。
4. 在隔离夹具运行真实的 doctor、list、inspect、wait。只读构建中禁用动作入口。核实静态库已被真实调用且无需外置 DLL。只读版本超限按第 4 节处理。达标后直接进入 A1。

### A1　只读后端

- 按设计第 3 节完成原生边界、MTA 初始化、资源释放、WMI 进程查询和 UIA 控件枚举。保持项目路径、进程启动时间、同用户、会话、映像、Editor 标记及导入进程排除等复核。权限不足、读取不完整、窗口消失与无弹窗要能区分。
- 新旧工具读取同一未关闭弹窗。逐项核对窗口身份、正文、按钮 ID 和顺序、风险、可用性、遮挡、指纹及退出码。允许时间戳差异，不能通过忽略整个 token 来跳过兼容性验证。
- 覆盖双进程同名框、无描述文件、空闲等待、遮挡、权限不足、中文及含空格和单引号路径、密码和复杂控件。单 worker 内循环至少 100 次，记录原生引用及句柄归还、内存趋势。不得读取或输出密码，不得触发按钮。通过后再启用写入。

### A2　一次性应答与故障测试

- 保留 TTL 30 秒、PID 和启动时间、同名互斥锁、CreateNew 登记、显式风险授权和最终重新枚举。只操作唯一、顶层、启用且身份匹配的按钮。Invoke 已经进入、超时或结果不明后，禁止 BM_CLICK、切换后端或重发。只有明确缺少 Invoke 且从未分发时可走已校验的标准 Win32 Button。失败或不完整的枚举不能证明弹窗已关闭。
- 扩展 `Tools/Test-UpeHost.ps1`，允许显式传入同源 Debug AOT 和 Release AOT，同时保留历史默认行为。Debug 仅通过明确 PID 接受限时宿主，Release 必须实际拒绝。跑 D05–D07 和新增覆盖，包含并发、重放、跨版本双向令牌、调用前失败后手动关窗、调用后超时、后续框和工作进程丢失。用宿主日志或调用计数证明拒绝零次、授权最多一次。
- 在限定生命周期内核对 WAIT_TIMEOUT、PRECHECK_FAILED、UNKNOWN_OUTCOME、FOLLOWUP_DIALOG 及 dispatched / verified。验证父进程只结束自己启动的工作进程。保留并重跑原有 Core 11 项、契约 9 个样例及新增测试。任何错点、重放、权限绕过或错误成功均阻断实机应答。

### A3　完整 Release、性能与双版本 Unity

1. 从新输出目录重建完整 Release。记录 EXE 字节、相对降幅、SHA-256、依赖、许可、PE 产品版本、doctor 版本和架构。对照旧 EXE 在同一台机器同一空闲环境交替采样，每版 doctor 100 次、空闲 list 至少 30 次，另记首次启动、热态 p50/p95 和峰值工作集。任一热态 p95 回退超过 10% 时复测并按第 4 节处理。
2. 使用 `Tools/New-UpeLab.ps1` 建立两个独立且带 `Library/UpeTestLab` 标记的工程。Unity 2022.3.62f3 使用 `-BackportProject E:\source\unity-cli-test`，Unity 6000.6.9f1 使用官方 Pipeline 1.1.0。移植版目录仅作依赖来源。先核对工程路径、Editor PID、控制台和当前场景。只对本轮可丢弃场景运行保存、忽略、重载和阻塞测试。
3. 用 `Test-UpeDialogs.ps1 -Project $lab -Exe $exe` 跑 Question、Cancel、Save、Ignore、Reload，用 `Test-UpeBlocking.ps1` 跑 D04、D08。两版均须通过。记录原始 auto-tick 和场景，在 finally 恢复并核对控制台。只关闭本轮创建且身份已核实的宿主和测试工程。

### A4　候选打包与交接

1. 为 `Tools/Update-UpeDialog.ps1`、`Publish-Upe.ps1`、`Test-UpePackage.ps1` 增加明确选择的 AOT 路径。沿用现有入口默认行为。现有完整发布会写包内文件，必须在**隔离的源码副本或独立工作树**运行，纳入本轮未提交改动，禁止直接对主工作区运行覆盖式发布。优先复用 A3 已测 EXE。若重建导致哈希改变，重新验证最终字节对应的检查。
2. 从真实构建输入收集许可，校验普通和 AOT 两类声明。保留 PE 版本、归档白名单、哈希及 Mac 工具 0755 权限。故意提供错误版本、缺失声明或损坏校验文件的隔离副本，确认检查会失败。验证原默认包仍通过。生成并检查 ZIP、tgz、SHA256SUMS，证明 ZIP、tgz 和实测 Windows EXE 一致，包内 Mac 工具哈希与基线一致。
3. 使用**同一份最终 tgz** 新建两版实验工程。按维护指南执行 EditMode、Editor、Extended、安装、升级、Skill、卸载、Player 隔离和现场恢复。用 ZIP 解压版及隔离安装版分别复测五个应答分支、D04 和 D08。优先复用 `Test-UpeWindowsInstall.ps1 -Project $lab -PreviousTool $old -Exe $exe -TestInteraction`。不得替换用户已安装的工具、技能或全局 PATH。
4. 有干净 Windows x64 环境时验证没有额外运行时的启动及查询。开发机上的导入表和隐藏 DOTNET_ROOT 测试只作补充。无此环境时列明待验条件。准备 Mac 交接清单，写明同一 tgz、源码差异、校验值、目标路径和应重跑的 Mac 项目。若共用 CLI / Core 已变更，区分旧 Mac 二进制复验与新源码构建验证。不得拿旧 M5 结论替代新候选。

## 4. 收敛与停止条件

| 情况 | 处理 |
|---|---|
| 体积超过 10 MiB | 每个超限阶段最多做两轮有数据依据的优化。先按映射定位，再调整主要依赖或编译配置。仍超限则记录最小可用版本和差额，停止依赖该条件的后续工作。禁止删安全功能、外置依赖、使用加壳或换统计口径 |
| 时延超限 | 同环境再测一组，保留原始样本。确认回退后最多两轮针对性修复和复测。持续超限标为性能未通过，不宣布候选通过 |
| 安全或功能回归 | 先写失败复现，再修复并重跑受影响的检查。同一根因两轮不同修复仍无进展时记录最小复现与阻塞点。停止受影响的交互或发布步骤，继续独立可验证的工作 |
| 缺少权限、Unity 版本、交互桌面或工具链 | 检查本机替代入口并走正常授权流程。没有新信息时不重复同一命令，不降低校验标准。记录确切缺项、已完成部分和最短恢复命令 |
| 达到验收条件 | 冻结候选哈希，完成文档和清理后结束。不要为追求 6 MiB、重写 CLI、支持 ARM64 或尝试另一套 COM 方案继续扩展任务 |

所有长命令设合理超时，检查实际退出码和输出。不得自动重试可能已经生效的动作。未经另行授权不提交、推送、打标签、上传或公开发布，不清理用户改动及既有构建目录。

## 5. 最终交付

在 `docs/windows-native-aot-results.md` 写入可审阅的实测报告，保留旧 M5 记录。同步更新必要的构建文档。报告列出实际源码基线及变更、复现命令、逐阶段 PASS / FAIL / BLOCKED / 未执行与证据路径、基线和候选的大小及时延、产物绝对路径和完整哈希、现场恢复情况、剩余风险及回退办法。仅记录真实执行结果。

最终用中文分别回答 **Windows 开发与双版本候选验收是否通过**、**干净 Windows 是否验证**、**Mac 是否复验**、**是否可发布**。A0–A4 的 Windows 本机必测项全通过才可标记 Windows 候选通过。干净环境或 Mac 尚未验证时明确标为待验，不等待另一台机器、不宣称发布就绪。若阻塞，给出精确断点、可直接执行的恢复命令及下一步所需条件。
