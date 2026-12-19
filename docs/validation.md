# UPE 开发验证记录

## 阶段 D · macOS arm64

按[开发计划](macos-arm64-plan.md)执行。M0–M4 已通过，Apple Silicon 本机开发完成。当前候选为 `dist/mac-preview-r4`。默认开源渠道采用 Ad Hoc 临时签名，未经 Apple 公证。[M5 Windows 实机回归与最终组合包验收](windows-release-acceptance.md) 已单独跟踪，尚未通过。M6 和 Intel Mac 均不计入本表。

| 任务 | 状态 | 需要留存的证据 |
|---|---|---|
| M0 构建与测试拆分 | PASS | 干净副本构建成功，Core 11/11、Mac 模拟 11/11、契约 9/9 |
| M1 AX 只读 | PASS | 授权及拒绝路径、两种窗口、空闲及超时、100 次 AX 枚举、Unity 项目和 PID 核验 |
| M2 AX 应答 | PASS | D05–D07，独立宿主与 Sheet、后台应答、故意超时、互斥及防重放 |
| M3 Unity 联调 | PASS | r4 交互式 19/19、两组 Editor CLI，r3 同一原生工具已通过真实 Question、Cancel、Save、Ignore、Reload、托管模态自恢复、真实域重载 |
| M4 安装与候选包 | PASS | r4 安装界面双语说明、隔离目录升级、技能定位、安装后查询及卸载通过。原生工具与 r3 一致 |

### 2026-12-19 · 0.4.0-preview.1 开源候选 r4

工作区基于 `a1e7a4f`，环境同 r3。按调整后的 M5 计划，Developer ID 与公证为可选优化。保留签名完整性检查、归档 SHA-256、源码与构建脚本。不得将默认构建标为已公证。未对外发布。

| 文件 | SHA-256 |
|---|---|
| `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | `4640F47AA04C046FAB8CD05782839A382DA8FBF29E4E61883320CB6F39514B26` |
| `unity-dialog-osx-arm64.tar.gz` | `C9529A387C8732DC9C61514BDDA38AE6AE72C3A7B44A6B2079013626A5BF73BE` |
| `Tools~/osx-arm64/unity-dialog` | `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770` |

- `Tools/Publish-Upe.ps1 -BuildName mac-preview-r4` 默认构建，76 个文件、36 个 GUID，两平台工具校验通过。`codesign` 报告 arm64、adhoc，严格校验通过。归档通过 `shasum -a 256 -c SHA256SUMS`。原生工具与 r3 逐字节一致，本次沿用其 D01–D08 证据。对相同工具的 `spctl --assess --type execute` 评估结果为 rejected。没有模拟下载隔离属性、操作系统安全例外或修改用户授权。
- `Tools/New-UpeLab.ps1 -Name UpeLabMac6 -Archive <r4.tgz>` 后，在真实 Unity 中通过菜单打开 Unity Dialog。实测 520 × 500 和 760 × 780，两种尺寸下均能切换中英文，提示和两组操作按钮均未重叠或超出窗口。区分首次启动拦截、校验或损坏警告和辅助功能权限。
- 交互式 Upe.Tests 19/19，新增中英文提示各一项。`Tools/Test-UpeEditor.ps1`、`Tools/Test-UpeExtended.ps1` 和 `Tools/Test-UpeMacInstall.ps1 -Project <lab> -PreviousTool artifacts/upgrade-from/unity-dialog` 通过。验证临时目录安装升级、技能定位、授权后空闲查询、卸载。控制台零错误零警告，恢复 auto-tick 并正常退出。
- 下一步在 Windows x64 上按[维护指南](maintaining.md)执行原生构建、宿主、安装器与交互式回归。包内 Windows 工具仍是 0.3.0，更新后须复验最终双平台归档。若改用要求 Developer ID 的渠道，按渠道完成签名、公证和复验。

### 2026-12-19 · 0.4.0-preview.1 历史候选 r3

源码为 `a1e7a4f` 上的本轮工作区，未提交或发布。macOS 26.7.3 arm64、Unity 6000.6.9f1 arm64、Pipeline 1.1.0、Unity CLI 1.4.0、.NET SDK 10.0.107、PowerShell 7.6.11。r3 为本机构建目录名，包版本仍为 0.4.0-preview.1。下表仅供追溯 r3。

| 文件 | SHA-256 |
|---|---|
| `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | `AB8DD4F2DD15B4EB73BE7C2C61CF582656EC0010FD72150EF4E313F8F9E46A2F` |
| `unity-dialog-osx-arm64.tar.gz` | `DD50CE915B190100E6AE037A762BCC8D32AB33C819E77097BF753F4E15BDE575` |
| `Tools~/osx-arm64/unity-dialog` | `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770` |

| 范围 | 命令与观察 |
|---|---|
| M0 | 独立副本中执行 `dotnet build Tools/UnityDialog/src/Cli/Cli.csproj -c Release -r osx-arm64`、`dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release`，均用 `-m:1 -p:UseSharedCompilation=false`。22/22，Release 依赖中无 WindowsDesktop、WMI、Windows 后端和测试宿主。`Tools/Test-UpeContracts.ps1` 9/9 |
| M1、M2 | 最终源码重新按顺序运行 `Tools/Test-UpeMacHost.ps1 -ReadOnly` 和无参数宿主脚本，下方授权检查全部通过。全部 AppKit 宿主已退出 |
| M3、M4 | `Tools/Publish-Upe.ps1 -BuildName mac-preview-r3` 后用 `Tools/New-UpeLab.ps1 -Name UpeLabMac5 -Archive <tgz>` 新建工程。初始场景无修改，前台、auto-tick 关闭、控制台游标 0、按项目查询无弹窗。临时开启 auto-tick，`unity --json command test run --project-path <lab> -- --mode editor --filter-type assembly --filter Upe.Tests` 17/17。覆盖损坏包拒绝、替换保护、离线安装与可选技能 |
| 编辑器 | `Tools/Test-UpeEditor.ps1` 和 `Tools/Test-UpeExtended.ps1` 传入 `-Project <lab>`，同名窗口 1/0，隐藏、禁用、重名、错 ID 零误写，混合树、脱敏、滚动、重绑定、焦点和关闭限制通过。pixelScale 2，zoom 1、2 按钮均只激活一次，旧帧失效 |
| 安装与技能 | 打开干净的 SampleScene 后执行 `Tools/Test-UpeMacInstall.ps1 -Project <lab> -PreviousTool artifacts/upgrade-from/unity-dialog -TestInteraction`。含空格、单引号的临时用户目录，初装 0.3.0 标识的本地旧构建、升级至 r3，两次 doctor 均 granted。zsh 复制命令和技能的 HOME 路径均可用。系统 PATH 且 DOTNET_ROOT 无效时仍能运行。安装后的工具通过空闲查询、下列交互与卸载。未安装到正式用户目录 |
| D03 → D01 → D02 | 安装脚本调用 `Test-UpeDialogs.ps1`，五个分支分别创建夹具。每次写入字段、点击提交、按运行编号和窗口身份复查、应答一次、回读原工程。目标提交一次，对照零次。Question 选择 Cancel 得 false。Cancel 保留脏状态、内存修改及旧磁盘值。Save 清除脏状态且磁盘与内存一致。Ignore 保留脏状态、内存修改和外部磁盘值。Reload 清除脏状态且内存与磁盘均为外部值 |
| D04、D08 | 安装脚本调用 `Test-UpeBlocking.ps1`，先验证自关闭，再对托管模态只读查询。375 ms 返回 UNSUPPORTED，未分发，自行恢复。真正请求域重载前观察进程仍在运行。重载期间读到 STALE_TARGET，零弹窗、零分发，原 PID 与启动标识一致，代码加载次数 1 → 2，恢复 ready。另一工程复验也观察到 WAIT_TIMEOUT，计数 2 → 3。仅重载期间允许 Mac 只读观察出现目标失效，须核对原进程、加载计数和恢复情况 |
| 清理 | 每次回到 SampleScene，SHA-256 始终为 `07fce8b04804ddccb3026db5b43d8dc41ba138e49d50d36a5c24877081eacdca`。无未保存内容、原生对话框、测试窗口或临时场景。两工程控制台和编译均正常，零错误零警告，auto-tick 恢复为关闭，正常退出。临时工程已清理 |
| 归档 | 76 个文件、36 个 GUID。两平台工具校验值和声明文件通过。两种归档中的 Mac 文件逐字节一致，可执行且 `codesign --verify --strict` 通过。`Tools/Test-UpeMacDoctor.ps1 -Exe <解压工具> -Count 100` 返回 granted 100 次。`-PackageOnly` 生成相同 tgz。两份归档均通过 `shasum -a 256 -c SHA256SUMS` |

**r3 当时的 M5 条件，r4 已调整**　`codesign -dv` 显示 arm64、adhoc，`security find-identity -v -p codesigning` 中 Developer ID Application 数量为 0。自包含文件当前仅用于本地验证。Windows CLI 已用 `-r win-x64 -p:EnableWindowsTargeting=true` 交叉编译，零警告、零错误。包内 Windows 工具仍为 0.3.0。当时尚未选择默认开源分发方式，最新要求见 r4。未上传或推送标签。

### 2026-12-19 · 授权后复验与问题定位

用户在系统设置授权后，Code 会话中运行 r2 的 `unity-dialog doctor --json`，工作进程返回 `granted`、退出码 0。未授权结果见下方历史记录。

| 范围 | 命令与观察 |
|---|---|
| M1 | `Tools/Test-UpeMacHost.ps1 -ReadOnly` 验证宿主独立退出、Release 拒绝测试进程、CF 正常及异常清理 100/100、同一进程真实 AX 枚举 100/100，逐次检查自有引用归零。独立窗口及 Sheet 跨 CLI 复查成功，错误 PID 被拒绝，空闲列表为空、等待返回 WAIT_TIMEOUT，零分发。新工程按项目查询的 PID 与 Unity CLI 一致 |
| M2 | `Tools/Test-UpeMacHost.ps1` 验证两个同名弹窗。第一实例首次 Cancel 后出现后续弹窗，返回 FOLLOWUP_DIALOG，旧令牌失败，第二实例仍保持原状。单独授权的后续 Cancel 和后台 Sheet 各一次，无额外激活，宿主仍在。慢响应宿主记录一次 Cancel，返回 UNKNOWN_OUTCOME 后自行恢复。另通过跨进程互斥、异常退出防重放和监督超时测试 |
| M3 诊断 | `UpeLabMac4` 来自 r2。真实 Unity 将浮动 EditorWindow 标为 AXDialog，初版对 Question 返回 UNSUPPORTED。仅排除确定为非模态且只有标题栏控件的窗口后，成功识别和取消。Save 曾返回 PRECHECK_FAILED，另一次在分发前复查初始标识发现 STALE_TARGET。两次均未分发，重新核对 PID、工程、唯一运行编号与按钮后，各自单次保存并回读，清理后原场景哈希不变。Mac 的非零超时 wait 改为连续两次只读快照一致再返回 |

只读对照发现，AX 已出现正文和按钮后约 0.4 秒才取得 WindowServer 编号，前两次观察可能都没有编号。在非零超时 wait 中，身份尚不完整时为稳定结果额外留出最多一秒，保持原有身份校验。仅有标题栏的窗口及编号延迟均有模拟回归。真实五个分支在修正后的 Release 和 r3 安装版各完整通过一轮。

### 2026-12-19 · 0.4.0-preview.1 历史候选 r2

本节仅记录授权前的 `dist/mac-preview-r2`。旧目录 `dist/mac-preview` 的工具有一次在执行 `doctor --json` 时异常退出 134，没有返回 JSON。macOS 报告的负责进程为 Code，父进程异常栈包含 `SocketAsyncContext.HandleEvents`。直接调用工作进程和随后复测均返回 4。Mac 父进程改为在独立线程同步读取输出，主线程继续监督超时。未修改 Windows 的读取路径。本节末尾的哈希表对应 r2。旧包停止用于验收。

| r2 复验 | 结果 |
|---|---|
| 启动及超时 | 解压独立包后运行 `Tools/Test-UpeMacDoctor.ps1 -Exe <exe> -Count 100`，100 次均正常返回拒绝授权，无崩溃。无 .NET 的 PATH 下能独立启动。此项未进行 AX 枚举。用 `MacProbe.dll --supervisor` 调用实际父进程监督代码，完整读出 1 MiB，模拟应答挂起 9.01 秒后返回 `UNKNOWN_OUTCOME`，退出码 6、分发状态未知 |
| 构建及只读 | 干净副本的 macOS、Windows CLI Release 编译零警告、零错误。.NET 20/20、契约 9/9。重新执行 `Tools/Test-UpeMacHost.ps1 -ReadOnly`，跨进程测试、超时、宿主自关闭、Release 拒绝宿主、CF 清理 100/100 及拒绝路径通过，授权测试仍阻塞 |
| 新包联调 | `Tools/New-UpeLab.ps1 -Name UpeLabMac3 -Archive <r2.tgz>`。交互式 Upe.Tests 17/17，Editor、Extended 两组脚本通过。PID 与项目一致，描述文件冲突被拒绝。MacInstall 从本地旧构建升级至 r2，哈希与下表相符，卸载完成。安装后查询返回 4，零分发。原场景无改动，auto-tick 恢复，控制台零错误零警告，工程正常关闭 |

**初版和 r2 共用环境，以下为初版验证历史。** 工作区基于 `a1e7a4f`。macOS 26.7.3 arm64、Unity 6000.6.9f1 arm64、Pipeline 1.1.0、CLI 1.4.0、.NET SDK 10.0.107、PowerShell 7.6.11。未对外发布。以下结果只覆盖列出的断言。

| 项目 | 命令与观察 |
|---|---|
| 构建与自动测试 | 在干净副本复验 M0。另运行 `dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release -m:1`，共 20/20。包括只读树、独立窗口和 Sheet 模拟、拒绝未知控件、按钮复查、超时、权限丢失与不完整枚举。Mac 模拟结果不能替代 AX 实测 |
| 只读宿主 | `Tools/Test-UpeMacHost.ps1 -ReadOnly` 中 AppKit 宿主按时自行退出，Release 按 PID 拒绝宿主，CoreFoundation 常规和异常清理共 100/100。Debug、Release、独立解压和实际安装的工具均返回 `ACCESS_DENIED`，退出码 4，零分发。两组原生 Unity 脚本均在创建弹窗前停止 |
| 跨进程互斥及防重放 | `dotnet Tools/UnityDialog/tests/MacHost/bin/Debug/net10.0/MacProbe.dll --receipts` 通过。使用真实 Controller、互斥锁和消费文件，模拟按钮。子进程进入分发后，另一个进程持不同令牌收到 `BUSY`。子进程正常返回和在分发中退出两种情况下，原令牌均可解析，但重放返回 `STALE_TARGET`，第二进程零次分发 |
| 宿主激活检查 | 初版将 AppKit 显示 NSAlert 时的激活计入操作，单独运行宿主复现。改为记录激活与失活事件，按操作前后增量检查。复验只读拒绝路径无新增激活，模拟日志可检出短暂激活。真实后台应答仍待授权验证 |
| 目标进程 | 在交互式隔离工程以 `dotnet Tools/UnityDialog/tests/MacHost/bin/Debug/net10.0/MacProbe.dll <pid> <lab>` 验证实际进程的启动标识、当前用户会话窗口、PID 与工程解析一致。描述文件与指定 PID 冲突被拒绝 |
| 编辑器 | 首个工程有模板图标的 LFS 占位文件导入错误。修改 New-UpeLab 排除无关启动教程后，用 `Tools/New-UpeLab.ps1 -Name UpeLabMac2 -Archive <tgz>` 建立新工程。基于初版本机包的交互式 Upe.Tests 17/17、Test-UpeEditor 和 Test-UpeExtended 均通过。目标提交一次、对照零次、4 项拒绝、滚动、脱敏及列表换行有效，pixelScale=2，GUI zoom 1 和 2 均通过。菜单显示 Apple Silicon 且散列校验通过 |
| 安装与清理 | `Tools/Test-UpeMacInstall.ps1 -Project <lab> -PreviousTool <old>` 用两个不同的本地构建，在包含空格和单引号的临时用户路径安装技能与 0.3.0 标识的开发构建，升级到预览版，验证可执行权限、zsh 命令、签名和哈希。两次 doctor 均正确报告拒绝。卸载后两个文件均已移除。未写入用户正式目录。两个工程均已恢复 auto-tick 并正常关闭，新工程控制台零错误、零警告 |
| Windows | 在副本中分别交叉编译 CLI Release 和 Host Debug，使用 `-r win-x64 -p:EnableWindowsTargeting=true`，零警告、零错误。包内 Windows 工具保留原 0.3.0 文件。Windows 发布前需原生重建并回归 CLI、宿主、安装器及交互式编辑器 |

**r2 归档**　`Tools/Publish-Upe.ps1 -BuildName mac-preview-r2` 生成以下本地产物。`-PackageOnly` 另行打包的 tgz 逐字节一致。清单有 76 个文件、36 个 GUID。两种归档解压后的 Mac 工具与运行时声明一致，可执行位和 `codesign --verify --strict` 通过。用独立工具在仅系统 PATH、DOTNET_ROOT 指向不存在目录的环境运行 doctor，成功启动并报告无权限。

| 文件 | SHA-256 |
|---|---|
| `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | `4E3D5D0E9062C831327E0640BD9EC79BBD77B1A14DA8CE6D7C6E630189FD8583` |
| `unity-dialog-osx-arm64.tar.gz` | `6058528FC6196FB5FF72434207D3D7AC917A168E8A8F5C58E803E102B9881B08` |
| `Tools~/osx-arm64/unity-dialog` | `BEA06AC06B20161B6A8A480C703C33B473C6500513FF68337605893C5CAFEA16` |

**r2 当时的恢复入口，后续已授权**　由用户决定是否授予调用程序辅助功能权限。先在同一入口重新运行 `doctor --json`，再执行 `Tools/Test-UpeMacHost.ps1 -ReadOnly`。通过后按[维护指南](maintaining.md)完成宿主应答、真实场景和安装后查询。系统未找到 Developer ID Application 签名身份。禁止将当前候选标作已认证版本。

### 2026-12-19 · M0 工作区

macOS arm64、.NET SDK 10.0.107、项目临时工具 PowerShell 7.6.11。排除 bin、obj 和 TestResults 复制工具和契约，在副本中执行计划 M0 三条命令。Release 零警告和错误，未改测试项目即可通过原 7 项。9 个实例均通过 Schema，检查 unity-dialog.deps.json 未包含 WindowsDesktop、System.Management、Windows 后端或测试宿主。下一项 M1。

### 2026-12-19 · 0.3.0 开发前基线

源码 `a1e7a4f`，macOS 26.7.3 arm64、Unity 6000.6.9f1 arm64、CLI 1.4.0、Pipeline 1.1.0、.NET SDK 10.0.107。使用 `npm pack --offline --ignore-scripts` 打包，73 个文件，SHA-256 为 `AC6ED0041024F864A46B142087385DCAC3B1E71990BB0EA6ED67F43B0E7E38B3`。在临时工程中引用 tgz 并启用 testables 和 UpeTestLab。未找到 pwsh，本次未执行仓库的 PowerShell 发布与联调脚本。

| 检查 | 观测结果 |
|---|---|
| `unity test` 批处理 | 11/13。两项 ExtendedTests 分别缺少焦点窗口与 SceneView。交互式复核均通过 |
| `unity command test run -- --mode editor --filter-type assembly --filter Upe.Tests` | 交互式 13/13。Windows 安装器的 4 项测试未编入 Mac 程序集 |
| CLI 同名窗口与 IMGUI | 目标计数 0 → 1，输入及提交均为 Probe，对照保持空值和 0 次。pixelScale=2 时 GUI zoom 1、2 各验证点击一次 |
| .NET 构建和模拟测试 | `dotnet build Tools/UnityDialog/UnityDialog.slnx` 报 NETSDK1100，涉及 Windows 和 Host。Core 单独构建通过。仅在临时副本中让测试继承 net10.0 并直接引用 Core，原 GuardTests 7/7 通过 |

测试窗口已清理，auto-tick 恢复为关闭，控制台零错误、零警告，编辑器正常退出，临时工程已清理。该记录只说明可复用范围。未运行 Mac 原生弹窗、安装或签名验证，不能据此标记 M0–M5 通过。

## 0.3.0 · 单文件工具和离线安装

2026-12-19 在 Windows x64、Unity CLI 1.4.0 下验证。仅打包和组合构建的 UPM 压缩包哈希一致。两次构建均包含 72 个文件、36 个唯一 GUID。单文件工具在两个临时安装目录独立执行 `doctor --json`，均返回 `ok` 和版本 `0.3.0`。

| 验证项 | 结果 |
|---|---|
| Unity 2022.3.62f3 + 移植版 Pipeline 1.1.0 | 16/16 EditMode 通过。确认安装菜单和校验状态，控制台 0 错误 |
| Unity 6000.6.9f1 + 官方 Pipeline 1.1.0 | 16/16 EditMode 通过。确认安装菜单和校验状态，控制台 0 错误 |
| 安装、替换与错误处理 | 两边都将窗口目标重定向到隔离工程的临时目录并触发 Install。自动测试覆盖替换、文件变化、损坏拒绝和旧文件保留。未写入用户正式安装目录或修改 PATH |
| Windows 原生消息框 | .NET 测试 7/7。Unity 6 初次后台回调等待超时，清理后开启 auto-tick，临时安装的程序通过 Question、Cancel、Save、Ignore、Reload 共 5/5，原场景与 auto-tick 已恢复 |

以上为加入 Skill 前的结果。未重新验证 Player 构建和其他操作系统。

### 0.3.0 · 可选的 unity-dialog Skill

同日用包含 Skill 的压缩包在上述两个版本分别通过 17/17 EditMode 测试，退出前控制台均为 0 错误。两边都将安装窗口的目标重定向至带空格的临时用户目录，先点击 Install skill 并比对文件哈希，再点击 Install。未写入真实用户的工具或技能目录，未修改 PATH。测试覆盖检查后文件发生变化时拒绝覆盖。

补充用户目录回退逻辑后，在无法解析 `unity-dialog` 短命令的 PowerShell 会话中测试定位脚本。两个临时目录的 EXE 均返回 `doctor` 成功。沙箱内的 `list` 返回 `ACCESS_DENIED`，在获准访问桌面的会话中按工程路径查询均返回目标编辑器 PID 和空弹窗列表。本次未测试 Codex 自动触发。

更新 Skill 文本和说明后通过格式校验及重新打包检查，共 73 个文件、36 个唯一 GUID。`dist/0.3.0-agent/` 下压缩包的 SHA-256 为 `0C13FC496948968FA00D643DC0F20D73F7A2373190E921383A7D5C04721E97F0`。

## 0.2.0 · UPM 改名与安装验证

2026-12-18 在 Windows 使用 Unity CLI 1.4.0 和同一份 `com.eriseven.unity-pipeline-extension-0.2.0.tgz`。当前构建及复验步骤见[维护指南](maintaining.md)，下文旧版本记录保留当时的包名、命令和哈希。

| 验证项 | 结果 |
|---|---|
| 开发工程 | Unity 6000.6.9f1 批处理导入退出码 0。28 个既有 GUID 全部保留，新增 5 个 |
| 发布内容 | 63 个文件，33 个唯一 GUID。源目录与 tarball 文件清单一致，7 个 JSON 契约样例通过 |
| Unity 2022.3.62f3 + 移植版 Pipeline 1.1.0 | 13/13 EditMode 测试、两组 CLI 联调通过，控制台 0 错误 |
| Unity 6000.6.9f1 + 官方 Pipeline 1.1.0 | 13/13 EditMode 测试、两组 CLI 联调通过，控制台 0 错误 |
| Greeting Window | 两个工程均通过 Package Manager API 导入样例，打开菜单、查询、输入、点击、回读 `Hello, Ada!`、关闭均成功 |

仅打包 UPM 和同时构建 Windows 工具时，生成的 `.tgz` 的 SHA-256 均为 `6B91833D75ABADB443AEF1B040A2994652F8016C63D4858FD14D1086963F0C4C`。Windows 工具的 `doctor` 返回 `ok`。测试工程创建脚本拒绝旧 ID 的压缩包，构建脚本拒绝覆盖已有目录。

上述验证覆盖本地压缩包与嵌入式开发工程，未复测独立的 Windows 消息框交互和 Player 构建。

补充 [GitHub 仓库](https://github.com/eriseven/unity-pipeline-extension) 地址后，包内两份 README 和 `package.json` 已更新。重新打包的 `.tgz` 通过文件清单与 GUID 检查，SHA-256 为 `0E19E0F12A928870935B1413AD5C6E2D82C3420DF8EB657EE59A3079CEB9097C`。上述编辑器回归结果对应补充地址前的压缩包。

## 0.1.1 · Unity 2022.3 与 Unity 6 兼容性

2026-12-18 在 Windows 上使用 Unity CLI 1.4.0，在两个独立工程中安装同一份 `com.local.unity-pipeline-extension-0.1.1.tgz`。两个工程均通过 `Tools/Test-UpeEditor.ps1` 和 `Tools/Test-UpeExtended.ps1`，控制台均为 0 错误。

| Editor | Pipeline 1.1.0 | Upe.Tests | 绑定变化检查 |
|---|---|---|---|
| 2022.3.62f3 | Unity 2022.3 移植版 | 13/13 | 替换 `IBindable.binding` 后旧 ID 失效，重新查询后可写入 |
| 6000.6.9f1 | 官方版 | 13/13 | 替换 `VisualElement.dataSource` 后旧 ID 失效，重新查询后可写入 |

2022.3 通过绑定对象和路径判断变化。如果绑定对象与路径都不变，扩展无法据此识别底层数据源替换。本次未复测独立的 Windows 对话框工具和 Player 构建。

## 0.1.0 · 原始验收

**0.1.0 · 2026-12-17 · A、B、C 通过，D 未开始。** 验收源码提交 `8067d42819ec1b1c1eddfd7307a2892ac63da5e9`。

基线为 Windows x64、Unity 6000.6.9f1 x86_64、Unity CLI 1.3.0、Pipeline 1.1.0、.NET SDK 10.0.405。场景测试使用独立工程，原生测试使用该工程或限时宿主。各阶段的测试数为当时执行数，最终结果见 RW。

## 开发顺序与结果

| 任务 | 环境与命令 | 用例与结果 | 状态与清理 |
|---|---|---|---|
| T0 · 0.1.0 | 隔离工程，`Tools/Test-UpeContracts.ps1`，`unity command test run --mode editor --filter Upe.Tests` | 4/4 契约通过，1/1 EditMode 通过。同名窗口独立，控件重复名称可查 | PASS，夹具已关闭 |
| E1 · 0.1.0 | `unity command --query upe`、`upe.window list` | 注册成功，同名窗口的 ID 不同。重载后旧 ID 返回 STALE_WINDOW，未分发 | PASS，枚举未新增窗口 |
| E2–E3 · 0.1.0 | 隔离工程，EditMode 过滤 Upe.Tests，`Tools/Test-UpeEditor.ps1` | 5/5 通过，过期、跨窗口、重复、脱离、禁用及隐藏均拒绝。真实 CLI 输出经 Schema 验证，目标 0→1 并提交 Probe，对照 0→0 且内容为空 | PASS，两窗口清理完成，控制台 0 错误 |
| N1 · 0.1.0 | .NET 10，UnityDialog 目录下 `dotnet test tests/Tests.csproj` | 5/5 通过，覆盖 PID、过期、覆盖、并发、重放、风险和超时 | PASS，假后端 |
| W0/W1 · 0.1.0 | `Tools/Test-UpeHost.ps1`，真实 Win32 消息框 | D05–D07，跨 PID 被拒绝，跟进框未自动应答，另一实例无变化。后台取消成功，空闲等待超时。沙箱无权限查询返回 ACCESS_DENIED | PASS，测试进程有独立 45 秒退出时限 |
| V1 · 0.1.0 | `Tools/Test-UpeDialogs.ps1`，Windows 6.6 隔离工程 | D03 Cancel 返回 false。D01 Cancel 保留脏状态、Save 持久化内存标记。D02 Ignore 保留内存标记、Reload 读回外部标记。5/5 实际应答，提交次数均为 1，对照均为 0 | PASS，每轮恢复原场景，文件哈希一致，无测试场景残留，控制台 0 错误 |
| E4 · 0.1.0 | EditMode、`Tools/Test-UpeExtended.ps1` | 选择器、混合控件树、深度 12 和 500 节点截断、子树续查、密码脱敏、绑定回调、关闭限制均通过。Toggle、Mobile、滚动偏移 60 可回读。真实 ListView 滚到第 90 行后，第 0 行旧 ID 返回 STALE_ELEMENT | PASS，夹具已关闭 |
| E5 · 0.1.0 | 同上，`GUI.Button` 适配窗口 | 1×、2× GUI 缩放均精确触发一次，实测 pixelsPerPoint 为 1.25。改标题、失焦、改变布局、越界及重用快照均被拒绝 | PASS，夹具已关闭。未切换系统 DPI |
| RW · 0.1.0 | 新建工程，通过 local-tarball 安装 tgz，解压自包含 ZIP，按下表回归 | EditMode 12/12，.NET 7/7，契约样例 7/7。第 7.1 节与 D01–D08 在 Windows 基线上通过 | PASS，未留下临时场景或测试窗口 |

## RW 验收记录

| 范围 | 实际操作和结果 |
|---|---|
| 7.1 | 两个同名窗口均从空值和 0 开始。目标提交一次 `Probe`，对照值为空且计数为 0。隐藏、禁用、重复名称、错误 ID 各用一对新窗口，均拒绝且两侧计数保持 0。四类成功响应均通过 Schema 校验 |
| D03 | 真实 Unity 自定义确认框按 Cancel，插件记录 false |
| D01 | 观察进程在点击前启动。独立场景分别验证 Cancel 保留脏状态且磁盘未改、Save 清除脏状态且磁盘保存内存标记 |
| D02 | 外部改写独立测试场景。Ignore 保留内存标记，Reload 载入外部标记。D01–D03 共 5/5，逐轮核对目标计数 1、对照 0 及提交值，并按路径和 GUID 清理 |
| D04 | 先验证自关闭，再触发真实 ShowModalUtility。原生端返回 5 / UNSUPPORTED，无可操作按钮。采样滞后 3795 ms，检查耗时 2524 ms。窗口自行关闭，主线程恢复 |
| D05 | 两个限时 WinForms 宿主显示同名对话框。交叉 PID 校验失败，旧窗口被替换后原请求失效，另一实例未改变 |
| D06 | 首次应答返回 7 / FOLLOWUP_DIALOG，第二个窗口仍在，独立查询核对后单独取消 |
| D07 | 受限进程查询得到 ACCESS_DENIED。后台消息框可取消，空闲等待返回 WAIT_TIMEOUT。宿主阻塞 Cancel 处理 12 秒，CLI 有界返回 UNKNOWN_OUTCOME。宿主日志仅有 ready → cancel → resumed，重复请求被拒绝。查询、应答、失败的真实 JSON 通过 Schema 校验 |
| D08 | 真实脚本域重载，发布包工程代码加载次数 2 → 3。主窗口短暂禁用时返回 UNSUPPORTED，可操作弹窗 0，dispatched=false。源码工程另一次返回 WAIT_TIMEOUT。两次均恢复 ready |
| Player | StandaloneWindows64 构建 `build_66640afe3634` 成功，0 错误、0 警告。递归检查产物，未发现 Upe.*、unity-dialog、UIAutomation*、WindowsBase、PresentationFramework 程序集 |

D05–D07 的宿主仅允许 Debug CLI 通过 PID 定位。Release CLI 仅允许 Unity Editor。D01–D04、D08 的发布验收使用解压后的 Release CLI。原生端仅覆盖识别出的标准消息框，不自动处理文件选择器、账号输入、权限窗口及自绘模态界面。IMGUI 的 snapshot 仅提供布局和像素尺寸。macOS 和其他 Unity 版本未认证。

## 构建与复验

以下为 0.1.0 验收时从仓库根目录执行的命令。复验历史版本请使用对应提交。当前版本构建和测试请参阅[维护指南](maintaining.md#build-and-verify-a-package)。

```powershell
./Tools/Test-UpeContracts.ps1
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1 -p:UseSharedCompilation=false
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build -m:1
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName 0.1.0
Expand-Archive ./dist/0.1.0/unity-dialog-win-x64.zip -DestinationPath ./Library/UpeRelease
$exe = './Library/UpeRelease/unity-dialog/unity-dialog.exe'
$lab = ./Tools/New-UpeLab.ps1 -Name UpeLabRW -Archive ./dist/0.1.0/com.local.unity-pipeline-extension-0.1.0.tgz
unity --non-interactive open $lab --editor-version 6000.6.9f1 --architecture x86_64 --until-ready --timeout 600
unity --json command console status --project-path $lab
unity --json command scene open --path Assets/Scenes/SampleScene.unity --project-path $lab
unity --json command test run --mode editor --filter Upe.Tests --project-path $lab
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $exe
$build = unity --json command build run --confirm true --output-path Builds/Check/UpePlayer.exe --project-path $lab | ConvertFrom-Json
unity --json command build status --id $build.buildId --project-path $lab
```

等构建状态为 completed 且结果为 Succeeded 后，检查 Player、控制台和场景，再正常退出隔离工程。

```powershell
Get-ChildItem "$lab/Builds/Check" -Recurse -File | Where-Object Name -Match 'Upe\.|unity-dialog|UIAutomation|WindowsBase|PresentationFramework'
unity --json command console status --project-path $lab
unity --json command scene list_open --project-path $lab
unity --json command editor quit --project-path $lab
```

**清理结果**　源码工程与发布工程退出前均为 ready，compilationFailed=false、consoleErrors=0，最终控制台游标分别为 43、8。活动场景均为未修改的 SampleScene。两次退出均返回 exitCode=0、saved=[]、discarded=[]。原工程与两份副本的场景 SHA-256 一致，为 `07FCE8B04804DDCCB3026DB5B43D8DC41BA138E49D50D36A5C24877081EACDCA`。测试工程和解压目录仅保留在忽略的 Library 下。

## 发布文件

文件在 `dist/0.1.0/`，已重新计算 SHA-256 并与 SHA256SUMS 比对。构建目录不进入 Git。

| 文件 | SHA-256 |
|---|---|
| com.local.unity-pipeline-extension-0.1.0.tgz | `8E754BC59092F86A6AEB306B0CC9FD2067F1E80155395ACB56F4C9AC9FF75300` |
| unity-dialog-win-x64.zip | `C092A33E12E91DEFA968039FEF97647E63617BA3FF4E58FE21EDE8FF028DB68A` |
