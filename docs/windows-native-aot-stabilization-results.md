# unity-dialog Windows Native AOT 第二阶段实测

**Windows 本机 PASS，干净 Windows BLOCKED，可以移交 Mac，不可正式发布。** 第 1 批 Unity 6 升级失败，修复后冻结第 2 批。

2026-12-19 至 2026-12-20，Asia/Shanghai。本报告只覆盖 Windows B0–B5。原发布版本、默认托管后端、用户安装和技能保持不变。无提交、推送、标签或对外分发。

## B0　基线与证据

工作区 `E:\source\unity-pipeline-extension`，HEAD `67f4337353a2ce23f65e4187ae875c4f4b329cb4`，父提交 `0b4c8e3241b06f3296e043c8d23acba217bf66c6`。起始 main 干净，领先 origin/main 两个提交。以下日志相对 `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\`，断点在同级 `../current.md`。每个长任务保留同名 ps1、log、err，超时见断点。A 阶段目录 `artifacts/windows-aot/w1219-21` 原样保留。

- PASS，见 start.txt、tools.txt、baseline.log、green.log。Windows x64，PowerShell 7.6.11，Unity CLI 1.4.0，.NET SDK 10.0.405，MSVC 14.51.36231，Windows SDK 10.0.26100.0，npm 10.9.2。两次默认解决方案构建均可用，Core 14/14、契约 9/9、原包 76 文件和 36 GUID。现有 Editor PID 323164 排除在操作范围以外。
- 原版基准及升级输入 `base/unity-dialog.exe` 为 65,211,690 字节，`21FD6F1C94E5962336A1ECE76BA92180B97302F36176F2E58C2AAD4ACED0863A`。旧互操作夹具 `base/olddebug/unity-dialog.exe` 为 `C583E63F1EC23CB8B30C019EF8FC386464E3245C230F44806D6CD52A05423344`。A 的 `final/publish/unity-dialog.exe` 为 3,832,832 字节，`F5E4D62C27F950ADD92027C347BFF40D8521AAC00470D009B604A3C83C619585`，均按本机文件核对。
- 未提交代码和测试共 10 个文件，清单见 BASELINE.txt。另有本文和 [Mac 交接单](windows-native-aot-b-mac.md)。未改 CLI、Core、JSON v1、默认提供程序或主工作区包内预编译文件。共享安装器有改动，Mac 仍保留单次替换和原权限设置。

## B1　按钮状态与调用一致性 PASS

- 在修复前给 `Build-UpeWindowsAot.ps1`、`Upe.cpp` 和 `Test-UpeHost.ps1` 增加 Debug 专用夹具。red.err 中零 HWND 仍报告 True/True，预期失败发生在应答前。只对指定 PID、标题 UPE Test 的 Debug 快照模拟零 HWND、非子 HWND、PID 校验不符、隐藏、禁用和枚举后失效。正常 Invoke 要求真实 pattern 存在。Release 不定义 UPE_TEST_BUTTONS，检查 EXE 无该环境入口。
- 一轮生产修复。`Upe.cpp` 在枚举和实际调用前共用实时窗口检查，核对父子 HWND、PID、可见、启用及从属关系，BM_CLICK 前再次核对。`WindowsProvider.cs` 使用该结果并保留顺序和 ID。仍按原条件检查 UIA 启用、遮挡、敏感内容、名称、身份、指纹、时限、授权和单次登记。进入 Invoke 后不回退。
- 首次 green 构建和 Core、契约通过。真实 covered 夹具使原逐字比较失败，旧版将上层模态的两个按钮也列为下层窗口可用。仅调整 `Test-UpeWindowsRead.ps1` 对此四按钮夹具的断言，要求 TTFF → FFFF、旧父令牌失效、父指纹变化、其余所有字段不变。未重编 EXE。readhost.log/.err 中 plain、unicode、covered、disabled、password、complex、idle 全部通过，点击数为 0，100 次读快照 owners=0，采样句柄 296 → 296。
- Debug `6F7A2C215F3631FBF788D513887B2B364DD96E6EDAA0C3C82EADB0A14BED7E41`，Release 见下表。双向跨版 inspect、应答、授权拒绝、并发 BUSY、重复请求、预检失败后人工关窗、空闲超时和 Release 拒绝存活宿主均通过。D05–D07 通过。卡住的 worker 在 9052 ms 结束，宿主零调用。

| 夹具 | 退出与结果 | dispatched / verified | 实际调用 |
|---|---|---|---|
| zero、nonchild、foreign、hidden、disabled | 3 BUTTON_DISABLED | false / false | 各 0 |
| changed，旧版 token 遇资格改变 | 3 STALE_TARGET | false / false | 0 |
| expired，枚举后失效 | 3 PRECHECK_FAILED | false / false | 0 |
| invoke，标准按钮 | 0 DIALOG_CLOSED | true / true | 1 |
| D07 慢处理、exit、lost、hide | 6 UNKNOWN_OUTCOME | null / false | 各 1 |

## B2　真实安装器及文件保护 PASS

A 的 installer-failure.log 记录 `Unable to remove the file to be replaced`，旧哈希完整，事后独占读取可行，upgrade6.log 来自新夹具。没有异常类型或当时占用者证据。B2 首次诊断中普通共享锁返回不同错误，正常升级未复现。随后 B3 第 1 批 Unity 6 正常路径复现历史消息，见下。

在 UpeLabB19D，Unity 6000.6.9f1 PID 71756，使用核验过的 A 归档作诊断对照，哈希 `757FAA83A0879392E5FCA7B797F01B202E14A6B1CFF9568FF99F744323EC7B48`。不计入 B3。见 openDiag、diag、D-upgrades.jsonl、D-end.json。原始空场景、auto-tick 关闭、零警告和错误，正常退出。新增 `Tools/Test-UpeWindowsUpgrade.ps1` 在实验目录校验旧 EXE，等待 doctor 退出，经真实确认框后在后台线程调用包内 DialogInstaller.Install，保存请求、时刻、安装状态、异常和哈希。使用测试确认回调以便在确认后注入改写和捕获原始异常。完整菜单另由 `Test-UpeWindowsInstall.ps1` 验证，新增前后哈希与临时文件检查。`DialogInstallerTests.cs` 增加改写保护和 Windows 读共享锁两项。

| 请求 | 实测结果 | 遗留临时文件 |
|---|---|---|
| 正常，无独占预检或人为等待 | 首次替换为已核验的 A EXE | 0 |
| 允许读、不允许删 | IOException 0x80070020，原版完整 | 0 |
| 解锁后全新请求、再次明确确认 | 同一目标升级成功，哈希为 A | 0 |
| 确认后改写 | IOException 0x80131620，本地内容保留，SHA-256 为 `52F2F0065EAB36600DABC023026A10C61034DC373E77390457D4C2BE9298CB9A` | 0 |
| Cancel | 未调用安装，原版完整 | 0 |

### 第 1 批失败与修复依据

第 1 批仅作诊断，禁止移交。tgz `62DBDA18A435430926CDD2AB085B89DAF3241F5BAA674AF1B74F56C79D6CDC0A`，ZIP `A8DADFD132E56C07F8D7D06B226105E36E26E5BD314AB30BB1613A67DBEE96A6`。UpeLabB1922 PID 310472，UpeLabB196 PID 153752。matrix.log、menuRead.log、remaining.log、22-upgrades.jsonl、6-upgrades.jsonl、endFirst.log 为原始证据。

- 22 连续 3/3，EditMode 20/20、Editor、Extended、两套各 5 分支和 D04、D08 均通过，D04 为 2534 / 2627 ms。Player build_67eeed2dfb5a 有 127 个文件，0 错误 0 警告，Greeting 通过。首次菜单重定向后 JSON 解码报 install 字段第 36 位出错，当时实验目录只有 Setup.cs。只读确认无工具、技能或挂起动作，关闭空窗口。CP936 对 UTF-8 的 Replace… 样本复现同一异常。后续仅在测试进程内使用 UTF-8，新建临时目录继续未执行的安装步骤。没有重做已成功升级或已应答分支。
- 6 **0/1 FAIL**。2026-12-19 23:44:20 至 23:44:34，第一次正常请求 `c5b2f521d4854fbd9a0859fe4fe5f707`，旧 doctor 已退出、未做独占探测，确认只发一次。安装器抛出 System.IO.IOException / 0x80070497，消息与 A 相同。原文件仍为 21FD6F1C…，零临时文件，事后独占读取成功。停止本批其余验证和性能测试，两版场景、auto-tick、控制台恢复，正常退出。文件锁注入得到的是 0x80070020，只读属性得到 0x80070005，测试映像映射在本机没有阻止替换（image.log、image2.log、readonly.log）。不能推断是某个安全软件、Unity 或先前 doctor 占用。
- 已定位至 File.Replace 的 1175。根据微软 [ReplaceFileW 返回值](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew#return-value)，该错误保留两份文件的原名称。1176 和 1177 可能涉及重命名或部分完成，不能套用相同处理。A 缺少 HResult，无法回溯确认其底层原因。
- **一轮修复**。先用独立临时项目替换唯一的 File.Replace 调用点，验证旧代码遇 1175 后立即失败。夹具首次写入因嵌套字符串定界符未生成，修正后 retryRed.log 中三项预期失败。修复后 `Tools/Test-UpeWindowsReplace.ps1` 的 8 项通过（retryGreen.log）。一次或两次暂时异常后分别在第 2、3 次成功。持续 1175 在第 3 次向上传递，旧文件仍在。目标改写、临时文件改写、其他 IOException、主线程和技能分别仅进入一次替换。此为模拟错误码，注入只发生在测试工程副本。
- 生产 `DialogInstaller.ReplaceVerified` 只允许 Windows 线程池中的工具安装、同一次明确授权且原路径不变时处理该错误。额外等待 75 和 225 ms，每次校验临时文件哈希，紧接着复核已确认的原文件哈希，继续使用原子替换。没有删除旧文件、触发新弹窗或重发应答。不重试共享冲突、初装、技能或 Mac 替换。保留原有 finally 清理。诊断夹具和菜单验收记录实际 ReplaceAttempts。

## B3　冻结及隔离构建

仅第 2 批为最终候选。独立 source 副本编译 Full Debug 和 Release，c2/stage 在修复和新增测试完成后重新取工作区文件，打包前逐项核对 Tools/UnityDialog 及构建脚本与 source 相同。用 `Publish-Upe.ps1 -WindowsAot -AotBuild` 复用已测 Release。修复仅影响包，重建归档后未再打包，未重编 EXE。包和 CLI 仍为 0.4.0-preview.1。见 release/build.json、release/imports.txt、pack2.log、c2/freeze.csv。

| 文件绝对路径 | 字节 | SHA-256 |
|---|---:|---|
| `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\release\publish\unity-dialog.exe` | 3,832,832 | `8DD0CBE1B010F421CB436BC22228EC99FC35FA7FA43DBE701D9C193EF8DF2BCD` |
| `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\c2\stage\dist\aot\unity-dialog-win-x64.zip` | 1,928,736 | `21F470383DCD9F271A83ED81BF0D37D4266BD903A8570E08D14C545FDDF63EAA` |
| `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\c2\stage\dist\aot\com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz` | 29,075,445 | `91B043818D77F96090B57A90B8A48865174A2C3CBE4A4F3A6B11631E4D343EDC` |
| `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\c2\stage\dist\aot\SHA256SUMS` | 217 | `D5E50A243C24456284020F0AB397DCD7367FB3771B22647F0A08D3F5B3053E4C` |
| tgz 内 `package/Tools~/osx-arm64/unity-dialog` | 33,722,237 | `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770` |

- PASS，3.66 MiB，与 A 同尺寸，低于 10 MiB。PE 仅 ADVAPI32、bcrypt、KERNEL32、ole32、OLEAUT32、USER32、api-ms-win-crt-*。许可及 NativeAOT、ILCompiler 10.0.16 等声明通过。ZIP 4 项、tgz 76 文件、36 GUID、Mac 工具 0755，分别提取的 EXE 与上表一致。错误版本加同步校验、缺许可、坏校验和错误后端全部拒绝。default.log 中默认后端副本重建、默认校验和主包通过。
- 第 1 批的实验环境准备记录见 editors、connect、relocate、matrix。并行启动脚本退出 1，只留下 Hub 未登记提示，已核实 6 在导入，22 尚未打开。串行启动 22 时把本地移植副本放入实验工程 Library，Editor.log 明确拒绝该依赖位置。核验 PID 283252、启动时间、未命名空场景无弹窗后正常关闭，原等待命令报 Editor 已退出。在原实验工程根下 Backport 重新放入来自 `-BackportProject E:\source\unity-cli-test` 的 Pipeline 副本后启动成功。使用同一 tgz，未发出任何升级或弹窗应答。未更改来源工程。两版 CLI 提示 Hub 路径未登记、未登录，部分聚焦请求未获得前台。

### 第 2 批实机矩阵 PASS

`open6b.log`、`open22b.log` 核对两份原始 tgz、PackageCache EXE、进程路径、PID 和启动时间。两版来源均为 local-tarball，22 使用指定移植包的本地副本，6 用 registry。见 matrix2.log、verify2.log 及 c2 目录下的 *-lock.json、*-tests.jsonl、*-upgrades.jsonl、dialogs.csv、*-player.json、*-files.txt。按首次请求统计，单独报告文件调用次数。未混入第一批或故障恢复。

| 项目 | 2022.3.62f3 | 6000.6.9f1 |
|---|---|---|
| 实验工程 / PID / session | UpeLabB2022 / 315992 / 639332922006445158 | UpeLabB206 / 314916 / 639332921668003880 |
| Pipeline / Test Framework | 1.1.0 移植 / 1.4.6 | 官方 1.1.0 / 1.8.0 |
| 首次正常升级 | **3/3**，2 次无独占预检，加完整菜单 1 次 | **5/5**，4 次无独占预检，加完整菜单 1 次 |
| EditMode / Editor / Extended | 20/20、PASS、PASS | 20/20、PASS、PASS |
| ZIP / 安装版 Question、Cancel、Save、Ignore、Reload | 5/5、5/5 | 5/5、5/5 |
| D04 ZIP / 安装版，毫秒 | 2771 / 2708 | 2593 / 2575 |
| D08 两次代码加载计数 | 1 → 2 → 3 | 1 → 2 → 3 |
| 菜单安装、取消、确认、技能、定位、卸载 | PASS | PASS |
| Greeting 回读和移除示例 | Hello, Ada! / PASS | Hello, Ada! / PASS |
| StandaloneWindows64 | build_72379c7689dc，127 文件 | build_f91a891134a3，184 文件 |
| Player 错误 / 警告 | 0 / 0 | 0 / 0 |

- 每轮使用新目录和可信原版，doctor 退出后才开始。8 个正常请求共 8 次 File.Replace，均为 1 次成功，全部安装目录匹配实测 EXE，未遗留替换临时文件。6 再做锁定、解锁新确认、确认后改写、取消，实际替换次数 1 / 1 / 0 / 0，结果与 B2 相同。1175 在第 2 批没有自然发生，恢复能力由确定性故障注入验证。第一批 6 的失败仍计在该批 0/1 内。
- 20 个不同 runId，目标各 1 次、对照各 0 次。分别核验 Question 返回 false、Cancel 保留脏场景和原磁盘文件、Save 落盘并清除脏标记、Ignore 保留内存修改、Reload 使用外部标记。四轮 D04 均退出 5 且自恢复，四轮 D08 均退出 5 / UNSUPPORTED、未分发、同会话恢复。资源管理器选中文件、临时进程内无 PATH 定位、回退定位均通过。两份 Player 递归文件名检查无 Upe.*、unity-dialog、UIAutomation、WindowsBase 或 PresentationFramework。

### 性能 PASS

同机 Windows 10.0.26300 x64、Intel Family 6 Model 183、24 逻辑处理器，两台实验 Editor 空闲，目标 2022.3 PID 315992。每轮先原版后候选，首轮单列，热态最近秩。时延单位 ms，峰值为父进程工作集字节。见 bench2.log 及 c2/bench 下 machine.txt、inputs.csv、raw.csv、summary.csv。

| 命令 | 工具 | 首轮 | 热态 n | p50 | p95 | 峰值 |
|---|---|---:|---:|---:|---:|---:|
| doctor | 同机原版 | 370.418 | 100 | 238.053 | 244.247 | 63,045,632 |
| doctor | B | 48.394 | 100 | 49.018 | 60.380 | 13,164,544 |
| list | 同机原版 | 2830.036 | 30 | 2713.858 | 2823.601 | 63,184,896 |
| list | B | 2613.620 | 30 | 2574.335 | 2682.794 | 13,238,272 |

相对同机原版，doctor p95 下降 75.28%，list 下降 4.99%。对照 [A 实测](windows-native-aot-results.md) 的 161.081 和 2479.098 ms，分别下降 62.52% 和上升 8.22%。未触发相对同机原版回退超过 10% 的复测条件。264 次计时全部保留。采样间隔 5 ms，候选 doctor 有 43 次未捕获内存，CSV 为零，峰值不含 worker。文件缓存、后台活动与 WMI 抖动未隔离，跨时段差异不能单独归因于代码。

### 现场恢复 PASS

两版均返回原未命名空场景、两个根对象、不脏、Play Mode 停止、auto-tick 关闭。控制台零错误、零警告，正常退出，saved 和 discarded 为空。仅原有 PID 323164 留存。close2.log、c2/*-end.json、cleanup.log 记录现场，5 个实验工程均在核对创建时间、绝对路径、标记、锁和重解析点后移除。未修改系统 PATH、安全策略、用户实际安装或原移植工程。保留原包六项文件及 A 阶段证据。

## B4　干净 Windows x64 回传单

两项均 **BLOCKED**。本机有 SDK、VC 工具和 Unity，未提供第二台可用设备或干净虚拟机。开发机 PowerShell 非目标实测 3 / NOT_FOUND（nonTarget.json），系统导入检查通过也不能证明干净系统可用。不要卸载开发机组件或改变安全配置。

1. 在无额外 SDK、桌面运行时、VC 再发行包的全新交互式 Windows x64 上，记录系统版本、架构、已安装组件清单与快照标识。仅复制上表的完整 Release `unity-dialog.exe`，按完整哈希核对。用系统 PowerShell 运行以下脚本。首次启动和 doctor 应为 0、X64、interactive=true、windows-uia。进程查询应能明确拒绝当前 PowerShell PID（3 / NOT_FOUND，dispatched 和 verified 均 false），没有加载错误。保留退出码及脱敏 JSON。

```powershell
$exe = (Resolve-Path .\unity-dialog.exe).Path
if ((Get-FileHash $exe).Hash -ne '8DD0CBE1B010F421CB436BC22228EC99FC35FA7FA43DBE701D9C193EF8DF2BCD') { throw 'Wrong EXE' }
& $exe doctor --json
$LASTEXITCODE
& $exe list --pid $PID --json
$LASTEXITCODE
```

2. 另用具备交互式 Editor 的独立环境，记录安装 Unity 前后新增的运行库、Editor 版本和实验工程来源。用冻结 tgz 新建带标记的实验工程，记录场景和 auto-tick。核验 PID 和启动时间后在同一桌面执行如下命令。空闲 list 预期 0 和空数组。由操作员在该实验工程内打开标准测试消息框，list、inspect 均应返回 0，核对标题、按钮、PID 和 session。禁止 answer，操作员手动关闭，复查空闲和控制台。

```powershell
$lab = (Resolve-Path .\Library\UpeLabClean).Path
if (!(Test-Path "$lab/Library/UpeTestLab")) { throw 'Lab required' }
$editor = (Get-Content "$lab/Library/Pipeline/.unity-pipeline-port" -Raw | ConvertFrom-Json).pid
Get-Process -Id $editor | Select-Object Id,StartTime,Path
& $exe list --pid $editor --project-path $lab --json
# 手动打开测试框后
$l = & $exe list --pid $editor --project-path $lab --json | ConvertFrom-Json
if ($LASTEXITCODE -or $l.dialogs.Count -ne 1 -or $l.target.pid -ne $editor) { throw 'Unexpected target' }
& $exe inspect $l.dialogs[0].dialogId --pid $editor --project-path $lab --json
```

回传模板为「阶段 / 系统与架构 / 快照标识 / SDK、运行时、VC 清单与变化 / SHA-256 / Unity 与实验工程标记 / PID、启动时间 / 命令、退出码、脱敏 JSON / 现场恢复 / PASS、FAIL 或 BLOCKED」。不要附 Pipeline 令牌或完整命令行。

## B5　交接、复现与回退

- 唯一交接目录 `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\handoff\`。按 [Mac 清单及新会话提示词](windows-native-aot-b-mac.md) 将整个目录的 12 个文件原名复制到 `~/upe-aot-b-input/`。离线源树落在 `~/upe-aot-b-lab/`。使用完整 67f4337 快照及 changes.tar.gz，不依赖未推送分支或旧覆盖包。SOURCE.sha256 覆盖 235 个源文件，另带两份结果文档。完整清单 INPUTS.sha256 的哈希在 Windows 交付消息中提供，SHA256SUMS 保留脚本生成的原件。
- snapshot2.log、offline2.log 记录第 2 批恢复。第 1 批曾单独试还原 234 文件，已作废。第 2 批完整恢复 235/235，比较工作区、还原树和原工具，验证原包与契约，在另一个包副本用 ZIP 的三个 Windows 文件做离线核对，76 项及 ZIP 四项全部通过。未包含实验工程、日志、个人配置或 Git 历史。旧版 Mac 工具另由 Mac 端提供或用基线另建，不能用同哈希伪造升级。
- 本轮只在本机验收。Apple Silicon M1/M2 未执行，干净 Windows 两项 BLOCKED，新 Agent 自动选技能 BLOCKED（无独立会话），实际技能安装、手动定位及回退查找已通过。正式发布、签名渠道选择、版本变更、默认切换均未执行。生产安装器现有哈希复核与文件替换仍是两次文件系统操作，不能排除最后一次复核后的外部改写。持续占用、授权失效或结果不明时应保留现场和原始异常，不能自动重发应答。
- 回退保留主树默认后端和前版包。新命令可单独使用原版 EXE，核对哈希后再开始，不能对同一应答改用另一后端。若恢复工作，先读 current.md，核对 SHA-256、PID、启动时间和已有日志。第一批已失败，本次使用两批和一次 1175 修复，未使用第三批。无新证据不再开批次。

### 复现入口

在仓库根执行 [维护指南](maintaining.md#optional-windows-native-aot-build) 的默认构建、单元和契约检查。命令中的实验目录必须使用新名称，本次脚本路径和 PID 只供审计。Windows PowerShell 7 的独立验收进程设为 UTF-8，禁止直接重跑已提交动作的旧脚本。

```powershell
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$OutputEncoding = [Console]::OutputEncoding
$r = "$PWD/artifacts/windows-aot-b/b19"
$a = "$PWD/artifacts/windows-aot/w1219-21"
$d = "$r/debug/publish/unity-dialog.exe"
$x = "$r/release/publish/unity-dialog.exe"
$legacy = "$a/base/olddebug/unity-dialog.exe"
./Tools/Test-UpeWindowsRead.ps1 -DebugExe $d -LegacyDebug $legacy
./Tools/Test-UpeHost.ps1 -DebugExe $d -ReleaseExe $x -LegacyDebug $legacy
./Tools/Test-UpeWindowsReplace.ps1 -Output "$r/repro-$([guid]::NewGuid().ToString('N'))"
# 此处仅核对已冻结的原归档
$out = "$r/c2/stage/dist/aot"
& "$r/c2/stage/Tools/Test-UpePackage.ps1" -WindowsAot -Archive (Get-Item "$out/*.tgz").FullName -WindowsZip "$out/unity-dialog-win-x64.zip"
```

实机用 New-UpeLab.ps1 和同一已核验 tgz，22 加 -BackportProject。新实验工程内先读取 console status、editor status、scene list_open，核验标记、进程和原始状态后临时启用 auto-tick。升级最小复现见下。每条命令仅运行一次，锁定用例自身包含解锁后的新确认。

```powershell
$previous = "$a/base/unity-dialog.exe"
./Tools/Test-UpeWindowsUpgrade.ps1 -Project $lab -PreviousTool $previous -PreviousHash (Get-FileHash $previous).Hash -Exe $x -PackageHash (Get-FileHash $x).Hash -Case Normal -Evidence "$lab/Library/upgrade.jsonl"
# 其余独立夹具参数为 Locked、Changed、Cancel
```

实机执行记录见 matrix2.ps1、c2/common.ps1、c2/lab.ps1、c2/greeting.ps1、bench2.ps1。查阅 Unity CLI 的 editors-install.md、projects-templates.md、diagnostics-maintenance.md、integration-advanced.md、common-workflows.md 和 Pipeline 的 connectivity.md、build-and-compilation.md、editor-lifecycle-and-observability.md、scenes.md、scripts.md、runtime.md。
