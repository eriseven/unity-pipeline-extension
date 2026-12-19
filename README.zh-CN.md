# Unity Pipeline Extension

[English](README.md) · **简体中文** · [命令手册](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md) · [变更记录](Packages/com.eriseven.unity-pipeline-extension/CHANGELOG.md) · [问题反馈](https://github.com/eriseven/unity-pipeline-extension/issues) · [MIT 许可证](Packages/com.eriseven.unity-pipeline-extension/LICENSE.md)

通过 Unity CLI 操作 Unity 编辑器窗口。即使多个窗口同名，也可以按 ID 选定窗口，查询 UI Toolkit 控件、填写字段、提交按钮并回读结果。IMGUI 点击仅适用于已实现适配接口的窗口。

**UPM 包名** `com.eriseven.unity-pipeline-extension` · **最低版本** Unity 2022.3 · **适用范围** 仅编辑器

## 安装

[下载 0.4.0-preview.1 预览版](https://github.com/eriseven/unity-pipeline-extension/releases/tag/v0.4.0-preview.1)。在 **Assets** 下选择 `.tgz` 用于 Unity Package Manager 安装，包内已含双平台原生工具。仅需独立工具时，可选 Windows ZIP 或 Apple Silicon tar.gz。安装前请对照 `SHA256SUMS` 核实下载文件的 SHA-256。

先安装 Unity CLI 和一个来源的 `com.unity.pipeline`。Pipeline 是可选编译依赖。未安装时，核心程序集可以加载，CLI 命令组不会启用。

| 目标编辑器 | Pipeline 来源 | Windows 实测环境 |
| --- | --- | --- |
| Unity 2022.3 | [Unity 2022.3 移植版](https://github.com/eriseven/unity-pipeline-backport) | 2022.3.62f3 · Pipeline 1.1.0 · CLI 1.4.0 |
| Unity 6 | 官方 `com.unity.pipeline` 1.1.0 或更高版本 | 6000.6.9f1 · Pipeline 1.1.0 · CLI 1.4.0 |

**从 0.1.x 升级时**，请先备份本地修改，移除 `com.local.unity-pipeline-extension`，并检查 `Packages/` 下是否还有嵌入式副本。如已配置 `testables`，将其中的旧 ID 替换为新 ID。程序集名、已有 GUID 和 `upe.*` 命令名不变，同时安装新旧两个包会产生冲突。

在 **Window → Package Manager** 点击 **+**，任选一种安装方式。

| 方式 | 操作 |
| --- | --- |
| 本地压缩包 | 从 tarball 安装 `com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz`。也可以[自行打包](#构建-upm-包)。 |
| 本地源码 | 从磁盘选择[包清单](Packages/com.eriseven.unity-pipeline-extension/package.json)，直接引用源码目录。 |
| GitHub | 选择从 Git URL 安装，粘贴下方固定到预览版标签的地址。 |

```text
https://github.com/eriseven/unity-pipeline-extension.git?path=/Packages/com.eriseven.unity-pipeline-extension#v0.4.0-preview.1
```

仓库根目录是 Unity 6 开发工程，Git 安装时必须保留包子目录路径。Unity 2022.3 工程可以直接使用包，无需打开根工程。

## 首次使用

等待编辑器编译完成，在目标工程根目录执行以下命令。

```powershell
unity status --project-path .
unity command --query 'upe\.' --project-path .
unity --json command upe.window list --project-path .
```

在包的 **Samples** 页导入 **Greeting Window**，从 **Window → Unity Pipeline Extension → Greeting** 打开窗口。运行[手册中的 PowerShell 示例](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#try-the-sample)，脚本会填写 `Ada`、点击一次按钮并回读 `Hello, Ada!`。

| 命令组 | 操作 | 主要限制 |
| --- | --- | --- |
| `upe.window` | `list`、`inspect`、`focus`、`close` | 仅允许关闭实现 `Upe.ISafeClose` 且没有未保存内容的窗口。 |
| `upe.ui` | `tree`、`query`、`set`、`select`、`scroll`、`click` | 写入前须查询唯一控件。ID 只能写入一次，30 秒后过期。 |
| `upe.imgui` | `snapshot`、`click` | 目标须实现 `Upe.IImguiTarget` 并保持焦点，快照有效期 10 秒。 |

`dispatched` 表示事件已经发出。重试前先回读业务状态。

## Apple Silicon 预览版

已在原生 arm64 Unity 6000.6.9f1、Pipeline 1.1.0 和 CLI 1.4.0 上本机验证。授予辅助功能权限后，可处理标准询问、保存和重新加载弹窗。开源版默认使用 Ad Hoc 临时签名，未经 Apple 公证。暂不支持 Intel 或 Rosetta。

**首次运行**　如果 macOS 提示无法验证开发者或无法检查恶意软件，请先确认下载来源可信，并与可信发布渠道提供的 SHA-256 核对。仅在确认无误后，可前往「系统设置 → 隐私与安全性 → 仍要打开」，确认后重新运行命令。若校验不符，或系统提示文件损坏、含恶意软件，请停止运行。参见 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

从 **Window → Unity Pipeline Extension → Unity Dialog** 点击 **Install**，再将 **Copy command** 复制的命令粘贴到终端。若诊断返回 `ACCESS_DENIED`，请按需在系统设置的「隐私与安全性 → 辅助功能」检查实际调用程序的权限。参见[安装、检查与卸载](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-apple-silicon)。

## 安装 Windows 原生弹窗工具

从 0.3.0 升级时，点 **Refresh**，核对安装路径后确认 **Replace**。运行 `doctor --json`，确认版本为 `0.4.0-preview.1`，架构为 `X64`，后端为 `windows-uia`。

包内附带 Windows x64 单文件版 [Unity Dialog](Tools/UnityDialog/README.zh-CN.md)。请在弹窗阻塞编辑器之前打开 **Window → Unity Pipeline Extension → Unity Dialog**，点击 **Install**，再点击 **Copy command** 并将命令粘贴到 PowerShell 检查运行环境。此菜单不依赖 Pipeline。

安装器会校验 SHA-256，将程序复制到 `%LOCALAPPDATA%\UnityPipelineExtension\bin\unity-dialog.exe`。无需联网、安装 .NET 或修改 PATH，导入包不会自动运行工具。当前 Windows 用户的所有项目共用一份安装。更新包后可点击 **Refresh** 检查差异，确认 **Replace** 后才会替换旧文件。移除方法见[离线手册](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#unity-dialog-on-windows)。

## 配合 Codex 使用

在同一窗口点击 **Install skill**，将 [unity-dialog 技能](Packages/com.eriseven.unity-pipeline-extension/Skills~/unity-dialog/SKILL.md) 安装到当前用户的技能目录。Windows 和 Apple Silicon 上均可按完整路径查找已安装的工具，无需配置 PATH。可以输入 `$unity-dialog 检查当前 Unity 工程是否被原生弹窗阻塞，不要点击任何按钮。` 如技能未出现，重启 Codex。其他客户端可点击 **Show bundled skill**，将整个文件夹复制到对应技能目录。[配置、更新和移除](Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#optional-agent-skill)。

在 Windows 上，如果 `doctor` 成功而 `list` 返回 `ACCESS_DENIED`，请检查 Agent 是否有权访问 Unity 所在的 Windows 桌面会话。修改 PATH 无法解决这个权限问题。

## 从源码构建 Apple Silicon 工具

如需自行构建 Mac 工具，请先核对源码，安装 PowerShell 7 和 .NET 10 SDK，在仓库根目录执行 `pwsh -NoProfile -File Tools/Update-UpeDialog.ps1`。脚本会更新包内的 Mac 工具和校验值，再按下节打包。

## 构建 UPM 包

准备 PowerShell 7.3+、npm 和 tar，在仓库根目录执行

```powershell
./Tools/Publish-Upe.ps1 -PackageOnly
```

脚本会校验两平台工具、元数据和压缩包清单，在 `dist/0.4.0-preview.1/` 生成安装包和 `SHA256SUMS`。无需 .NET SDK，构建过程不会上传文件。重复打包时用 `-BuildName` 指定新的输出目录名。

## 仓库导航

| 路径 | 用途 |
| --- | --- |
| [Packages/com.eriseven.unity-pipeline-extension](Packages/com.eriseven.unity-pipeline-extension/) | UPM 唯一发布源，包含编辑器代码、测试、示例、离线手册和许可证 |
| `Assets/`、`ProjectSettings/`、`Packages/manifest.json` | Unity 6 开发工程 |
| [Tools](Tools/) 和 [contracts/v1](contracts/v1/) | 构建、隔离测试、可选原生工具和 JSON 契约 |
| [维护指南](docs/maintaining.md) | 开发、验证、版本管理和发布 |
| [验证记录](docs/validation.md) · [设计文档](docs/unity-editor-automation-design.md) | 实测结果和设计背景 |
