# Unity Dialog

[English](README.md) · **简体中文** · [扩展首页](../../README.zh-CN.md) · [验证记录](../../docs/validation.md)

Windows x64 独立工具，用于识别及应答同一用户会话中 Unity 编辑器的标准原生消息框。即使编辑器主线程被模态弹窗阻塞，也可以单独运行。工具不随 UPM 包安装，目前没有 macOS 后端。

完整解压 `unity-dialog-win-x64.zip`。发行版已包含运行时。将 `unity-dialog.exe` 所在目录加入当前终端 PATH，或使用完整路径。

## 检查目标

```powershell
unity-dialog doctor --json
unity-dialog list --project-path . --json
unity-dialog wait --pid $editorPid --timeout 30 --json
unity-dialog inspect $dialogId --pid $editorPid --json
```

变量需替换为目标进程和最新查询返回的 ID。空列表无法排除托管模态窗口、文件选择器或其他阻塞。发行版仅接受 Unity 编辑器进程，不自动提升权限。

## 应答一次

确认进程、弹窗正文和按钮。令牌超过 30 秒或目标发生变化后须重新检查。

```powershell
unity-dialog answer $dialogId --pid $editorPid --button-id $buttonId --json
```

也可以使用唯一、完整、区分大小写的 `--label`。除 Cancel 或取消外，部分按钮需要 `--allow-data-loss`，仅在明确授权后使用。遇到 `UNKNOWN_OUTCOME` 时先核对原作业和实际状态，避免重复提交。遇到 `FOLLOWUP_DIALOG` 时单独检查后续弹窗。

参见[构建与测试](../../docs/maintaining.md#optional-windows-utility)和 [JSON 契约](../../contracts/v1/)。
