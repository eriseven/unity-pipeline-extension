# Unity Pipeline Extension

Windows 开发基线为 Unity 6000.6.9f1、Unity CLI 1.3.0、com.unity.pipeline 1.1.0。项目包含两个独立交付物。设计要求见 [开发计划](docs/unity-editor-automation-design.md)，实测范围见 [验证记录](docs/validation.md)。

| 交付物 | 用途 | 运行条件 |
|---|---|---|
| `com.local.unity-pipeline-extension-0.1.1.tgz` | 枚举 EditorWindow，操作 UI Toolkit 和显式适配的 IMGUI 窗口 | 安装 Pipeline 的交互式 Editor，主线程可用 |
| `unity-dialog-win-x64.zip` | 枚举与应答同一用户会话中的标准原生消息框 | Windows x64，完整解压目录，独立进程，无需安装 .NET 运行时 |

## 在自己的工程中使用

扩展包从 0.1.1 起支持 Unity 2022.3。Unity 2022.3 请使用 [Pipeline 1.1.0 移植版](https://github.com/eriseven/unity-pipeline-backport)，Unity 6 请使用官方 Pipeline 1.1.0 或更高版本。两者包名相同，每个工程只安装一个来源。仓库根目录的开发工程仍使用 Unity 6000.6.9f1。

1. 先安装兼容的 `com.unity.pipeline`。在 Package Manager 中选择从本地 tarball 安装，将上述 tgz 加到工程。开发仓库已内嵌同名包，不用重复添加。
2. 解压 CLI 并将包含 `unity-dialog.exe` 的目录加入本次终端的 PATH，或直接按完整路径执行。无需在 Editor 中启动服务。
3. 在目标工程根目录执行以下只读命令。多工程时明确指定 `--project-path`。示例标识需替换为当前查询返回的值。

```powershell
unity status --project-path .
unity command --query upe --project-path .
unity --json command upe.window list
unity --json command upe.window inspect --window-id $window
unity --json command upe.ui tree --window-id $window
unity --json command upe.ui query --window-id $window --selector '#apply'
unity-dialog doctor --json
unity-dialog list --project-path . --json
```

### Editor 操作

| 命令组 | 可用动作 |
|---|---|
| `upe.window` | `list`、`inspect`、`focus`、`close`。仅能关闭显式实现 `Upe.ISafeClose` 且没有未保存内容的窗口 |
| `upe.ui` | `tree`、`query`、`set`、`select`、`scroll`、`click` |
| `upe.imgui` | `snapshot`、`click`。要求目标窗口实现 `Upe.IImguiTarget`。随附适配器仅覆盖测试窗口 |

UI 写入需要窗口 ID 和 **唯一匹配的 query 返回的元素 ID**。树节点 ID 仅供 `tree --root-id` 继续遍历。域重载、窗口关闭、元素失效或超过 30 秒后重新查询。一次性元素 ID 不可用于第二次写入。虚拟列表行及密码字段禁止写入。选择器支持名称、类名、类型名、后代和直接子级。执行操作后回读业务状态，`dispatched` 仅表示完成事件分发。

```powershell
# 确认操作语义和授权后执行。每行使用独立查询获得的标识。
unity --json command upe.ui set --window-id $window --element-id $field --value Probe
unity --json command upe.ui select --window-id $window --element-id $dropdown --option Mobile
unity --json command upe.ui scroll --window-id $window --element-id $scroll --y 60
unity --json command upe.ui click --window-id $window --element-id $button
```

IMGUI 只接受已聚焦适配器的实时布局快照。坐标为内容区左上角起算的 GUI 点。调用 `upe.imgui snapshot --window-id` 后，在 10 秒内用 `upe.imgui click --window-id ... --frame-id ... --x ... --y ...` 操作适配器允许的范围。布局快照包含尺寸和范围，不包含 PNG。需要图像时使用官方 `capture editor_window`。

### 原生消息框

```powershell
unity-dialog wait --pid $editorPid --timeout 30 --json
unity-dialog inspect $dialogId --pid $editorPid --json
# 仅在已确认目标及按钮时提交一次
unity-dialog answer $dialogId --pid $editorPid --button-id $buttonId --json
```

也可用唯一、完整、匹配大小写的 `--label`。除 Cancel / 取消外，显式授权后才可传 `--allow-data-loss`。对话框 ID 有效期 30 秒。进程、正文、按钮或窗口变化后重新检查。列表为空不能排除托管模态窗口、文件选择器或其他阻塞。

遇到 `UNKNOWN_OUTCOME` 时检查原命令、作业和实际业务状态，不重放。遇到 `FOLLOWUP_DIALOG` 时单独检查新弹窗。退出码见设计第 5 节。输入权限不足时检查当前用户会话与进程权限，程序不会替用户提权、抢焦点或关闭 Unity。

## 开发和复验

使用 PowerShell 7、.NET SDK 10、npm 和 Windows 桌面会话。以下脚本从仓库根目录运行。测试均在可丢弃的副本中完成，**不要将测试标记复制到日常工程**。

```powershell
./Tools/Test-UpeContracts.ps1
dotnet build Tools/UnityDialog/UnityDialog.slnx -m:1
dotnet test Tools/UnityDialog/tests/Tests.csproj --no-build
./Tools/Test-UpeHost.ps1
./Tools/Publish-Upe.ps1 -BuildName local
$lab = ./Tools/New-UpeLab.ps1 -Name UpeLabLocal -Archive ./dist/local/com.local.unity-pipeline-extension-0.1.1.tgz
$exe = './dist/local/unity-dialog/unity-dialog.exe'
unity --non-interactive open $lab --editor-version 6000.6.9f1 --architecture x86_64 --until-ready --timeout 600
unity --json command console status --project-path $lab
unity --json command scene open --path Assets/Scenes/SampleScene.unity --project-path $lab
unity --json command test run --mode editor --filter Upe.Tests --project-path $lab
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $exe
unity --json command console status --project-path $lab
```

使用新的 lab 名称和构建目录，避免旧文件影响验证。不传 `-Archive` 时 lab 直接引用仓库内的 UPM 源码。真实弹窗回归脚本使用英文标签。D01–D03 只对包含本次运行标识的测试对象响应。中断时先核对弹窗与输出的 run ID，确认操作结束后再执行 `unity command upe.probe cleanup --run-id ... --project-path ...`。D05–D07 使用仅 Debug 版本允许的限时宿主。发布 CLI 只接受真实 Unity Editor 进程。

macOS 属于阶段 D，当前没有提供 macOS 后端。
