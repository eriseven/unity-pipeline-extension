# Unity Editor 窗口与弹窗自动化设计

> **状态**　v1 · Windows A–C 已验收 · macOS arm64 M0–M4 本机验收通过，M5 发行验收待完成 · 2026-12-19
>
> **阶段 D 基线**　Unity 6000.6.9f1 arm64 · Unity CLI 1.4.0 · com.unity.pipeline 1.1.0
>
> **0.3.0 已交付**　仅在 Editor 加载的 UPM 包和独立运行的 Windows x64 CLI。安装与复验见 [使用说明](../README.md)，验收证据见 [验证记录](validation.md)。

**开发入口**　本轮按 [macOS arm64 开发计划](macos-arm64-plan.md) 和[验证记录](validation.md)继续。编写 Editor 命令看第 3 节，开发原生 CLI 看第 4 节。两端均遵循第 5 节的重试规则，按第 7 节验收。依次完成 A 同名窗口操作、B Windows 原生弹窗、C Windows 交付、D macOS 开发与验收。第 6 节定义交付门槛，未验证的环境见第 7.3 节。

## 1. 目标与边界

让 Agent 在指定 Unity 实例中找到窗口、读取控件、执行一次操作并验证结果。阶段 B 的端到端用例是打开测试插件，修改一个字段，执行按钮，按明确选择处理随后出现的保存提示，最后核对场景状态。

| 对象 | 检测与读取 | 操作路径 | 明确限制 |
|---|---|---|---|
| 内置或插件普通窗口 | 枚举 `EditorWindow`，获取标题、类型、停靠和焦点 | 官方菜单、窗口命令、插件公开 API | 同名窗口不能按标题直接写入 |
| UI Toolkit | 遍历已挂载的 `rootVisualElement` | 按元素类型设置值或分发事件 | 虚拟列表仅报告已实例化的行 |
| IMGUI | 识别容器，按需获取窗口截图 | 插件适配器，或显式指定的窗口局部事件 | 不承诺从 `OnGUI()` 还原控件树 |
| 原生消息框 | 官方弹窗接口或 OS 辅助功能树 | 官方应答命令、Windows UIA、macOS AX | 仅操作明确识别的按钮 |
| `ShowModal` / `ShowModalUtility` | 6.7+ 可收到受支持的模态事件 | 优先在打开前改用插件业务 API | 通用应答不覆盖托管自绘窗口 |
| 系统文件选择器、权限及账号窗口 | 可报告未知阻塞 | 转人工 | v1 不自动处理 |

**设计约束**　不修改官方包缓存、不注入 Unity 进程、不添加常驻 HTTP 服务。正常路径不需要桌面截图识别、系统鼠标、键盘或 Computer Use。窗口截图仅用于诊断和显式 IMGUI 定位。

## 2. 模块与部署

```mermaid
flowchart TB
    A["Agent / CI"] --> R{"选择执行路径"}
    R --> U["unity CLI"]
    R --> D["unity-dialog 独立进程"]
    subgraph Editor["Unity Editor 进程"]
        P["官方 Pipeline"] --> B["内置命令"]
        P --> C["upe.window / upe.ui / upe.imgui"]
        C --> W["窗口目录"]
        W --> T["UI Toolkit 适配器"]
        W --> I["IMGUI 适配器"]
        W --> X["插件公开 API"]
    end
    U --> P
    U --> E["受支持的 Editor 原生应答端点"]
    D --> G["实例校验与弹窗匹配"]
    G --> N["Windows · Win32 + UIA"]
    G -.-> M["阶段 D · macOS Accessibility"]
    N --> O["原生窗口及按钮"]
    M --> O
```

- **Agent** 保存目标实例、操作意图及完成条件。每次写操作只选一个执行端。用户授权由调用方管理。
- **UPM 包** 复用 Pipeline 注册、调度和序列化。窗口、控件及 Unity 对象访问全部在 Editor 主线程执行。
- **原生 CLI** 独立于 Pipeline 工作，适用于主线程被模态循环阻塞的情况。命令按需启动，执行后退出。无需在 Unity 中常驻额外线程。
- **共享契约** 用 JSON Schema 和样例固定字段语义。Unity 与 .NET 10 分开编译，避免把桌面 UI 依赖带入 Unity 或 Player。

### 2.1 目录

```text
Packages/com.eriseven.unity-pipeline-extension/
  package.json
  README.md, README.zh-CN.md   英文和简体中文安装说明
  CHANGELOG.md, LICENSE.md    变更记录和 MIT 许可证
  Editor/Core/                 窗口、控件、选择器、动作、验证
  Editor/Commands/             Pipeline 命令与参数映射
  Tests/Editor/                编辑器测试，Probes/ 保存测试窗口与命令
  Samples~/GreetingWindow/     可选导入的示例窗口
  Documentation~/              随包提供的离线手册
  Tools~/win-x64/              单文件 unity-dialog.exe、SHA-256 和运行时许可说明
  Tools~/osx-arm64/            阶段 D 预览版 unity-dialog、SHA-256 和运行时许可说明
  Skills~/unity-dialog/        共用技能和分平台调用说明
Tools/UnityDialog/
  UnityDialog.slnx
  src/Core/                    目标解析、快照、结果与风险判断
  src/Cli/                     参数、JSON、子进程超时控制
  src/Windows/                 Win32 枚举、UIA、标准按钮备用路径
  src/MacOS/                   AX、CoreFoundation 和权限检查
  tests/                       单元测试与平台原生测试宿主
contracts/v1/                  JSON Schema、成功与失败样例
docs/                          设计、支持矩阵、实机验证记录
```

0.2.0 起统一使用包名 `com.eriseven.unity-pipeline-extension`，迁移和安装步骤见[中文说明](../README.zh-CN.md)。Core 与 Commands 分设 Editor-only asmdef。Commands 引用 Core、`Unity.Pipeline.Attributes`、`Unity.Pipeline`，使用官方 Editor 辅助类时再引用 `Unity.Pipeline.Editor`。用 `versionDefines` 检查 `com.unity.pipeline` 最低版本 1.1.0，配合 `defineConstraints` 跳过缺少依赖的 Commands 和 Tests 程序集。

### 2.2 能力探测与路由

```mermaid
flowchart TD
    A["绑定项目与 Editor 实例"] --> B{"已有明确的业务 API 或官方命令？"}
    B -->|有且可执行| C["使用已知 API 或官方命令"]
    B -->|无或受阻| D{"目标类型"}
    D -->|普通窗口| E{"可访问主线程？"}
    E -->|是| F["枚举窗口并检查 UI 类型"]
    F --> G["UI Toolkit / IMGUI / 专用适配器"]
    E -->|否| H["只读检查阻塞原因"]
    D -->|原生消息框| I{"当前实例提供应答能力？"}
    I -->|是| J["按官方返回的 ID 和标签应答"]
    I -->|否| K["unity-dialog 检查 OS 控件"]
    D -->|托管模态或未知| H
    H --> L{"已确认原生消息框？"}
    L -->|是| I
    L -->|否| M["报告阻塞，交由人工或专用适配器"]
```

| 已有能力 | 用法与判据 |
|---|---|
| 菜单 | `unity command editor invoke_menu` 列举菜单，指定 `--path` 后执行。执行前明确菜单可能引起的写入或弹窗 |
| 窗口截图 | `unity command capture editor_window --window Inspector`。按标题或类型定位，可能临时切换标签。重名时不把截图当作写入依据 |
| 控件截图 | 6.7+ 且命令存在时使用 `capture editor_element --window ... --selector ...`。仅提供截图 |
| 弹窗状态 | 6.7+ 对已覆盖弹窗可通过 Pipeline 的 `GET /api/dialog`、`/api/status` 读取。托管窗口可能没有按钮列表 |
| 官方应答 | Unity 7.0 的支持实例可用 `unity command editor dialog` 和 `unity command editor dialog answer <id> <label>`。其他包命令仅在该实例实际列出时启用 |
| 本仓库 6.6 | 前次实测保存、重载提示显示期间，`/api/dialog` 仍为空、`/api/status` 仍为 `ready`。必须保留独立 OS 路径 |

探测顺序为实例标识、连接状态、命令清单、目标自身能力。缓存仅在本次 Editor 会话有效。区分 `available`、`unsupported`、`unknown`。连接失败只表示未知。若写请求已发出，即使请求超时，也不得切换执行端再次提交。

## 3. Editor 扩展

### 3.1 命令注册

使用 `[CliGroupCommand]` 标记静态方法，参数使用 `[CliArg]`。固定分组和命令名称，防止重构改变协议。下例展示声明方式，`WindowCatalog` 位于 Editor/Core。

```csharp
using Unity.Pipeline.Commands;

static class WindowCommands
{
    [CliGroupCommand("upe.window", "List loaded editor windows.",
        Name = "list", MainThreadRequired = true, Effect = CommandEffect.ReadOnly)]
    internal static ExitCode List(CommandContext cmd)
    {
        cmd.Result.Write(WindowCatalog.Snapshot());
        return ExitCode.Success;
    }
}
```

每个命令只写一次结果快照，列表也保留会话标识与采样时间。诊断写 `cmd.Log`。查询标记为 `ReadOnly`，可能触发任意插件回调的操作按 `Destructive` 声明。禁止把传入的文本拼成 C# 脚本执行。

### 3.2 Editor 命令

以下均以 `unity --json command` 为前缀，在工程根目录执行。跨目录时显式传 `--project-path`。表中省略通用参数。

| 命令 | 必要输入 | 输出或完成条件 |
|---|---|---|
| `upe.window list` | 无 | 会话、窗口 ID、完整类型、标题、焦点、停靠、面板挂载状态 |
| `upe.window inspect` | `--window-id` | 窗口位置、内容区、缩放、UI 类型和可用动作 |
| `upe.window focus` | `--window-id` | 核对 `EditorWindow.focusedWindow` |
| `upe.window close` | `--window-id` | v1 仅允许关闭无未保存内容的测试或已适配窗口，随后复查窗口列表 |
| `upe.ui tree` | `--window-id`，可选 `--root-id` | 控件树、元素属性、截断标志 |
| `upe.ui query` | `--window-id --selector` | 全部匹配项、元素 ID、可执行动作 |
| `upe.ui set` | `--window-id --element-id --value` | 校验目标类型，设置值，回读实际值 |
| `upe.ui click` | `--window-id --element-id` | 仅分发一次，后续单独查询业务结果 |
| `upe.ui select` | `--window-id --element-id --option` | 选项唯一存在，回读选中值 |
| `upe.ui scroll` | `--window-id --element-id --y` | 回读滚动偏移，废弃旧的虚拟行标识 |
| `upe.imgui snapshot` | `--window-id` | 生成有时限的布局快照，记录点尺寸、截图尺寸和内容区位置 |
| `upe.imgui click` | `--window-id --frame-id --x --y` | 限定已适配的窗口及有效布局，返回分发状态 |

所有读取结果包含 `schemaVersion`、`session`、`sampledAtUtc` 和 `status`。窗口列表使用 `windows[]`，每项含 `windowId/type/title/focused/docked/attached`。查询使用 `matches[]`，树使用 `nodes[]` 和 `parentId` 表达层级。空集合返回 `[]`。下例为 CLI 格式化后的单次查询结果。

```json
{
  "schemaVersion": 1,
  "session": "s_14",
  "sampledAtUtc": "2026-12-17T02:00:00Z",
  "status": "ok",
  "windowId": "w_07",
  "truncated": false,
  "matches": [{
    "elementId": "e_19",
    "type": "Button",
    "name": "apply",
    "text": "Apply",
    "enabled": true,
    "visible": true,
    "actions": ["click"]
  }]
}
```

### 3.3 窗口与控件识别

```mermaid
flowchart LR
    A["枚举 EditorWindow"] --> B["核对会话、类型与实例"]
    B --> C{"面板已挂载？"}
    C -->|否| D["报告 detached，禁止写入"]
    C -->|是| E["遍历 rootVisualElement"]
    E --> F["可识别的 VisualElement"]
    E --> G["IMGUIContainer 边界"]
    F --> H["导出属性与允许动作"]
    G --> I["仅导出容器及范围"]
```

1. 调用 `Resources.FindObjectsOfTypeAll<EditorWindow>()`。过滤失效引用，标注未挂载、后台标签与当前焦点。不要用 `GetWindow<T>()` 探测，避免意外创建窗口。
2. `windowId` 绑定进程、域会话、实例 ID 和类型。域重载时重置会话。窗口标题可变，只用于展示与查询。
3. 使用 `rootVisualElement` 按层级遍历。导出 `elementId/type/name/classes/text/value/enabled/visible/bounds/actions`。不读取密码字段值。默认深度 12、最多 500 个节点，截断返回 `truncated=true`，允许从指定元素继续。
4. v1 选择器仅支持 `#name`、`.class`、类型名、空格后代和 `>` 直接子级。不支持的语法返回 `INVALID_SELECTOR`。多结果查询合法，写操作只接受唯一元素 ID。
5. 元素 ID 绑定窗口和快照，使用弱引用保存对象，默认 30 秒过期。执行前复查面板、父链、控件类型、绑定数据、可见性和启用状态。缺乏稳定数据键的虚拟行不支持写入。
6. 混合界面逐节点判断。在 `IMGUIContainer` 停止结构遍历，保留相邻的 UI Toolkit 节点。

### 3.4 动作适配

| 类型 | 执行策略 | 验证 |
|---|---|---|
| TextField、Toggle | 转换为目标类型并设置 `value`，保留正常变更回调。延迟提交字段单独适配 | 回读值，并检查绑定对象是否更新 |
| DropdownField | 从实际选项中匹配唯一值 | 回读值及索引 |
| Button | 优先插件公开操作，其次使用经测试的 UI Toolkit 事件序列 | 测试计数器恰好增加 1，业务状态满足预期 |
| ScrollView | 设置允许范围内的滚动偏移 | 下一次布局完成后再次查询 |
| IMGUI | 优先适配插件 API。无适配器时，仅在确认窗口和坐标后用 `SendEvent` 发送按下、抬起 | 核对插件状态或可观察结果 |

**按钮验证先于实现推广。** 以现有窗口上真实的 `Button.clicked` 回调为验收依据。已安装 UI Test Framework 时，可在隔离测试程序集里用 `simulate.Click` 对照。生产实现需单独验证现有面板上的事件分发。不要假设单发 `ClickEvent` 必然触发 `Button.clicked`。不可验证的控件返回 `UNSUPPORTED`。

**IMGUI 坐标约定。** 增加 `upe.imgui snapshot --window-id`，返回 `frameId`、内容区点尺寸、原始图像像素尺寸和缩放信息。输入坐标以内容区左上角为原点，单位为 Unity GUI 点。换算时先去除裁剪偏移，再按各轴内容尺寸比例换算。拒绝旧布局、未知缩放、越界点及无法确认身份的截图。布局可变且无验证方法的插件只开放观察能力。

## 4. 独立原生弹窗 CLI

### 4.1 进程模型

采用 C#、.NET 10、System.CommandLine、System.Text.Json。0.3.0 起发布 `win-x64` 自包含单文件，UPM 包内置同一份 EXE，Windows 编辑器菜单按用户选择复制到本地用户目录。Windows UIA 在独立进程中运行。阶段 D 仅新增 `osx-arm64` 发布目标，macOS 相关设计均指 Apple Silicon 原生运行环境。

```mermaid
flowchart TB
    CLI["unity-dialog"] --> P["解析路径或 PID"]
    P --> S["校验进程身份和权限"]
    S --> Q{"平台"}
    Q -->|Windows| W["Win32 枚举归属窗口"]
    W --> U["UIA 读取控件"]
    U --> V{"支持 Invoke？"}
    V -->|是| A["InvokePattern.Invoke"]
    V -->|明确不支持| B["已验证标准按钮才用 BM_CLICK"]
    Q -->|阶段 D · macOS| M["按 PID 获取 AX 应用"]
    M --> N["遍历 AXWindow 与 AXSheet"]
    N --> X["检查 AXPress 并执行"]
    A --> F["重新枚举并核对结果"]
    B --> F
    X --> F
```

图中写入路径仅供 `answer` 使用。查询在读取控件后返回。Windows 版由 `EditorProcess.Resolve` 检查身份和访问权限，`Controller` 使用 `Inspect` 采样和复查，只有 `Press` 可以写入。

```csharp
public interface IDialogProvider
{
    Dialog[] Inspect(Target target);
    void Press(ValidatedAction action);
}
```

`ValidatedAction` 仅允许由校验器创建。平台层不得根据标题自行选择第一个窗口。耗时的 UIA / AX 操作在同一工具的受控子进程中执行，父进程施加总时限。超时只终止本次工作进程，绝不终止 Unity。首版按需轮询，无常驻监听器。

### 4.2 目标与弹窗身份

- 接受 `--project-path` 或 `--pid`。路径规范化后优先核对 Pipeline 描述文件中的项目路径、PID 和实际进程。无描述文件时从可验证的 Unity 进程启动参数匹配。无法唯一确定时要求明确 PID。不要按进程名或当前前台窗口猜测。
- 验证当前用户会话、Editor 可执行文件、PID 和进程启动时间。排除 Hub、Player、导入 Worker 和其他项目。两个参数同时传入时必须相互匹配。不得输出 Pipeline 描述文件中的令牌。
- `list` 返回短期、不透明的 `dialogId`。跨进程调用不能依赖内存字典。v1 将进程启动标识、原生窗口标识（可用时）、父窗口、对话框语义指纹、采样时间编码进版本化令牌。指纹覆盖标题、正文及有序按钮集合，不存正文原文。令牌只用于匹配，不构成授权。
- `answer` 重新枚举，要求目标仍是最上层可操作弹窗、指纹一致、按钮唯一且启用。默认 30 秒有效。原生句柄可复用，AX 引用不可跨进程复用。无法区分连续出现的同内容弹窗时，拒绝高风险应答。
- 对同一实例的写请求使用进程间互斥。对同一 `dialogId` 在分发前原子登记一次性使用记录，放在当前用户专属临时目录，过期清理。写后失败或结果未知时禁止自动重放。重新列举不代表可以重复同一业务意图。

### 4.3 平台实现要点

| 步骤 | Windows | macOS（最后阶段） |
|---|---|---|
| 定位 | `EnumWindows`、`GetWindowThreadProcessId`、owner 链和可见性 | `AXUIElementCreateApplication(pid)`，检查应用窗口及其附着的 Sheet |
| 判断 | 结合对话框角色、宿主禁用状态、所有权、顶层阻塞关系。不可只判断 `#32770` | 结合 `AXRole`、`AXSubrole`、`AXModal` 与父子关系。单个属性缺失不代表没有弹窗 |
| 读取 | 从指定窗口进入 UIA 子树，提取 Text、只读 Edit、Button、AutomationId 与启用状态 | 读取 AXStaticText、AXButton、标题、描述、启用状态、支持的动作。限制遍历深度并去重 |
| 操作 | 首选 `InvokePattern.Invoke()`。仅在未调用且确认无 Invoke 时，对同一 PID 的标准按钮尝试 `SendMessageTimeoutW(BM_CLICK)` | 确认按钮支持 `kAXPressAction` 后调用 `AXUIElementPerformAction` |
| 限制 | 工作进程使用 MTA。跨权限级别不可访问时报告拒绝。非活动窗口的 BM_CLICK 可能失败，不抢焦点 | 通过 `AXIsProcessTrustedWithOptions` 检查权限，设置 AX 消息时限。用 SafeHandle 管理 Create / Copy 返回的对象，借用引用不释放 |
| 等待 | v1 每 250 ms 重新检查目标，后续可用 WinEvent 唤醒 | v1 同样轮询，后续可用 AXObserver 与 RunLoop 唤醒 |

遇到 Windows UIA 调用阻塞、消息发送结果不明或 macOS `kAXErrorCannotComplete`，先观察弹窗状态。已经调用过的动作不得再换一种方式点击。Windows 的 `doctor` 报告会话与后端，访问权限由目标查询验证。macOS 阶段的 `doctor` 需在权限不足时给出系统设置路径。工具不请求提权、不替用户授权。

### 4.4 命令与样例

| 命令 | 行为 |
|---|---|
| `unity-dialog doctor --json` | 输出平台、架构、后端和权限。不触发系统授权提示 |
| `unity-dialog list --project-path . --json` | 返回当前已识别的弹窗、覆盖范围、可操作按钮 |
| `unity-dialog inspect <dialogId> --pid <pid> --json` | 复核归属、正文摘要、按钮状态与不支持原因 |
| `unity-dialog wait --pid <pid> --timeout 30 --json` | 最长等待 30 秒，发现弹窗后返回，不执行动作 |
| `unity-dialog answer <dialogId> --pid <pid> --button-id <buttonId> --json` | 复核后操作一次。可用 `--label` 替代按钮 ID，仅接受当前语言下完整且唯一的标签 |

`list` 的示例输出如下，标识已缩写。按钮 ID 只在对应快照内有效。

```json
{
  "schemaVersion": 1,
  "status": "ok",
  "target": { "pid": 23456, "session": "p_81ae" },
  "backend": "windows-uia",
  "coverage": "recognized-native-dialogs",
  "dialogs": [{
    "dialogId": "d_71ab",
    "kind": "native-message",
    "title": "The open scene(s) have been modified externally",
    "message": "Assets/Scenes/Probe.unity",
    "topmost": true,
    "buttons": [
      { "buttonId": "b0", "label": "Reload", "enabled": true, "risk": "data-loss" },
      { "buttonId": "b1", "label": "Ignore", "enabled": true, "risk": "conflict" }
    ]
  }]
}
```

`Reload`、`Don't Save`、覆盖写入和其他可能丢失数据的操作，必须有用户针对该目标的明确授权，并传 `--allow-data-loss`。未知语义的写操作先交人工确认。禁止默认选择首个按钮、按索引猜测或跨弹窗批量确认。授权参数仅表示调用方已获得同意。

## 5. 结果与恢复

### 5.1 状态机

```mermaid
stateDiagram-v2
    [*] --> Observed
    Observed --> Validated: 目标唯一且授权有效
    Observed --> Rejected: 过期或无法确认
    Validated --> Dispatched: 分发一次
    Dispatched --> Verified: 完成条件已满足
    Dispatched --> Pending: 出现后续弹窗
    Dispatched --> Unknown: 超时或状态不明
    Unknown --> Verified: 只读复查成功
    Unknown --> Pending: 发现后续弹窗
    Unknown --> Manual: 无法确定结果
    Rejected --> [*]
    Pending --> [*]
    Verified --> [*]
    Manual --> [*]
```

**分发、界面变化、业务完成分别记录。** 按钮调用返回只表示已发起操作。原弹窗消失只能证明窗口关闭。只有回读场景路径、脏标记、输出文件或业务计数器等满足预期后，Agent 才报告任务完成。

```json
{
  "schemaVersion": 1,
  "status": "pending",
  "code": "FOLLOWUP_DIALOG",
  "dispatched": true,
  "verified": false,
  "observed": { "previousClosed": false, "nextDialogId": "d_842c" },
  "nextAction": "inspect"
}
```

`previousClosed=false` 表示尚未确认原窗口关闭。遇到后续对话框只返回其标识，不推断业务已完成。

原生 CLI 的 stdout 输出一份 JSON，stderr 只写脱敏诊断。Pipeline 使用自身的 `ExitCode` 和结果封装，调用端适配后再判断业务状态。无结构化响应的超时按 `dispatched=unknown` 处理，不能当作未执行。

| 原生退出码 | 场景和错误码 | Agent 下一步 |
|---|---|---|
| 0 | 查询成功或已验证指定界面变化 | 核对业务完成条件。空列表只表示未检测到受支持弹窗 |
| 2 | `INVALID_ARGUMENT` | 修正参数 |
| 3 | `NOT_FOUND`、`STALE_TARGET`、`AMBIGUOUS_TARGET`、`BUSY`、`BUTTON_DISABLED`、`PRECHECK_FAILED` | 重新读取并核对目标 |
| 4 | `ACCESS_DENIED`、`CONFIRMATION_REQUIRED` | 等待授权 |
| 5 | `UNSUPPORTED`、`MANAGED_MODAL` | 专用适配器或人工 |
| 6 | `UNKNOWN_OUTCOME`、`WAIT_TIMEOUT` | 区分写入结果未知与只读等待超时，前者禁止自动重试 |
| 7 | `FOLLOWUP_DIALOG` | 重新检查顶层弹窗并单独决定 |
| 8 | `BACKEND_ERROR` | 保留错误阶段和分发状态，停止写操作 |

### 5.2 命令被弹窗中断

```mermaid
sequenceDiagram
    participant A as Agent
    participant P as Pipeline
    participant E as Unity Editor
    participant D as unity-dialog
    A->>P: 提交操作并记录目标与完成条件
    P->>E: 调用插件或菜单
    E-->>A: 发生阻塞或调用超时
    A->>P: 只读查询状态及作业
    alt 官方应答可用且目标明确
        A->>E: 通过官方命令应答一次
    else 当前实例缺少官方应答
        A->>D: list 并核对进程、弹窗和按钮
        D-->>A: 返回快照
        opt 已确认原生按钮和操作授权
            A->>D: answer
            D->>E: 调用原生按钮
            D-->>A: 返回复查结果
        end
    end
    A->>P: 查询原作业或读取业务状态
    P-->>A: 已完成、仍阻塞或结果未知
```

- **执行前拒绝**　只有官方明确说明原命令未执行，且阻塞已解除，才可重新提交。
- **提交后超时**　保留原作业 ID，优先查询 `unity job status` 或 `unity job wait`。没有作业 ID 时，按业务条件回读。禁止再执行原菜单或点击。
- **托管模态**　不从后台线程访问 Unity 对象，不依赖被阻塞的 `script eval` 解除弹窗。报告标题及阻塞位置。可控插件应在打开窗口前提供无界面的业务入口。
- **诊断信号**　`console status` 的 `groundTruth.ageMs` 持续增大只表示采样滞后。编译、域重载和繁忙任务也可能导致该现象。

## 6. 开发任务与交付顺序

**Windows 已完成 T0 至 RW，后续阶段为 D。** 下表定义各阶段的必做范围。第 2–4 节描述最终架构，不要求一次实现全部接口。A–C 的记录保留为 Windows 回归依据。D 的执行顺序、独立检查和发布条件以 [arm64 计划](macos-arm64-plan.md) 为准。

```mermaid
flowchart TD
    A["A · T0 → E1 → E2 → E3<br/>同名窗口定向操作"] --> B["B · N1 → W0 → W1 → V1<br/>Windows 保存与重载"]
    B --> C["C · E4 → E5 → RW<br/>Windows 完整验收与打包"]
    C --> D["D · M0 → M1 → M2 → M3 → M4<br/>Apple Silicon 开发与本机验收"]
    D --> R["M5 · 归档、回归与发布验收"]
```

### 6.1 任务与验收门槛

**A · 最小可用的 Editor 操作。** 在 Windows、6000.6.9f1 和 Pipeline 1.1.0 上运行。只实现 `list`、按 `#name` 查询、普通 TextField 的 `set` 与标准 Button 的 `click`。不需要原生 CLI、弹窗或截图。

| 任务 | 开发范围 | 必须通过 |
|---|---|---|
| T0 | 建立 UPM 包、Editor 与测试程序集、四条命令的契约样例、测试窗口及创建和清理入口 | 包能编译，EditMode 测试实际运行。两个同名窗口可创建和清理。样例通过 Schema。无需 CLI 扩展即可验证夹具 |
| E1 | 注册 `upe.window list`，分配会话和窗口 ID | 命令可发现。两窗口 ID 不同，枚举不创建新窗口，域重载后旧 ID 无效 |
| E2 | 注册 `upe.ui query`，实现名称匹配、弱引用及到期校验 | 零匹配、单匹配、同名多匹配均正确。过期、跨窗口及失效元素不能写入 |
| E3 | 实现 `set`、`click` 和回读。先用一个标准 Button 验证事件分发 | 第 7.1 节实测通过，含隐藏、禁用、重复名称和错误 ID 的拒绝用例。不得直接改计数器或调用夹具私有方法冒充点击 |

**A 完成**　目标窗口的提交值为 `Probe`，点击计数从 0 变为 1。对照窗口计数仍为 0，输入与提交值均未变。拒绝用例无副作用。任一指标不满足，先定位 Editor 端问题。

**B · Windows 原生弹窗。** 沿用 A 的夹具。V1 在测试程序集增加临时场景、唯一 GUID、触发器及清理逻辑。先验证可观察性，再接入真实按钮。

| 任务 | 开发范围 | 必须通过 |
|---|---|---|
| N1 | CLI 项目、契约、目标解析、互斥、一次性记录、超时与假后端 | 自动测试覆盖双实例、PID 复用、过期或重复令牌、并发应答和结果未知。每个操作最多分发一次 |
| W0 | Win32 枚举、UIA 读取、`doctor/list/inspect/wait` | 原生测试宿主可定时自行关闭。能按 PID 读出正文及按钮，能区分无目标、权限不足和超时。全程不写 |
| W1 | `answer`、执行前复核、UIA Invoke、标准按钮备用路径与结果复查 | 先在可自行关闭的宿主验证 D05–D07，故障注入覆盖 Invoke 超时后零次备用点击。测试普通按钮成功后再进入真实 Unity |
| V1 | 在隔离 Unity 工程串联 A 与 W1，分别执行 D03、D01、D02 | 真实按钮完成应答，逐项回读业务状态。保存与重载分支分别使用新夹具。结束后主线程命令可返回，原场景与工作区保持原样 |

**B 完成**　至少一条记录贯穿字段修改、点击、原生保存提示、应答和场景回读。V1 的按钮回调先登记一次提交，再通过延迟调用单独触发保存提示，观察进程在点击前就绪。D01–D03 的全部分支有实测结果，手工点掉弹窗只算恢复现场。没有权限执行的分支记录为阻塞。

**C · Windows 完整交付。** 在 A、B 已通过后补齐其余已设计能力，不新增窗口类型或平台。

| 任务 | 开发范围 | 必须通过 |
|---|---|---|
| E4 | `window inspect/focus/close`、`ui tree/select/scroll`、Toggle、其余选择器、混合和虚拟列表夹具 | 按第 3 节验证截断、密码脱敏、选择器、绑定回读、行复用和关闭限制。旧行不会被误写 |
| E5 | `imgui snapshot/click`，只覆盖已适配的测试窗口 | 1×、2× 缩放下命中同一测试按钮。布局或标签改变及坐标越界时拒绝操作 |
| RW | 验收 UPM 和 `win-x64` 自包含目录产物，记录版本和命令 | 在干净的 Windows 基线环境重跑第 7.1 节和 D01–D08 的适用断言。确认 Player 不含 Editor 或桌面依赖，记录清理结果 |

**C 完成即允许交付 Windows 版。** 留存通过验收的提交号、构建命令、产物校验值与测试记录。A–C 不建 macOS 项目、不编写 AX 绑定、不配置 Mac 构建、签名或测试任务。原生 Core 的公共接口不暴露 HWND、UIA 或 AX 类型。

**D · macOS arm64。** RW 已通过。只为 Apple Silicon 开发和验证。Intel Mac 缺少测试设备，本轮不构建、不分发、不列为待验收项。

[阶段 D 开发计划](macos-arm64-plan.md) 将原 M1 拆为 M0–M2，V2 对应 M3，RM 分为 M4 安装打包与 M5 发布验收。M0–M4 本机开发已完成。[M5 Windows 回归与最终组合包验收](windows-release-acceptance.md) 单独跟踪，通过后才可声明发布就绪。额外版本对照 M6 单独排期。

### 6.2 Agent 收尾与阻塞处理

```mermaid
flowchart LR
    T["选首个未通过任务"] --> P{"前置条件满足？"}
    P -->|否| B["记录阻塞和恢复条件"]
    P -->|是| I["实现并运行指定用例"]
    I --> V{"断言通过且现场已恢复？"}
    V -->|是| D["记录通过，进入下一个任务"]
    V -->|否| F{"有新的可验证修复？"}
    F -->|是| S["修复后用全新夹具复验"]
    S --> I
    F -->|否| B
```

1. **一次处理一个任务。** 读取第 7 节及上次记录，只实现本行要求。额外插件、通用 IMGUI 控件树、托管模态自动点击、单文件优化和额外版本认证放入后续清单，不加入当前验收。
2. **限制等待。** 原生 `wait` 默认 30 秒，写入后最多只读观察 5 秒，每 250 ms 一次。超时返回第 5 节的对应结果。先查原作业及业务状态，未确认原动作结束前不得运行下一条写操作。
3. **限制重复试验。** 同一失败只有在根因假设、修复或环境发生变化时才复验。两次修复后仍是同一失败，先缩减到最小复现，记录证据和下一项可验证假设。无新路径时标记阻塞，停止重复操作。真实弹窗无法解除时优先恢复现场。
4. **判定完成。** 必做用例全部执行并通过，清理成功，才标记 `PASS`。断言不符记 `FAIL`，环境、权限、未知动作结果或清理未完成记 `BLOCKED`。零测试、跳过必做项或以假后端替代实测均不能通过。失败时仍可完成本阶段不依赖该结果的只读检查。
5. **保存交接记录。** 从 T0 起维护 `docs/validation.md`，每项按下表追加。恢复前先核对工作区与环境。修复只重测受影响的断言和依赖任务。记录不含用户路径、输入内容、令牌或未脱敏截图。

| 任务与版本 | 环境与命令 | 用例及预期 / 实际 | 状态与清理 | 证据或下一步 |
|---|---|---|---|---|
| 任务 ID、提交或工作区版本 | OS、架构、Unity、CLI、包版本、复现命令 | 列出用例、通过数、失败数与关键观测值 | PASS / FAIL / BLOCKED、现场状态 | 日志摘要、阻塞解除条件或下个任务 |

### 6.3 命令检查清单

以下命令在仓库根目录执行。第一组用于 Unity 环境，第二组用于 E1 及后续 Editor 任务，均需连接目标工程。第三组为 Windows 独立 CLI 命令，构建与单元测试不依赖 Editor，真实查询需 W0 已完成。Mac 的构建和隔离工程检查见 [M0 和 M3](macos-arm64-plan.md)。

```powershell
$project = (Get-Location).Path
unity --version
unity status --project-path "$project"
unity --json command console status --project-path "$project"
unity --json command editor status --project-path "$project"
```

```powershell
unity command --query 'upe' --project-path "$project"
unity --json command upe.window list --project-path "$project"
unity --json command test run --mode editor --filter Upe.Tests --project-path "$project"
unity --json command console status --project-path "$project"
```

```powershell
dotnet build Tools/UnityDialog/UnityDialog.slnx
dotnet test Tools/UnityDialog/UnityDialog.slnx
dotnet run --project Tools/UnityDialog/src/Cli -- doctor --json
dotnet run --project Tools/UnityDialog/src/Cli -- list --project-path "$project" --json
```

涉及 Editor 的测试记录首次控制台会话及游标。仅在编译结束、`compilationFailed=false`、`consoleErrors=0` 且目标测试实际运行后标记通过。未发现测试和执行零项均不算通过。

## 7. 验收场景

### 7.1 普通插件窗口

```mermaid
sequenceDiagram
    participant A as 测试 Agent
    participant C as upe 命令
    participant W as 测试窗口
    A->>C: list 并选择唯一窗口 ID
    A->>C: query 指定名称
    C->>W: 检查面板和元素绑定
    C-->>A: 元素 ID 与允许动作
    A->>C: set 修改字段
    C->>W: 触发正常值变更
    A->>C: 重新查询按钮并 click 一次
    C->>W: 分发已验证的事件
    A->>C: 下一帧读取计数器和业务值
    C-->>A: 验证计数增量等于一
```

测试程序集提供 `upe.probe setup` 与 `upe.probe cleanup --run-id`，只在隔离测试环境启用。T0 先实现直接创建和清理，E1 接入命令并返回 `runId/targetId/controlId`。setup 创建两个同时挂载、同名的 `Upe.Tests.ProbeWindow`。用返回的 ID 区分目标与对照，焦点变化不影响选择。cleanup 仅关闭本轮夹具，并复查两个窗口均已消失。

窗口包含普通输入框 `output-path`、按钮 `apply`、计数标签 `apply-count` 和提交值标签 `applied-value`。初始计数为 0，输入和提交值为空。每个窗口另设两个同名测试控件、一个禁用按钮和一个隐藏按钮。拒绝用例分别在新夹具运行，不允许触发回调。

下例仅适用于同步完成、不会弹窗的阶段 A 正向用例。所有变量在同一 PowerShell 会话中使用。若写命令结果未知，保留 `$run`，按第 5 节只读核查。确认操作结束后再清理，不重跑 setup 覆盖现场。

```powershell
function Invoke-UpeProbe {
    $result = unity --json command @args
    if ($LASTEXITCODE -ne 0) { throw "检查原操作结果，勿自动重试" }
    $data = $result | ConvertFrom-Json -ErrorAction Stop
    if ($data.status -notin 'ok','verified','dispatched') { throw "检查操作状态" }
    return $data
}
function Get-UpeProbeElement($windowId, $selector) {
    $r = Invoke-UpeProbe upe.ui query --window-id $windowId --selector $selector
    if ($r.truncated -or $r.matches.Count -ne 1) { throw "控件不唯一或结果不完整" }
    return $r.matches[0]
}
$run = Invoke-UpeProbe upe.probe setup
$wid = $run.targetId
$other = $run.controlId
$all = (Invoke-UpeProbe upe.window list).windows
$pair = @($all | Where-Object { $_.type -eq 'Upe.Tests.ProbeWindow' })
if (!$run.runId -or !$wid -or !$other -or $wid -eq $other -or
    $pair.Count -ne 2 -or $wid -notin $pair.windowId -or
    $other -notin $pair.windowId -or $pair[0].title -ne $pair[1].title) {
    throw "检查测试夹具"
}
function Assert-UpeInitialState($id) {
    if ((Get-UpeProbeElement $id '#apply-count').text -ne '0' -or
        (Get-UpeProbeElement $id '#output-path').value -ne '' -or
        (Get-UpeProbeElement $id '#applied-value').text -ne '') {
        throw "窗口未保持初始状态"
    }
}
Assert-UpeInitialState $wid
Assert-UpeInitialState $other
$field = (Get-UpeProbeElement $wid '#output-path').elementId
Invoke-UpeProbe upe.ui set --window-id $wid --element-id $field --value 'Probe'
$button = (Get-UpeProbeElement $wid '#apply').elementId
Invoke-UpeProbe upe.ui click --window-id $wid --element-id $button
if ((Get-UpeProbeElement $wid '#apply-count').text -ne '1' -or
    (Get-UpeProbeElement $wid '#applied-value').text -ne 'Probe') {
    throw "提交结果不符合预期"
}
Assert-UpeInitialState $other
Invoke-UpeProbe upe.probe cleanup --run-id $run.runId
```

### 7.2 原生弹窗与恢复

```mermaid
flowchart TD
    A["独立测试工程或临时副本"] --> B["记录原场景、哈希、脏状态与活动窗口"]
    B --> C["创建唯一测试场景并保存 GUID"]
    C --> D{"测试触发器"}
    D -->|保存| E["仅标记测试场景为脏并请求保存"]
    D -->|重载| F["仅改变测试场景磁盘内容并刷新"]
    D -->|自定义| G["测试插件调用 DisplayDialog"]
    E --> H["验证标题、正文、按钮与归属"]
    F --> H
    G --> H
    H --> I{"只涉及测试对象？"}
    I -->|否| J["停止并报告，不应答"]
    I -->|是| K["执行用例指定的动作并回读"]
    K --> L["按 GUID 清理并验证原始状态"]
```

测试前先在隔离工程验证恢复路径。D04 应由测试窗口自身在超时后关闭，先验证其自关闭机制，再触发模态测试。使用非阻塞调度触发弹窗，观察端从另一个进程运行。首次测试优先选择 Cancel 或 Ignore。涉及丢弃数据的分支仅使用已授权的可丢弃夹具。

| 编号 | 触发场景 | 必须验证 |
|---|---|---|
| D01 | 仅对临时场景调用 `SaveModifiedScenesIfUserWantsTo` | Cancel 保留脏状态。独立 Save 用例清除脏状态并验证磁盘内容 |
| D02 | 外部改动临时场景并刷新 | Reload 后读取预设的磁盘标记。Ignore 后读取内存标记，二者分开执行 |
| D03 | `EditorUtility.DisplayDialog` | 选择明确标签，核对插件记录的返回值 |
| D04 | 插件打开 `ShowModalUtility` | 6.7+ 验证事件。无可操作控件时返回受限状态，不挂起测试进程 |
| D05 | 两实例同名对话框、前一对话框已被替换 | 只处理目标实例，过期请求失败，另一实例状态不变 |
| D06 | 首次应答后弹出第二个窗口 | 返回 `FOLLOWUP_DIALOG`，不会自动回答第二个窗口 |
| D07 | 权限不足、后台窗口、原生调用超时 | 错误可区分，不切换焦点、不双击、不终止 Editor |
| D08 | 无弹窗但正在编译或域重载 | 不误判为可应答，不发任何写操作 |

### 7.3 版本与平台矩阵

| 环境 | 验收范围 | 现有证据 |
|---|---|---|
| Windows x64 · 6000.6.9f1 | A–C 唯一必测基线。D04 只验证遇到未知阻塞时不误写、有界返回和恢复。D01–D03 使用真实 Unity，D05–D07 允许用可控宿主构造故障，D08 用真实编译或域重载 | 已验证 0.1.0，见 [RW 验收记录](validation.md) |
| macOS arm64 · 6000.6.9f1 | 阶段 D 唯一 Mac 基线。验证第 7.1 节、D01–D08、独立弹窗与 Sheet、辅助功能权限、安装升级与签名 | [0.4.0-preview.1 r4 本机记录](validation.md) 已通过交互式 Editor 19/19 和安装升级。相同原生工具在 r3 已通过 D01–D08。默认开源版保留 Ad Hoc 签名和 SHA-256 校验。Developer ID 签名及公证可选，Windows 实机回归仍为发布必测项 |

兼容性对照不阻塞上述基线。单独记录 6000.7 的模态事件与元素截图、Unity 7 的官方应答、2021 / 2022 的独立 CLI 适配结果。没有对应实测证据时不宣称支持。不得为补齐这些记录升级当前工程。

**回滚与收尾**　仅清理路径及 GUID 均匹配本轮记录的测试资源。恢复原活动场景和标签，核对原文件哈希及未保存状态。阻塞未解除时保留现场并报告，不强关编辑器。卸载扩展时移除本次引入的包与测试配置，原生 CLI 可单独移除。

## 8. 实现依据

本机包路径为 `Library/PackageCache/com.unity.pipeline@*/`。按锁文件所解析的版本读取，不依赖缓存目录后缀。

| 事项 | 核对位置 |
|---|---|
| 命令声明与装配 | `Documentation~/declare-a-command.md`、`ship-commands-in-package.md`、`write-command-handler.md` |
| 主线程阻塞、状态与弹窗 | `Documentation~/connectivity.md`、`Editor/EditorDialogStateMirror.cs`、`Runtime/Common/BasePipelineServer.cs` |
| 窗口和元素定位 | `Editor/Commands/Capture/CaptureCommands.cs`、`Editor/Commands/CaptureEditorElementCommand.cs`。参考行为，不调用包的 internal 实现 |
| 测试参考 | 本机 Editor 的 `com.unity.ui.test-framework` 包中 `Samples~/DocCodeSamples.Tests/Editor/SimpleEditorWindowTest.cs`。当前工程未直接启用该包 |
| Unity 事件及边界 | [EditorDialogEvents](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityeditor/editordialogevents)、[DialogEventInfo](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityeditor/dialogeventinfo)、[CLI 版本说明](https://docs.unity.com/en-us/unity-cli/release-notes/2026/december) |
| Windows 按钮与超时 | [InvokePattern.Invoke](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.invokepattern.invoke)、[BM_CLICK](https://learn.microsoft.com/en-us/windows/win32/controls/bm-click)、[SendMessageTimeoutW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw) |
| macOS 权限与操作 | [AXIsProcessTrustedWithOptions](https://developer.apple.com/documentation/applicationservices/1459186-axisprocesstrustedwithoptions)、[AXUIElementPerformAction](https://developer.apple.com/documentation/applicationservices/1462091-axuielementperformaction)、[AXUIElementSetMessagingTimeout](https://developer.apple.com/documentation/applicationservices/1459345-axuielementsetmessagingtimeout) |
