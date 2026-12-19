# Unity Dialog

[English](README.md) · **简体中文** · [扩展首页](../../README.zh-CN.md) · [验证记录](../../docs/validation.md)

可选的独立工具，用于检查同一用户会话内 Unity Editor 的标准原生消息框。Windows x64 使用 UIA。Apple Silicon 预览版使用 AX，已在本机验证授权后的 Unity 原生弹窗应答，默认采用 Ad Hoc 临时签名，未经 Apple 公证。可在 Apple Silicon 上使用 PowerShell 7 和 .NET 10 SDK，核对源码后从仓库根目录运行 `pwsh -NoProfile -File Tools/Update-UpeDialog.ps1` 自行构建。Mac 用户参见[安装与使用](../../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-apple-silicon)。

## Windows x64 安装

从 0.3.0 升级时，点 **Refresh**，核对安装路径后确认 **Replace**。运行 `doctor --json`，确认版本为 `0.4.0-preview.1`，架构为 `X64`，后端为 `windows-uia`。

打开 **Window → Unity Pipeline Extension → Unity Dialog** 并点击 **Install**。点击 **Copy command** 即可复制包含完整路径的 PowerShell 命令。独立 ZIP 也包含同一个 EXE，重新分发时请保留许可说明。

Codex 用户可在同一窗口点击 **Install skill** 安装[技能](../../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#optional-agent-skill)，无需配置 PATH。如需手动使用下面的短命令，可仅为当前 PowerShell 会话设置 PATH。

```powershell
$env:Path = "$env:LOCALAPPDATA\UnityPipelineExtension\bin;$env:Path"
```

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
