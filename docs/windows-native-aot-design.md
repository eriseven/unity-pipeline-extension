# Windows unity-dialog 体积优化设计

**评审稿 · 基线 `32eb77d` / `v0.4.0-preview.1` · 仅限 Windows x64**。本文描述待实现的方案。尚未构建 AOT 样机，体积和时延目标均待实测。验收基线见 [M5 记录](validation.md)，既有行为定义见[自动化设计第 4、5、7 节](unity-editor-automation-design.md)。

## 1. 决策和目标

建议先做一个独立的、只读的 Native AOT 原型。保留 C# CLI、进程监督、目标判定和应答策略。用 Windows SDK 的 COM 接口访问 UI Automation 和本地 WMI，经一个小型 C++ 静态库链接到最终 EXE。原型通过体积、依赖、兼容性和安全检查后再接入点击。实验期间不替换 UPM 内的文件，不改真实用户安装，不变更 macOS 构建或现有发布标签。

| 指标 | 已发布基线 | 建议验收条件 |
|---|---|---|
| Release EXE | 65,211,690 字节，62.19 MiB | ≤ 10 MiB，即至少减少约 84%。≤ 6 MiB 为探索目标 |
| 交付形式 | win-x64 单个 EXE | 仍为一个 EXE。无需额外安装 .NET、VC 运行库或配置 PATH。保留许可与校验文件 |
| 命令与 JSON | doctor、list、inspect、wait、answer，JSON v1 | 参数、退出码、字段、风险分类、`windows-uia` 和 `per-target` 语义一致 |
| 性能 | M5 功能记录，尚无统一延迟样本 | 同一台机器交替运行，记录首次启动和热态 p50/p95、峰值工作集。热态 doctor、空闲 list 的 p95 回退超过 10% 时须定位并复测 |
| 安全 | 30 秒令牌，进程互斥，单次登记，分发后只读观察 | 不降低识别、授权和不可重放要求。任何重复分发或错误目标都阻止切换 |

此前按已发布 EXE 的 400 个条目和同一构建的 deps.json 归类，.NET Core 约 26.28 MiB，Windows Desktop 约 25.98 MiB，宿主、元数据和其他开销约 9.59 MiB，三个自有程序集压缩后合计约 30 KiB。这些数字只解释现有成本，不能相减来预测 AOT 产物。当前脚本已启用单文件压缩。

## 2. 路线选择

| 方案 | 判断 |
|---|---|
| C# Native AOT + 原生 C++ 静态库 | **首选原型**。复用 SDK 头文件中完整的 COM 方法顺序、IID、VARIANT 和 BSTR 定义。代价是增加一段原生代码和跨语言边界测试 |
| C# Native AOT + 源生成 COM | 备选。可用 GeneratedComInterface / ComWrappers，须验证 UIA、WMI 大接口的方法顺序、继承、数组和资源所有权。若团队要求只维护 C#，先做同一只读用例的并行技术对比 |
| 直接对现有 WPF 项目启用 AOT | 不选。当前依赖托管 UIA、System.Management 和反射序列化，仅切换发布参数无法解决这些依赖 |
| 框架依赖发布 | 不满足脱离系统 .NET 安装的使用要求 |

依据见微软的 [Native AOT 部署要求](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)、[静态链接与 Direct P/Invoke](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/interop) 和 [COM 源生成器](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/comwrappers-source-generation)。

## 3. 模块与进程边界

```mermaid
flowchart TD
    CLI["同一 EXE · C# 父进程"] -->|启动 --worker 并限时等待| W["同一 EXE · C# 工作进程"]
    W --> T["EditorProcess · 目标交叉验证"]
    W --> C["Controller · 授权、互斥、令牌和观察"]
    C --> P["WindowsProvider · 对话框策略和复核"]
    T -->|进程记录| B["静态链接的原生库 · C ABI"]
    P -->|读取控件 / 已验证动作| B
    B --> UIA["Windows UI Automation COM"]
    B --> M["本地 WMI COM"]
    P --> Win["现有 Win32 窗口与文本检查"]
```

每条命令保留一个受控工作进程。父进程只解析参数、监督并转交结果。工作进程在无窗口的同一 MTA 线程完成 COM 初始化、枚举、分发和释放。显式处理 `CoInitializeEx` 的 S_OK、S_FALSE 和失败，成功初始化的调用与 `CoUninitialize` 成对。进程级 COM 安全在首次连接前初始化一次，WMI 代理使用当前用户身份，禁止提权或更改系统设置。doctor 不读取目标进程，也不把桌面可访问性误报为已授权。参考 [UIA 线程模型](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-threading) 和 [本地 WMI 查询](https://learn.microsoft.com/en-us/windows/win32/wmisdk/example--getting-wmi-data-from-the-local-computer)。

### 原生库的职责

建议放在 `Tools/UnityDialog/native/Windows/`。使用 Windows SDK 的 UIAutomationClient.h、Wbemidl.h 和 RAII，外部只暴露少量 `extern "C"` 函数。C# 用 `[LibraryImport("UpeWinNative")]` 声明入口，由发布项目在链接阶段解析。保留 C# 对目标和动作的最终决策权。

| 拟定接口 | 输入和输出 |
|---|---|
| QueryProcesses / ReadProcess | 仅按 PID 或 Unity.exe 查询本地进程，返回 PID、会话、映像路径、命令行等已有字段 |
| OpenDialog / ReadControl | 针对已筛选 HWND 打开临时快照，读取根节点、控件属性和 pattern 能力。快照句柄仅在当前工作线程内有效 |
| InvokeOnce | 接受刚复核的快照和控件索引，再核对 PID、名称、启用状态和 Invoke 能力。区分未调用、已进入调用和结果不确定 |
| ReleaseSnapshot / ReleaseProcesses | 由分配方释放全部 COM 引用、BSTR、VARIANT 和缓存。普通路径及失败路径均在 MTA 线程的 finally 中显式释放 |

跨边界使用固定宽度整数、指针宽度的 HWND、显式长度 UTF-16 和 HRESULT。字符串在快照有效期内复制到 C#。不跨边界抛出 C++ 异常，不返回可长期持有的裸 COM 接口，不在终结器线程承担正常 COM 释放。结构包含大小或版本，x64 双侧测试布局、空字符串、非 BMP 字符和长文本。任何截断或不完整读取都不能成为可写目标。

### 进程与对话框识别

原生 UIA 的调用顺序如下。每个 worker 创建一个 `IUIAutomation` 实例，轮询间只复用客户端，每轮重新获取元素。首版不注册事件，不缓存跨轮次的控件指针。

| 现有托管 API | 原生 COM 实现 |
|---|---|
| AutomationElement.FromHandle | `CoCreateInstance(CLSID_CUIAutomation, …)` 创建客户端，再用 `IUIAutomation::ElementFromHandle` 获取目标窗口 |
| OrCondition + FindAll | 用 `UIA_ControlTypePropertyId` 创建六种类型的或条件，仅在该窗口下调用 `FindAll(TreeScope_Descendants, …)`，按结果索引顺序读取 |
| WindowPattern / ValuePattern | 用 `GetCurrentPatternAs` 获取 `IUIAutomationWindowPattern` 和 `IUIAutomationValuePattern`。先检查密码属性及只读状态，再读取允许读取的文本 |
| InvokePattern.Invoke | 仅 A2 起编译动作入口。工作线程在最终复核后调用一次 `IUIAutomationInvokePattern::Invoke` |

1. **进程**。保留 `EditorProcess.cs` 的项目描述文件、路径规范化、CommandLineToArgvW、用户 SID、会话、实际映像、UnityEditor.CoreModule.dll、导入进程排除与启动时间复核。替换 ManagementObjectSearcher 为 IWbemLocator、IWbemServices 和有界的枚举调用。继续用 [Win32_Process](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-process) 获取启动参数。描述文件只作提示，缺失时仍验证实际 `-projectPath`。权限不足、PID 冲突、多个匹配均拒绝。绝不记录完整启动命令或 Pipeline 令牌。
2. **识别**。保留 EnumWindows 的顺序、可见性、PID、`#32770`、owner 被禁用或 WindowPattern.IsModal 等现有条件。从这个 HWND 获取 IUIAutomationElement，按现有 Button / Text / Edit / List / Tree / ComboBox 条件和顺序读取。保留 Win32 Static 与只读 Edit 文本、去重次序、窗口及按钮 HWND 身份、标题栏按钮排除与 128 个匹配控件上限。密码、可编辑文本、复杂选择器和上层未识别模态均禁止应答，不读取密码值。
3. **一致性**。首次比对使用同一个仍打开的只读弹窗，比较新旧返回中的身份、正文、按钮顺序、风险、可用性、遮挡状态和指纹。UIA 缺少某项属性、元素失效或超时必须与确实无窗口区分。动作后仅在一次完整枚举证明原窗口已关闭时返回成功。

## 4. 一次性应答与错误边界

沿用 `IDialogProvider`、`ValidatedAction` 和 `Controller` 的入口。原生层不接收“点击第一个同名按钮”之类的请求。

- 保留 30 秒有效期、进程开始时间与 PID 绑定、同名互斥锁、原有 `%LOCALAPPDATA%\Upe\used` 目录和 CreateNew 原子登记。旧版和新版必须竞争同一把锁和同一个令牌登记文件。非 normal 选项继续要求 `--allow-data-loss`。
- Press 时重新枚举并比较指纹，只接受唯一、顶层、启用、标签匹配的按钮。仅在确定未进入调用且明确无 Invoke 支持时，沿用同一窗口下、同 PID 的标准 Button 及现有 1200 ms BM_CLICK。查询 pattern 失败或超时不等于能力缺失。参考 [GetCurrentPatternAs](https://learn.microsoft.com/en-us/windows/win32/api/uiautomationclient/nf-uiautomationclient-iuiautomationelement-getcurrentpatternas) 与 [InvokePattern](https://learn.microsoft.com/en-us/windows/win32/api/uiautomationclient/nn-uiautomationclient-iuiautomationinvokepattern)。
- 进入 Invoke 或发送消息前设置分发状态。此后遇到超时、COM 错误或子进程丢失，一律禁止再次点击。沿用每 250 ms 只读检查、最多 5 秒及父进程 9 秒硬时限，wait 保留用户超时加 4 秒。只结束本次工作进程。
- 当前 Controller 对 Press 的大多数异常会进入事后观察。需要为明确的调用前失败单独传递已知未分发的错误，避免把预检失败后用户手动关窗算作工具成功。未经证实的失败保持 UNKNOWN_OUTCOME。只在完整观察发现新弹窗时报告 FOLLOWUP_DIALOG，不自动继续。

| 状态 | 对外行为 |
|---|---|
| 参数错误 | 退出 2，INVALID_ARGUMENT |
| 目标无效或动作前检查失败 | 退出 3，沿用 NOT_FOUND、STALE_TARGET、AMBIGUOUS_TARGET、BUSY、BUTTON_DISABLED 或 PRECHECK_FAILED |
| 未授权、无访问权 | 退出 4，区分 CONFIRMATION_REQUIRED 和 ACCESS_DENIED |
| 不支持的模态 | 退出 5，UNSUPPORTED |
| 等待超时、动作结果无法确认 | 退出 6，分别返回 WAIT_TIMEOUT、UNKNOWN_OUTCOME。后者不可重放 |
| 新弹窗、后端故障 | 分别退出 7 / FOLLOWUP_DIALOG、8 / BACKEND_ERROR。已进入分发时优先服从结果不确定规则 |

## 5. C# 与构建调整

| 位置 | 计划 |
|---|---|
| `src/Cli/Program.cs` | 保留 System.CommandLine，单独测量贡献。将 Emit(object) 和匿名响应改成显式 DTO 与 JsonTypeInfo，保持 Web camelCase、null、错误码和 JSON v1。版本取自统一构建属性，并与 PE 产品版本、doctor 和 UPM 核对 |
| `src/Core/Controller.cs` | Claims 和 Fingerprint 输入使用独立源生成上下文。指纹 DTO 按 Identity、Owner、Title、Message、Buttons 排列，前两个字段仅在对外 JSON 隐藏。内部沿用现有大小写、UTF-8 编码和转义规则。保留 SHA-256 和原有 token 格式。固定时钟下做逐字节对照 |
| `src/Windows`、`src/Cli/Platform.cs` | 实验后端编译时排除 UseWPF、System.Windows.Automation、System.Management 和直接引用的异常类型。保留原有 Win32 帮助函数，逐个验证字符串缓冲区、委托回调和句柄封送 |
| `src/Cli/Cli.csproj` | 仅给 win-x64 实验发布开启 AOT，隔离 obj、bin 和发布目录。同一项目保留现有默认发布路径。Mac 和 Unity 进程不加载 Windows 原生库 |
| `Tools/Update-UpeDialog.ps1`、`Test-UpePackage.ps1` | 通过验收后才增加 AOT 发布分支。原有单文件发布检查继续服务旧版。AOT 单独校验产物、依赖、许可和版本，保留 ZIP、tgz 白名单及文件哈希 |

参考 [System.Text.Json 源生成](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation) 和 [Native AOT 体积优化](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/optimizing)。拟议配置片段如下，尚不能直接在现有工程执行。

```xml
<PropertyGroup Condition="'$(UpeWindowsAot)' == 'true' And '$(RuntimeIdentifier)' == 'win-x64'">
  <PublishAot>true</PublishAot>
  <OptimizationPreference>Size</OptimizationPreference>
  <JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>
</PropertyGroup>
<ItemGroup Condition="'$(UpeWindowsAot)' == 'true' And '$(RuntimeIdentifier)' == 'win-x64'">
  <DirectPInvoke Include="UpeWinNative" />
  <NativeLibrary Include="$(UpeWinNativeLib)" />
</ItemGroup>
```

- 构建机现有 .NET SDK 10.0.405、Visual Studio C++ 工具及 Windows SDK 10.0.26100.0。PoC 先还原匹配 SDK 的 ILCompiler，验证工具链和系统库链接。用 MSVC 生成 x64 静态库，按实际引用链接 ole32、oleaut32、wbemuuid 等。检查最终 PE 导入表和全新 Windows x64 环境，确认无旁加载的自制 DLL、额外 CRT 安装或 .NET 依赖。
- 实验输出只写 `artifacts/windows-aot/<run>/`。AOT 分支不用旧单文件压缩与自解压参数。PDB、映射和诊断单独归档。禁止全局关闭裁剪或 AOT 警告。保留中文、路径、区域性和错误输出，体积优化开关逐项测量。
- 现有脚本依赖 runtimeconfig.includedFrameworks、Desktop 声明和 apphost 产品版本资源。新分支从实际还原与链接输入收集运行时、AOT 及第三方许可。使用可验证的构建类型和对应许可清单，不能因缺失 Desktop 声明就推断为 AOT。若 PE 资源不兼容，先修复版本写入或读取，再开放打包。Mac 端也需离线核对 Windows PE。
- 选择 C++ 静态库后，普通 JIT 测试不能直接加载 .lib。宿主验收脚本应能显式接收同源的 Debug AOT 测试 EXE 和 Release AOT EXE。仅测试版允许通过显式 PID 操作限时宿主。Release 必须实测拒绝该宿主。

## 6. 验收与停止条件

| 阶段 | 产出与检查 | 继续条件 |
|---|---|---|
| A0 体积可行性 | 在隔离目录依次构建最小 AOT、含 CLI/JSON/父子进程、再含 UIA/WMI 的只读版本。记录原始 EXE 字节、压缩后大小、依赖和时延。分别测试默认与 Size | 实际运行 doctor、list、inspect、wait。若只读版本已超 10 MiB，先做体积归因，再决定是否投入写操作 |
| A1 只读等价 | 两个进程、同名窗口、空闲、遮挡、权限拒绝、复杂输入、中文、无描述文件、路径含空格与单引号。对照旧实现。单个 worker 内连续 100 轮读取，检查 COM、BSTR、进程句柄和工作集 | 所有必测场景一致，敏感值零泄露，失败不伪装为空，资源归还，零按钮调用 |
| A2 应答等价 | 先在限时宿主做 D05–D07。补充调用前拒绝、调用超时后禁止 BM_CLICK、跨版本令牌、并发和重放、权限丢失及错误后关窗。对比测试使用独立的一次性夹具 | 已知拒绝零分发，允许的一次动作最多分发一次，Release 拒绝宿主，v1 契约全部通过 |
| A3 实机候选 | 保留并重跑既有 11 个 Core 用例、9 个契约样例及新增测试。真实 EXE 运行 doctor 100 次，list 热态至少 30 次，记录机器与噪声。在 Unity 2022.3.62f3 和 6000.6.9f1 上复测[五个原生应答分支和 D04、D08](windows-release-acceptance.md) | 含完整应答功能的 Release EXE ≤ 10 MiB，依赖、时延和安全条件同时满足。仅实验目录中的 EXE 可参与本阶段 |
| A4 发布接入 | 在独立工作树按新候选构建 ZIP、tgz。两版 Windows 用同一份新 tgz 回归 EditMode、Editor、Extended、安装升级、Skill、独立版与安装版交互、Player 隔离及现场恢复 | Mac 校验同一份新 tgz、PE、权限、签名和安装。若 CLI / Core 共享代码变更，重跑 Mac 单元、契约和受影响的实机用例，不能沿用旧 M5 哈希代替 |

**回退**　A0–A3 默认仍发布既有方案。任何阶段不通过，都保留失败样本和尺寸报告，停止切换。A4 若失败，停止分发新候选，保留上一份已验证的 ZIP、tgz 及其校验清单。禁止在一次应答中自动切换新旧后端重试。用户已安装文件仅通过显式确认替换。

**本次待评审的决定**　是否接受少量 C++ 静态库维护成本，是否采用 10 MiB 作为目标上限，以及是否先批准 A0–A1 只读原型。首次评审依据应包含四条真实只读命令的输出、大小分解、导入表、基准采样及兼容性差异。
