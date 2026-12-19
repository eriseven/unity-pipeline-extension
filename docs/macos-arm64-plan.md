# 阶段 D 开发计划 · macOS Apple Silicon

2026-12-19 · 起点为 `a1e7a4f` / UPM 0.3.0。先看[验证记录](validation.md)确定当前进度。目标身份、错误码、重试和 D01–D08 的定义沿用[设计文档第 4、5、7 节](unity-editor-automation-design.md)。本文规定本轮范围、执行顺序和完成条件。

## 本轮交付范围

在一台 Apple Silicon Mac 上，从 UPM 安装独立的 `unity-dialog`，按项目或 PID 找到被原生消息框阻塞的 Unity，检查并按明确授权应答一次，最后回到原工程核对结果。保留 Windows x64 功能及 JSON v1 兼容性。

| 纳入验收 | 本轮不做 |
|---|---|
| 原生 arm64 Editor 6000.6.9f1、Pipeline 1.1.0、Unity CLI 1.4.0、.NET SDK 10。本机 macOS 26.7.3，记录实测版本 | Intel Mac、Rosetta、Universal 构建、其他系统版本认证、额外显示器采购 |
| 标准消息框的独立窗口和 Sheet，默认英文测试标签。允许宿主补齐 Unity 未呈现的窗口形态 | 自动操作文件选择器、账号、系统授权窗口、自绘模态窗口。禁止用全局键鼠、截图猜测或抢焦点补救 |
| 现有三组 `upe.*` 业务命令、五个原生命令、按用户安装工具及可选技能、离线 UPM 和独立压缩包 | 新增命令组、通用 IMGUI 识别、常驻监听、升级开发工程或 Pipeline、自动发布 |

**执行顺序**　本轮范围为 M0 → M1 → M2 → M3 → M4，已全部通过，本机开发完成。[M5 Windows 回归与最终组合包验收](windows-release-acceptance.md) 已通过，0.4.0-preview.1 预览版已就绪。M6 为单独的兼容性工作。Intel Mac 不进入任务队列。

## M0　拆分构建和测试依赖

**起点**　Windows RW 已通过。现有 Mac 基线记录只用于回归比较。先核对 SDK、Unity 和打包工具。现有脚本使用 PowerShell 7，当前 Mac 未找到 `pwsh`。优先复用脚本，缺少运行环境时可用等价命令执行相同断言，记录实际命令和结果。无需为此重写整套脚本。

- 调整 `Tools/UnityDialog` 的 CLI、项目引用及测试入口。Mac 构建只引用 Core 和 Mac 后端，隔离 WindowsDesktop、WMI、WinForms 宿主、Windows 异常类型及线程设置。保留 Windows 原有入口。
- 复用 `IDialogProvider`、`Controller` 和受控子进程。分离平台诊断、进程定位和用户状态目录。后端未实现时返回 `UNSUPPORTED`，不得模拟查询成功。
- 让现有 `GuardTests` 直接引用 Core。保留 `contracts/v1` 的字段语义和退出码。扩展 `Test-UpeContracts.ps1`，让原有 7 个样例及新增的 Mac 查询成功、未授权错误两个样例都实际参与校验。

**通过条件**　在干净副本中运行下列目标命令，CLI 构建成功、原有 7 项测试全部通过，新增测试及契约样例全通过。不得临时改写项目文件。检查 Release 依赖中无 Windows 后端和测试宿主。以下命令是 M0 的验收目标，0.3.0 尚不支持。

```sh
dotnet build Tools/UnityDialog/src/Cli/Cli.csproj -c Release -r osx-arm64
dotnet test Tools/UnityDialog/tests/Tests.csproj -c Release
pwsh -NoProfile -File Tools/Test-UpeContracts.ps1
```

## M1　只读识别与权限诊断

**前置**　M0。新增 `src/MacOS` 和能自行超时退出的原生测试宿主。宿主仅允许 Debug 工具通过显式 PID 定位。Release 仅接受实际 Unity Editor。

1. 实现 `doctor`。报告 `macos`、`Arm64`、`macos-ax`、版本与实际工作进程的辅助功能权限。无权限时返回 `ACCESS_DENIED`、退出码 4 和系统设置指引，不弹出授权请求。用实际调用入口验证父子进程，记录授权对象。
2. 实现 `--project-path` 与 `--pid`。核对 Pipeline 描述文件、实际进程、用户会话、启动时间和项目路径。无描述文件时只接受可验证的启动参数。拒绝参数冲突、错误项目、PID 复用、Hub、Player 和导入进程。日志不得包含连接令牌。
3. 实现 `list / inspect / wait`。限制 AX 遍历深度和节点数，去重并区分独立窗口、Sheet、宿主和最上层目标。读取正文、按钮标签、启用状态及支持的动作。用 SafeHandle 管理自有引用。无权限、读取不完整和超时不能返回成功的空列表。

**通过条件**　先验证宿主自关闭，再分别验证未授权和已授权路径。两种窗口形态均能跨 CLI 调用复查，空闲返回空列表，等待超时返回 `WAIT_TIMEOUT`。同一进程连续查询 100 次，正常返回和可捕获异常清理后自有原生引用计数均归零。真实 Unity 至少核对一次项目和 PID 指向同一实例。全程零按钮调用。

## M2　应答一次与故障验证

**前置**　M1。只在可自动退出的宿主上验证写操作，再进入 M3。

- `answer` 在动作前重新枚举。核对进程启动标识、父窗口、弹窗身份、语义指纹、顶层状态和唯一可用按钮。AX 引用不跨进程保存。不能区分连续同内容弹窗时拒绝高风险操作。非普通按钮仍需要明确授权及 `--allow-data-loss`。
- 保留 30 秒令牌、进程间互斥、原子一次性登记。仅调用一次 AXPress。检查父进程总超时与 AX 消息时限，超时只结束本次工作进程。动作后每 250 ms 只读复查，最多 5 秒。
- 特别验证 `Controller.Answer` 的空数组分支。只有完成有效枚举并确认原弹窗消失才能返回 `DIALOG_CLOSED`。分发后权限丢失、读取失败或同一弹窗仍在且无法确认结果，返回 `UNKNOWN_OUTCOME`。新弹窗返回 `FOLLOWUP_DIALOG`，停止写入。

**通过条件**　宿主记录实际按钮调用次数。独立窗口及 Sheet 各成功操作一次。D05 双实例与替换、D06 连续弹窗、D07 权限不足、后台和故意超时均通过。重复令牌、并发请求合计最多分发一次，过期、禁用、歧义、缺失授权和不支持 AXPress 均零分发。宿主独立退出，无焦点抢占。

## M3　真实 Unity 交互验收

**前置**　M2。用 Release CLI，在带 `Library/UpeTestLab` 标记的全新隔离工程中运行。M3 可直接引用源码，M4 使用实际 tgz。复用 `New-UpeLab.ps1` 和 `Test-Upe*.ps1`，支持显式传入 Mac 工具路径。启动前检查授权、空闲状态、原场景及哈希、前台窗口、auto-tick 和控制台游标。先验证恢复流程。每个场景分支使用新夹具和唯一 runId。

按[维护指南](maintaining.md)准备交互式工程。在工程根目录设置 `dialog` 为 Release 工具绝对路径，先做只读检查，空闲且身份匹配后才运行测试。

```sh
unity status --project-path . --until-ready --timeout 60
unity --json command console status --project-path .
"$dialog" doctor --json
"$dialog" list --project-path . --json
```

确认工具访问正常后，用 `unity --json command test run --project-path . -- --mode editor --filter-type assembly --filter Upe.Tests` 运行测试。依次执行 Editor、Extended、Dialogs 和 Blocking 脚本，后两项传入 `-Exe`。触发场景前打开干净的 SampleScene。阻塞或返回结果未知时停止后续写入。

| 用例 | 必须观察到的结果 |
|---|---|
| 交互式 EditMode、设计第 7.1 节、扩展控件 | 现有 13 项及新增适用测试全通过。同名窗口目标提交一次、对照零次，隐藏、禁用、重名控件和错误 ID 均拒绝。覆盖选择、滚动、虚拟列表旧行、脱敏、焦点与关闭限制 |
| IMGUI | 同一显示环境下分别测试 GUI zoom 1 和 2，记录实际 pixelScale。每次只激活一次，旧帧、失焦、越界被拒绝。不将 GUI 缩放当作两种物理屏幕 |
| D03 → D01 → D02 | 按顺序跑 Question、Cancel、Save、Ignore、Reload 共 5 个独立分支。核对插件返回值、脏状态、内存和磁盘标记。至少一条记录贯穿字段写入、按钮提交、原生应答及场景回读 |
| D04、D08 | 在 6000.6 上验证托管模态有界返回、零误写和自动恢复。真实域重载前后核对代码加载计数，期间零应答。D05–D07 引用 M2 宿主证据 |

**通过条件**　上述各行全通过。控制台零错误，编译正常，原场景、文件哈希、未保存状态和 auto-tick 恢复，测试窗口及临时场景清理成功。批处理仅作补充，手动关闭弹窗仅算恢复。若真实 Unity 的某个必测分支无法识别，保留该分支的阻塞记录，宿主成功不能抵消。

## M4　安装、升级和本机候选包

**前置**　M3。可以在 M0 后独立准备安装器和打包测试，最终用真实工具验收。

- 扩展 `DialogInstaller`、`DialogSetupWindow` 和测试。仅在受支持架构提供可用安装操作。默认路径为 `~/Library/Application Support/UnityPipelineExtension/bin/unity-dialog`。使用用户目录解析路径，处理空格和单引号，检查执行权限。导入时不自动运行、不改 PATH。
- 工具和 `~/.agents/skills/unity-dialog/SKILL.md` 分别按需安装。复用 SHA-256 校验与确认替换，验证损坏拒绝、确认后本地变更保护、失败保留旧文件。更新 zsh 复制命令、技能查找、权限排查及卸载说明。
- 更新 `Update-UpeDialog.ps1`、`Publish-Upe.ps1`、`Test-UpePackage.ps1`、`package.json` 白名单及运行时许可收集。分别构建各平台文件，允许仅打包时复用已验证文件。保留 `Tools~/win-x64`，仅增加 `Tools~/osx-arm64`。生成自包含工具、独立压缩包、UPM tgz 和 `SHA256SUMS`。

**通过条件**　从本机候选 tgz 在新工程中安装，运行全部交互式测试，覆盖原 13 项和安装器 4 类行为。用两个内容不同的本地构建在隔离用户目录验证初装、替换、升级后权限诊断和卸载。独立包与 UPM 内工具哈希一致，安装后可直接执行 `doctor` 和授权后的 `list`，无需另装 .NET。技能可单独定位工具。验证归档清单、GUID、执行权限、两平台校验值及声明文件。候选构建只用于本地验证。

## 收尾与阻塞

- 每次从验证记录中首个未通过且前置已满足的任务开始。实现、验收、清理后追加一条记录。用例引用任务 ID，不复制历史结果充当新版本证据。
- 断言不符记 `FAIL`。缺少 AX 授权、实机或所选渠道的必要条件，结果未知或现场未恢复记 `BLOCKED`，写明影响步骤、已保留证据、解除条件和下一条检查命令。无权限时可先做拒绝路径和离线检查，不替用户授权。缺少 Windows 环境只阻塞受影响的发布回归。
- 同一失败最多进行两轮有新假设的修复复验，仍失败则保留最小复现。没有新证据时停止重试。写入结果未知时只读核查，禁止重放。独立工作可继续，依赖该结果的验收不得跳过。
- 必测项全部通过且现场恢复才记 `PASS`。同一产物和环境可引用已有证据。变更后重验受影响项及下游依赖，最终产物变化须重新核对签名、校验值与安装。新需求另列，不扩大当前完成条件。

**M6 暂缓**　Mac 上 Unity 2022.3 移植版和其他 Unity 版本的兼容验证另行安排。未实测前仅列明本轮通过的环境。
