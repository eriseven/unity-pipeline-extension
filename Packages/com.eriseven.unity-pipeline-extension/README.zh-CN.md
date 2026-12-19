# Unity Pipeline Extension

[English](README.md) · 简体中文 · [命令手册](Documentation~/index.md) · [变更记录](CHANGELOG.md)

通过 Unity CLI 枚举编辑器窗口、查询并操作 UI Toolkit 控件，以及点击已适配的 IMGUI 窗口。所有程序集仅在编辑器中使用。可选装 Windows x64 工具或 Apple Silicon 预览版。

## 安装

从 [GitHub](https://github.com/eriseven/unity-pipeline-extension) 安装时，在 **Window → Package Manager** 点击 **+**，选择从 Git URL 安装。第 3 步使用以下地址。

```text
https://github.com/eriseven/unity-pipeline-extension.git?path=/Packages/com.eriseven.unity-pipeline-extension#main
```

1. 安装 Unity CLI 和一个版本的 `com.unity.pipeline` 1.1.0 或更高版本。Unity 2022.3 使用[移植版](https://github.com/eriseven/unity-pipeline-backport)，Unity 6 使用官方包。扩展不会自动安装 Pipeline。
2. 从 0.1.x 升级时，先移除旧包 `com.local.unity-pipeline-extension`，包括嵌入式副本。如工程配置了 `testables`，将旧 ID 替换为 `com.eriseven.unity-pipeline-extension`。两个包包含同名程序集，不能同时加载。
3. 使用上方 Git URL 安装扩展，也可以从本地压缩包安装扩展的 `.tgz`，或从磁盘选择本目录的 `package.json`。
4. 等待编辑器编译完成，保持窗口打开，在目标工程根目录执行以下命令。

```powershell
unity status --project-path .
unity command --query 'upe\.' --project-path .
unity --json command upe.window list --project-path .
```

## Apple Silicon 预览版

已在原生 arm64 Unity 6000.6.9f1、Pipeline 1.1.0 和 CLI 1.4.0 上本机验证。授予辅助功能权限后，可处理标准询问、保存和重新加载弹窗。开源版默认使用 Ad Hoc 临时签名，未经 Apple 公证。暂不支持 Intel 或 Rosetta。

**首次运行**　如果 macOS 提示无法验证开发者或无法检查恶意软件，请先确认下载来源可信，并与可信发布渠道提供的 SHA-256 核对。仅在确认无误后，可前往「系统设置 → 隐私与安全性 → 仍要打开」，确认后重新运行命令。若校验不符，或系统提示文件损坏、含恶意软件，请停止运行。参见 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

从 **Window → Unity Pipeline Extension → Unity Dialog** 点击 **Install**，再将 **Copy command** 复制的命令粘贴到终端。若诊断返回 `ACCESS_DENIED`，请按需在系统设置的「隐私与安全性 → 辅助功能」检查实际调用程序的权限。参见[安装、检查与卸载](Documentation~/index.md#unity-dialog-on-apple-silicon)。

## 安装 Windows 原生弹窗工具

从 0.3.0 升级时，点 **Refresh**，核对安装路径后确认 **Replace**。运行 `doctor --json`，确认版本为 `0.4.0-preview.1`，架构为 `X64`，后端为 `windows-uia`。

包内附带 Windows x64 单文件版。打开 **Window → Unity Pipeline Extension → Unity Dialog**，点击 **Install**，再点击 **Copy command** 并将命令粘贴到 PowerShell 验证。无需联网、安装 .NET 或修改 PATH。更新与移除步骤见[离线手册](Documentation~/index.md#unity-dialog-on-windows)。

使用 Codex 时，在同一窗口点击 **Install skill**，然后输入 `$unity-dialog 检查当前 Unity 工程是否被原生弹窗阻塞，不要点击任何按钮。` 其他客户端可点击 **Show bundled skill** 并将整个 `unity-dialog` 文件夹复制到自己的技能目录。[配置与卸载说明](Documentation~/index.md#optional-agent-skill)。

## 试用示例

在包的 **Samples** 页导入 **Greeting Window**，从 **Window → Unity Pipeline Extension → Greeting** 打开窗口。按[示例步骤](Documentation~/index.md#try-the-sample)填写姓名、点击按钮并回读问候语。

每次写入都要重新查询唯一匹配的控件。编辑器主线程必须能响应，原生模态弹窗可能阻塞所有命令组。

[MIT 许可证](LICENSE.md)
