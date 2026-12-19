# Windows unity-dialog Native AOT 实测记录

**Windows 开发及两版 Unity 本机候选验收 PASS。** 62.19 MiB → 3.66 MiB。首次 Unity 6 隔离升级失败，旧文件保持完整，换新夹具后通过。干净 Windows 和 Apple Silicon 实机均未执行。本轮仅供本地验收，禁止作为同版本更新发布。

2026-12-19，工作区基线 `32eb77d112c7ea0a19bfc4b6def04ba9d9099fbe`，包版本保持 `0.4.0-preview.1`。本轮未提交。开始时仅有未跟踪的设计和任务书。以下证据相对 `E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21`，断点见上级 `current.md`。本轮独立于 [M5](validation.md)。

## A0　PASS

Windows x64，.NET SDK 10.0.405，ILCompiler / NativeAOT 10.0.16，MSVC 14.51.36231，Windows SDK 10.0.26100.0。沙箱内 SDK 服务查询受限，正常用户桌面成功。见 `start.txt`、`sdk.txt`、`base/files.csv`。原方案构建无警告，11 项 Core、9 个契约和原包 76 个文件通过。修改前先增加旧时钟样本，比较 Web、Claims 与 Fingerprint 字节，见 `base/check.log`、`base/bytes.log`。保存原 Release 和由原源码构建的 Debug。

| 构建 | 默认字节 | Size 字节 | 单 EXE ZIP 字节（默认 / Size） |
|---|---:|---:|---:|
| 最小程序 m1 / m2 | 1,106,944 | 1,028,608 | 551,574 / 532,863 |
| CLI、JSON、监督 c3 / c4 | 3,829,248 | 3,270,144 | 1,726,945 / 1,639,270 |
| 含只读 UIA、WMI ro1 / ro2 | 4,416,000 | 3,817,472 | 1,990,153 / 1,908,886 |

每个目录保留 build.json、imports.txt、publish.log、doctor.json 和 build/obj 下的 map.xml。c1 括号编译错误已修复。首次 WMI Next 的 1500 ms 在本机不足，旧工具同宿主约 2494 ms。改为 6000 ms，父进程仍限时。见 smoke.log、smoke-ab.log、smoke2.log。rd2 的 doctor、list、inspect、wait 均返回 0，尚未启用动作。

## A1　PASS

- 原生 UIA 的标题栏 Close 进入按钮列表。按 RawView 父节点识别标题栏。嵌套模态下禁用父窗口的直接子按钮也需要复核父窗启用状态。修复后 rd4 与 base/olddebug 同窗比较全部 JSON、解码令牌的 Target 与 Fingerprint，只归一化合法时间。双向 inspect 通过。
- read4.log 覆盖两进程同名框、遮挡、禁用、空闲、中文和非 BMP 长文本、密码及列表控件。密码与复杂控件返回 5，无敏感值，零点击。denied.log 中两版沙箱查询均 4。100 次同一 worker 枚举每轮原生快照所有者归零，句柄 293 → 293，工作集 30,543,872 → 34,328,576 字节。计数覆盖持有 COM 和字符串的快照所有者，未单独跟踪系统内部缓存。
- 2022.3.62f3 PID 323176 在 `UpeLabA1 中文 O'Brien` 有无描述文件均定位相同 PID 和启动时间。描述文件已恢复，正常退出，控制台零错误。首次直连包的导入补写 22 个 .meta 的 MonoImporter，逐项核对仅该变化后由已核验 M5 归档恢复，原包逐字节通过。见 a1-path.log、a1-quit.log、a1-meta.log。后续实验均用归档。

## A2　PASS

原生调用前再核对窗口和控件，明确没有 Invoke 才允许标准 Button 的 BM_CLICK。进入分发后只读观察。保留 TTL、互斥锁与原子登记。host5.log、fault5.log 通过后，额外的 hide5.log 复现仅隐藏窗口误报关闭。补充原 HWND 存活复核，见 host6.log。d6 / f6 同源构建重跑通过，Release 对存活的宿主返回 3 / NOT_FOUND。双向跨版本应答、显式授权拒绝、跨进程互斥和 CreateNew 登记均通过。D05–D07 跟进、空闲超时与 12 秒阻塞只触发一次。调用前失败后由宿主模拟手动关窗，PRECHECK_FAILED 且零次点击。分发后丢失权限、worker 退出、隐藏窗口均 UNKNOWN_OUTCOME 且各一次。卡住的 worker 在 9049 ms 由父进程结束，旧版并发请求 BUSY，宿主存活、无按钮消息。默认构建在宿主未退出时曾遇文件锁，退出后串行重建通过。regress.log 记录零警告、14/14、契约 9/9 和默认包。

## A3　最终字节与性能、Unity 双版本 PASS

| 文件 | 字节 | MiB | SHA-256 |
|---|---:|---:|---|
| base/unity-dialog.exe | 65,211,690 | 62.19 | `21FD6F1C94E5962336A1ECE76BA92180B97302F36176F2E58C2AAD4ACED0863A` |
| final/publish/unity-dialog.exe | 3,832,832 | 3.66 | `F5E4D62C27F950ADD92027C347BFF40D8521AAC00470D009B604A3C83C619585` |

未压缩大小降低 94.12%，距上限尚有 6,652,928 字节。停止体积优化。PE ProductName 为 Unity Dialog Native AOT Full Release。ProductVersion 为 0.4.0-preview.1 加基线提交，doctor 返回 0.4.0-preview.1、X64、windows-uia、per-target、interactive=true。final/imports.txt 仅见 ADVAPI32、bcrypt、KERNEL32、ole32、OLEAUT32、USER32 及系统 api-ms-win-crt-*。无 WPF、托管 UIA、System.Management、自建 DLL 或需另装的 VC 运行库导入。final/notices.txt 来自 link.rsp、project.assets.json 所指的 NativeAOT、ILCompiler 和 System.CommandLine。调试符号独立存于 final/symbols.zip。solo.log 中只复制最终 EXE，子进程仅系统 PATH，DOTNET_ROOT 和 DOTNET_ROOT_X64 指向不存在目录，doctor 通过并拒绝存活宿主。

本机 Windows 10.0.26300 x64，Intel Family 6 Model 183，24 逻辑处理器。两台标记实验 Editor 空闲，2022.3.62f3 为 list 目标。每轮先旧后新，首轮单列，p50/p95 用升序最近秩。计时覆盖父子进程启动到退出，含 5 ms 间隔的父进程内存采样。峰值为本组观测到的父进程最大工作集，未合并 worker。6 次 AOT doctor 未赶上内存采样，原始 CSV 记 0，计时均保留。未控制文件系统缓存、系统后台任务及 WMI 抖动。见 bench1/{machine.txt,inputs.csv,raw.csv,summary.csv}。early-start.csv 为独立补测的各阶段单次启动，受 Editor 导入负载影响，不混入空闲基准。

| 命令 | 版本 | 首次 ms | 热态次数 | p50 ms | p95 ms | 观测峰值字节 |
|---|---|---:|---:|---:|---:|---:|
| doctor | 原版 | 436.357 | 100 | 400.353 | 463.081 | 62,988,288 |
| doctor | AOT | 83.114 | 100 | 88.598 | 161.081 | 13,168,640 |
| 空闲 list | 原版 | 2923.280 | 30 | 2704.247 | 2906.940 | 63,410,176 |
| 空闲 list | AOT | 2501.746 | 30 | 2347.896 | 2479.098 | 12,369,920 |

在 UpeLabA322 / 149616 与 UpeLabA36 / 149224 加载原 M5 tgz。两组错误 PID 与项目路径组合均被拒绝，见 conflicts.log。两版 Question、Cancel、Save、Ignore、Reload 各 5/5，目标 1 次，对照 0 次。D04 分别 2760 和 2491 ms，返回 5 后自恢复。D08 均返回 5，未分发，原会话恢复，代码加载 1 → 2。见 real22.log、real6.log。两版恢复空场景和关闭的 auto-tick，零警告零错误，正常退出，工程锁释放，见 UpeLabA3*-quit.log。Unity CLI 曾提示未获得前台焦点，实测未影响目标选择。

## A4　Windows 双版本候选 PASS

绝对路径如下，全部为本机文件。只有 stage2 作为本轮候选。stage1 在读取最后一条导入名称时越过 PE 区段末尾，已修为按剩余长度读取并检查终止符。两个副本均独立于主包。

```text
E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21\final\publish\unity-dialog.exe
E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21\final\symbols.zip
E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21\stage2\dist\aot\unity-dialog-win-x64.zip
E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21\stage2\dist\aot\com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz
E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21\stage2\dist\aot\SHA256SUMS
```

| 文件 | SHA-256 |
|---|---|
| symbols.zip | `83231AE98285D5FB8EAD857EA7339F4493083722E0E0644C9879430001FF4962` |
| Windows ZIP，1,928,373 字节 | `D06C5F73AD2B6977703A682903CF864FF76AE1026AE71CD8A5F2DB3BB74B5B72` |
| 组合 tgz，29,074,981 字节 | `757FAA83A0879392E5FCA7B797F01B202E14A6B1CFF9568FF99F744323EC7B48` |
| SHA256SUMS | `F95A1B99C02DDA751852683A4741FA9354851BEA2139E5A96AED584E23B3A39C` |
| tgz 内 Mac 工具，0755 | `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770` |

- stage2/publish.log、archive.log、offline.log 记录 76 文件、36 GUID、ZIP 4 项白名单逐文件比对，原 Windows EXE 替换为 A3 原字节，Mac 不变。错版本并同步校验、缺少 ILCompiler 声明、损坏校验及错误后端四类隔离负例均拒绝。PackageOnly 重打 tgz 哈希一致。zip-roots.log 中 ZIP 解压版在隐藏 .NET 路径后查询实际 Unity 6 成功。
- 原方案在 default 隔离树重建通过，见 default-update.log 和 default-package.log。主工作区的插件和发布入口仍使用原方案。干净 Windows 及 Mac 待验证，禁止分发。

### 同一候选的 Windows 复验

| 断言 | 2022.3.62f3 | 6000.6.9f1 |
|---|---|---|
| 工程，PID | UpeLabA422，10480 | UpeLabA46，188744 |
| Pipeline / Test Framework | 指定移植版，1.4.6 | 官方 registry 1.1.0，1.8.0 |
| EditMode / Editor / Extended | 18/18，PASS，PASS | 18/18，PASS，PASS |
| ZIP Question、Cancel、Save、Ignore、Reload | 5/5 | 5/5 |
| 隔离安装版同五项 | 5/5 | 5/5 |
| D04 ZIP / 安装版 | 2741 / 2583 ms | 2934 / 2692 ms |
| D08 ZIP / 安装版 | 1 → 2 → 3 | 1 → 2 → 3 |
| 初装、取消、替换、技能、定位、卸载 | PASS | 首轮升级失败，新隔离实例 PASS |
| StandaloneWindows64 | build_518dfb763992，127 文件 | build_af6c5b0fc597，184 文件 |
| 构建错误 / 警告 | 0 / 0 | 0 / 0 |

- 两份 local-tarball 工程的 tgz、PackageCache 中的 EXE、A3 实测 EXE 逐项核验，见 recheck.log。各版的 5 个业务断言为 Question 返回 false、Cancel 保持脏状态且磁盘未变、Save 落盘并清除脏状态、Ignore 保留内存标记、Reload 读回外部标记。dialogs.csv 含 A3 和 A4 三组双版共 30 个不同 runId，每次目标 1、对照 0。D04 均为 5 并自行关闭，D08 均 5 / UNSUPPORTED，未分发，原 PID 和会话恢复。两版 Player 递归文件名均未发现 Upe.*、unity-dialog、UIAutomation、WindowsBase 或 PresentationFramework。
- 测试安装器每次提交前复核临时目的地。用 62.19 MiB 旧 EXE 和本地修改过的技能测试取消保留与确认替换，通过资源管理器选中、无 PATH 定位、回退定位和卸载检查。Unity 6 首次调度未传入 PID，在参数绑定处终止。重核 PID 启动后，第一次确认工具升级时 File.Replace 报 Unable to remove the file to be replaced。旧版哈希完好，无挂起弹窗，事后独占读取成功，未确定占用来源。仅关闭该测试窗口，没有重发。增加测试端替换前旧哈希与独占读取断言，换全新临时用户目录完整验证。未修改安装器或候选字节。此问题存在偶发风险，若再现应保留原文件、查占用并重新核验，不强制覆盖。
- 证据见 candidate22.log、candidate6.log、installer-failure.log、upgrade6.log、UpeLabA4*-tests.jsonl、*-player.json、*-files.txt、*-lock.json。升级测试使用相同版本号、不同哈希的两份 Windows 工具。

- Greeting 两端均回读 `Hello, Ada!`，导入示例已移除。两边 Play Mode 停止，原始未命名场景恢复、两个根对象且不脏、auto-tick 关闭，控制台零错误零警告，无测试窗口。两边正常退出，saved / discarded 为空。见 greeting10480.log、greeting188744.log、UpeLabA4*-quit.log。无本轮测试进程。原 PID 323164 未受操作。清理了 5 个本轮标记工程，含失败的临时安装目录，见 cleanup.log。主包六项原始文件哈希和 M5 归档逐文件验证通过。
- 将基线提交与 `source-overlay.zip` 一起交接，包含未提交源码、测试和文档。此压缩包放在证据根目录。历史测试记录和已验证的发布物均保留。

### 实施和复现

- `Tools/UnityDialog/native/Windows/Upe.cpp` 使用 SDK 的 COM 接口、WRL、RAII 和固定布局 C ABI。工作线程以 MTA 运行，初始化 COM 安全和本地 WMI 代理，查询实际命令行。快照按 UIA 返回顺序读取六类后代控件，先检查密码和只读属性，拒绝复杂选择器。所有权在同一线程作用域内归还。
- `src/Windows/Aot` 负责静态链接边界、Win32 文本、模态和动作复核。EditorProcess 保留同用户、会话、映像与 Editor 标记、导入进程排除、参数拆分、路径和启动时间检查。原 WPF 提供程序仍留在默认方案中。Cli 和 Core 仅共享必要的序列化与进程监督改动。Test-UpeHost 保留未传参时的原路径。
- 在仓库根目录使用 PowerShell 7。按[构建、基准及隔离发布命令](maintaining.md#optional-windows-native-aot-build)重建时须换新目录。基线 Debug 在更改源码前编译，保留整个输出目录。不同目录重建可能改变 EXE 哈希，不能以重建物代替已测文件。本轮命令摘录如下。

```powershell
$r = "$PWD/artifacts/windows-aot/w1219-21"
$old = "$r/base/unity-dialog.exe"
$legacy = "$r/base/olddebug/unity-dialog.exe"
./Tools/Test-UpeWindowsRead.ps1 -DebugExe "$r/rd4/publish/unity-dialog.exe" -LegacyDebug $legacy
./Tools/Test-UpeHost.ps1 -DebugExe "$r/d6/publish/unity-dialog.exe" -ReleaseExe "$r/f6/publish/unity-dialog.exe" -LegacyDebug $legacy
$exe = "$r/final/publish/unity-dialog.exe"
$src = "$r/stage2"
$out = "$src/dist/aot"
$archive = (Get-Item "$out/*.tgz").FullName
$zip = "$out/unity-dialog-win-x64.zip"
./Tools/Test-UpePackage.ps1 -WindowsAot -Package "$src/Packages/com.eriseven.unity-pipeline-extension" -Archive $archive -WindowsZip $zip
```

双版流程用 `New-UpeLab.ps1`，2022 加 `-BackportProject E:/source/unity-cli-test`。使用 `unity --non-interactive open $lab --editor-version $version --architecture x86_64` 启动交互式 Editor。每次按工程路径检查 editor status、scene list_open、console status、PID、版本、标记及包哈希。执行脚本保存在证据根目录 lab.ps1 和 greeting.ps1。以下命令中的 lab 和 PID 只可使用本轮新建的实验工程，恢复时先查状态和日志，已提交或结果不明的动作禁止重发。

```powershell
unity --json command test run --project-path $lab -- --mode editor --filter-type assembly --filter Upe.Tests
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
# 打开干净的实验 SampleScene，先测 ZIP，随后在临时安装目录内升级和复验
$exe = "$r/unzip/unity-dialog/unity-dialog.exe"
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeWindowsInstall.ps1 -Project $lab -PreviousTool $old -Exe $exe -TestInteraction
unity --json command build run --dry-run true --output-path Builds/Check/UpePlayer.exe --project-path $lab
unity --json command build run --confirm true --output-path Builds/Check/UpePlayer.exe --project-path $lab
unity --json command build status --id $buildId --project-path $lab
```

### 回退与待验

- 默认入口、原包、已验证 M5 文件均保留。若需回退，在下一次独立命令使用原版，或在隔离树不传 WindowsAot 重建。一次应答不能切换后端重试。候选与基线版本号相同，操作前按 SHA-256 辨认。
- 干净 Windows x64 **未执行**。请在无 SDK、无额外 .NET 或 VC 再发行包的全新系统，仅复制 EXE，核对哈希与系统导入，运行 doctor，在同用户同会话的真实 Editor 验证空闲 list 和只读弹窗。未改系统安全配置。
- Mac 实机 **未执行**。Windows 已交叉构建 osx-arm64 CLI，模拟 AX 测试 11/11，见 cross.log。包内 Mac 文件与新源码必须分别验证，见 [Mac 交接清单](windows-native-aot-mac-handoff.md)。新 Agent 会话自动选择技能未测。正式切换、版本变更、提交与分发均未执行。
