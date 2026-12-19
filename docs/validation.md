# UPE 开发验证记录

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
