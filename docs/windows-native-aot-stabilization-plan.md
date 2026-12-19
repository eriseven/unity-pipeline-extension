# unity-dialog Native AOT 第二阶段开发任务书

目标是解决两个已知问题，验证 Windows 候选的稳定性，冻结一份可移交的候选包。**Windows 会话执行 B0–B5 后结束。** Mac 实机工作排在最后的 M1–M2，留给独立会话。请实际修改、构建、测试、修复和记录结果，通过一项就继续下一项。

## 范围与起点

- 工作目录 `E:\source\unity-pipeline-extension`。开发基线为本地提交 `0b4c8e3241b06f3296e043c8d23acba217bf66c6`。先查实际 HEAD、工作树和本地指引，保留已有改动。阅读[上轮实测](windows-native-aot-results.md)、[设计](windows-native-aot-design.md)、[构建与隔离打包说明](maintaining.md#optional-windows-native-aot-build)和[发布验收标准](windows-release-acceptance.md)。
- 上轮 AOT 产物位于 `artifacts/windows-aot/w1219-21/`，完整 EXE 为 3,832,832 字节，哈希前缀 `F5E4D62C`。原版 EXE 为 65,211,690 字节，哈希前缀 `21FD6F1C`。按实测报告的完整 SHA-256 核对，保留两者。上轮源码已提交，无需将旧 source-overlay.zip 覆盖到本轮源码。
- 延续可选 `-WindowsAot`，不改变默认后端、包版本、主工作区包内预编译文件或用户安装。本轮仅作本地验证，禁止分发同版本候选。不再追求更小体积，不扩展架构或重写 UIA。除非本次会话另有明确授权，不提交、推送、打标签或发布。
- 仅在带 `Library/UpeTestLab` 标记的独立实验工程内操作 Unity。用已核验的 tgz 建工程，避免直接链接主工作区包引起 .meta 变化。测试安装位置重定向到每轮独立临时目录。避免接触用户工程、实际技能目录、系统安全设置和 PATH。每次交互前核对工程、PID、启动时间和目标弹窗。只关闭本轮创建且可确认归属的进程。

## Windows 工作顺序

### B0　核对基线并建立可恢复记录

1. 新建 `artifacts/windows-aot-b/<run-id>/`，记录工具链、输入哈希、两版 Editor 可用性和初始 Git 状态。不要复用或清理上轮输出。续跑时优先查看 `artifacts/windows-aot-b/current.md`，核对文件、进程和已完成证据后再执行。
2. 先运行下面的基线检查。旧版互操作夹具优先用 A 阶段保留的 `base/olddebug`，缺失时从 `32eb77d` 的独立源码构建。不得把新源码的 Debug 当成上轮原版。

```powershell
git status --short --branch
git rev-parse HEAD
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpePackage.ps1
```

基线预期为 Core 14 项、契约 9 个样例、原包校验通过。若工具缺失或有既有失败，保留日志并区分影响范围。缺少第二台 Windows 或 Mac 不阻断本机开发。

### B1　让按钮的显示状态与应答条件一致

**问题**　`Tools/UnityDialog/src/Windows/Aot/WindowsProvider.cs` 的 Read 可将无 HWND 或非子控件标成 enabled。原生 `Tools/UnityDialog/native/Windows/Upe.cpp` 的 InvokeOnce 要求有效、可见、启用、同 PID 的子窗口。当前仅在代码审查发现差异，尚无这类真实 Unity 误操作记录。

1. 先增加能暴露差异的回归用例。优先复用现有 Debug 限时宿主。原生 UIA 难以稳定构造时，用确定性的判定函数测试和受控的 Debug 注入覆盖，记录模拟范围。不得把注入入口带入 Release。
2. 保持当前仅支持标准消息框的范围。对不具备有效子 HWND 的按钮采用保守策略，显示为不可用或拒绝整个不支持的窗口。可识别时优先保留按钮顺序和 ID。共享读写两处的基本资格判断，在实际调用前重新查证，不能用缓存结果替代。不要为支持无 HWND 控件放宽 Invoke 或 BM_CLICK 的条件。
3. 正例覆盖有效子按钮和正常 Invoke。负例覆盖零句柄、非子窗口、异 PID、禁用、隐藏、枚举后失效及 Invoke 结果未知。断言列表状态、退出码、dispatched、verified 和宿主实际调用次数。资格不符时零分发，已进入调用后禁止回退和重放。旧 token 遇到资格变化须安全失效。
4. 构建同源 Debug / Release AOT，跑 `Test-UpeWindowsRead.ps1`、`Test-UpeHost.ps1`、新测试、Core 和契约。原有标准弹窗保持新旧双向兼容。故障夹具中预期的收紧单独断言，不得跳过旧回归或修改 JSON v1。

**通过条件**　新增用例证明原差异并验证修复，正常按钮可响应，不合格按钮零调用，D05–D07、重复请求、超时和 Release 拒绝测试宿主全部通过。出现错点、重复动作或错误成功时，立即暂停真实交互。

### B2　复查 Windows 安装升级失败

**问题**　上一轮 Unity 6 的 `File.Replace` 曾报 `Unable to remove the file to be replaced`。旧文件未损坏，换新夹具后通过。现有 `Tools/Test-UpeWindowsInstall.ps1` 做了独占读取预检，不能证明替换始终成功。先查上轮 `installer-failure.log`、`upgrade6.log` 和包内 `Editor/Core/DialogInstaller.cs`。

1. 建立可复用的升级测试。每轮从可信原版 EXE 开始，核对哈希，运行旧版 doctor 并确认退出，触发安装器真实替换路径。采集时间、异常类型、HResult、旧文件与目标文件哈希、安装器状态、临时文件及恢复结果。至少一组正常路径不加独占预检或人为等待，避免掩盖时序问题。
2. 增加确定性负例。在隔离目录内，分别持有允许读取但不允许删除的文件句柄、在确认后改变目标内容、取消替换。验证未覆盖旧文件或本地修改、没有伪报成功、临时文件清理。释放锁后用新请求和新的明确确认验证可恢复。禁止重发原弹窗动作。
3. 若可以复现，先定位失败点并补测试，再做最小修复。不得先删旧文件、无条件覆盖或吞掉异常。若需要处理短暂占用，只允许在识别出可恢复错误、再次核对旧哈希和原授权仍有效时做有界文件操作。不得阻塞 Unity 主线程长时间等待。修改共享安装器时保留 Mac 权限和签名处理。
4. 若正常路径未复现，保留诊断和负例，不根据猜测更改安装算法。报告应写明“历史根因未确认，本轮未复现”。若偶发失败再次出现，保留该轮证据和分母，不得只展示最新成功轮次。

**通过条件**　负例均失败安全，解锁后新确认可正常升级。最终候选的正常重复升级次数在 B3 统一统计，不在此重复跑整套矩阵。

### B3　固定 Windows 候选并完成双版本回归

- 按维护指南在独立源码副本中纳入本轮差异，构建 Full Release，使用 `Publish-Upe.ps1 -WindowsAot -AotBuild` 复用已测字节。核对 `Test-UpePackage.ps1 -WindowsAot` 和 `Test-UpeAotPackage.ps1` 正负例、许可、版本、系统导入、Mac 工具哈希和 0755 权限。EXE ≤ 10,485,760 字节。从 ZIP 和 tgz 分别提取 Windows EXE，连同安装后的 EXE 一起核对，三者 SHA-256 均须与实测 EXE 相同。最后确认默认构建及原包仍通过。
- 使用同一份 tgz 新建两版实验工程。2022.3.62f3 使用 `-BackportProject E:\source\unity-cli-test`，6000.6.9f1 使用官方 Pipeline 1.1.0。主工程和移植工程仅作来源。监测每轮原场景、auto-tick 和控制台，结束后恢复。

| 最终候选必测项 | 2022.3.62f3 | 6000.6.9f1 |
|---|---|---|
| 正常升级，每次独立目录，记录每次首次结果 | 连续 3/3 | 连续 5/5 |
| EditMode、Editor、Extended | 原 18 项及新增用例、两脚本通过 | 同左 |
| ZIP 和隔离安装版 | 各 5 个应答分支及 D04、D08 | 同左 |
| 安装全流程 | 安装、取消、替换、技能、卸载、Player 隔离 | 同左 |

每版全流程中的成功升级可计入正常轮次。余下轮次只测升级与旧文件保护，避免重复完整交互和 Player 构建。正常轮次一旦失败则此批未通过，先调查并按修复预算处理。没有实质变化不得反复重开批次。自动选择技能若缺少独立 Agent 环境，单列待验，不与安装技能混为一项。

用 `Tools/Measure-UpeWindows.ps1` 在同一空闲目标对照原版，每版 doctor 100 次、list 30 次。报告与原版和 A 阶段的差异。相对同机原版热态 p95 回退超过 10% 时再测一组，持续超限标记未通过。通过后冻结并保留唯一候选，后续只复制，不重新打包。

### B4　干净 Windows x64 验证

如有可用的干净虚拟机或第二台实机，先核对环境和哈希，仅复制最终 EXE，在无额外 .NET SDK、桌面运行时或 VC 再发行包环境下验证启动、doctor、进程查询及拒绝非目标。再在具备交互式 Editor 的独立环境验证空闲 list 和只读弹窗，记录 Unity 安装带入的依赖。区分两项证据。

没有相应环境时标记 BLOCKED，输出最小复制清单、命令、预期返回和回传模板，继续 B5。不要为制造干净环境卸载开发机组件或修改系统策略。隐藏 PATH、DOTNET_ROOT 或仅看导入表不能替代实测。

### B5　交付与 Windows 会话终点

1. 写入 `docs/windows-native-aot-stabilization-results.md`。列出源码版本、未提交差异、每项 PASS / FAIL / BLOCKED / 未执行、异常与全部重试、每版首次成功率、产物绝对路径、完整 SHA-256、性能、现场恢复、风险和回退。保留原始 A 阶段证据。
2. B1–B3 通过后生成一份本地交接目录，放入同一 tgz、Windows ZIP、SHA256SUMS、源码基线标识、可复现本轮源码的差异及新增文件、校验清单和跨机说明。若本地提交尚未推送，提供可离线还原到指定提交的 Git bundle 或等效的完整源码快照。实测在新目录可恢复，不能假定对方已有本地提交。不得携带敏感数据、个人配置或完整实验日志。
3. 编写本轮独立的 Mac 清单和启动提示词，写明每个文件的来源、Mac 落点、校验值与命令。推荐 `~/upe-aot-b-input/` 存原始输入，`~/upe-aot-b-lab/` 作新源码副本。上轮[Mac 说明](windows-native-aot-mac-handoff.md)仅作流程参考，禁止沿用旧哈希、旧源码覆盖包或旧测试结论。
4. 明确回答 Windows 本机是否通过、干净 Windows 是否验证、是否可以移交 Mac、是否可正式发布。B4 缺环境时可移交已通过 B1–B3 的候选，但保留发布阻塞。若前置失败，只交付诊断材料，不把失败产物列为通过候选。**到此结束 Windows 会话，不等待 Mac。**

## 收敛、恢复与回退

- 维护 `artifacts/windows-aot-b/current.md`。每阶段和长测试前后记录活动目录、输入哈希、命令、预期与实际、证据位置、已尝试方案、恢复现场和下一步。日志脱敏。中断后先确认状态，未知结果的操作不重发。每条长命令有超时，定位超时进程时只处理本轮可确认的子进程。
- 同一根因最多两轮有新证据的修复与复测。B3 最多初始候选加两次因实质修复产生的候选。重复失败时停止依赖该结果的步骤，继续独立工作，给出最小复现和续跑指令。不得放宽通过标准或靠多次重试筛选成功。
- 改动 EXE 后重跑相关宿主、性能、安装和双版本交互。改动包内文件后重新冻结归档并重跑双版包级验证。仅改外部文档或诊断报告无需重建。出现阻塞时保留原版作为默认工具，禁止在同一应答中切换新旧工具补发。

## 最后阶段，仅在 Mac 新会话执行

**M1　同一候选包。** B5 交接就绪后，在 Apple Silicon 核对源码、输入哈希、PE 离线校验、Mac 工具权限与签名。使用 Windows 冻结的原始 tgz 完成安装升级、授权、EditMode、Editor、Extended、五个原生分支、D04、D08 和清理。没有辅助功能权限时记录并停止依赖授权的操作。

**M2　新源码。** 单独构建 Mac 解决方案，验证共享 CLI、Core、安装器的实际变动，重跑单元、契约、AX 只读、D05–D07 和受影响的实机用例。原 tgz 内 Mac 工具与新源码构建的工具分别报告。不得用重新打包的 tgz 替代 M1。

正式切换 Windows 默认后端、选定新版本、重建双平台发布包和最终双端发布验收属于后续发布任务。B 或 M 任一阶段均不自动对外发布。
