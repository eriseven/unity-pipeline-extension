# Windows AOT 候选的 Apple Silicon 复验清单

本轮仅准备交接。没有执行 Mac 实机测试。Windows 上 osx-arm64 目标交叉构建及模拟 AX 11 项通过。保留 M5 的原始发布物与哈希，不把本地同版本候选分发给用户。

## 输入与恢复

- 从 `32eb77d112c7ea0a19bfc4b6def04ba9d9099fbe` 准备独立干净副本，例如 `~/upe-aot-lab`。Windows 本轮改动未提交，另带证据目录的 `source-overlay.zip` 和旁边的 `.sha256`，核对后解压至该独立副本根目录，包含 `Tools`、`docs` 的本轮差异及新增文件。不能仅切换 Git 提交。
- Windows 输出根目录为 `E:\source\unity-pipeline-extension\artifacts\windows-aot\w1219-21`。将其 `stage2/dist/aot` 中的三份文件原样带到 Mac 的 `~/upe-aot-input`。按下表核对。保持 tgz 本身不变，后续创建的工程必须使用它。
- 复制归档前后的 Windows 和 Mac 工具哈希见[结果](windows-native-aot-results.md)。Windows 后端是 Native AOT Full Release。Mac 仍是原有 Apple Silicon 预览工具，SHA-256 为 `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770`。共享 CLI 响应和 Core 指纹序列化已改为源生成，worker 退出检查也已变化。Mac 平台实现未改。

| 文件 | SHA-256 |
|---|---|
| com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz | `757FAA83A0879392E5FCA7B797F01B202E14A6B1CFF9568FF99F744323EC7B48` |
| unity-dialog-win-x64.zip | `D06C5F73AD2B6977703A682903CF864FF76AE1026AE71CD8A5F2DB3BB74B5B72` |
| SHA256SUMS | `F95A1B99C02DDA751852683A4741FA9354851BEA2139E5A96AED584E23B3A39C` |

## 原 tgz 与包内 Mac 文件

1. 在原生 arm64 PowerShell 7.3+ 和交互桌面操作。先验证清单本身，再 `shasum -a 256 -c SHA256SUMS`。独立副本内用 Windows ZIP 的 **EXE、.sha256、ThirdPartyNotices.txt** 替换实验副本的 `Packages/com.eriseven.unity-pipeline-extension/Tools~/win-x64` 三项，不触碰主工作区或用户安装。保留原包其他文件字节，注意 .gitattributes。执行以下只读归档检查。
2. 核对 Windows PE 版本、产品名、架构和系统导入，两个归档及包内文件一致，Mac 工具权限 0755，解压后再做签名检查。记录下载隔离属性与 Gatekeeper 结果，不关闭安全设置。M5 固定哈希脚本只适用于旧包。
3. 用同一 tgz 建立带标记的 6000.6.9f1 arm64 / Pipeline 1.1.0 工程，核对 local-tarball、PID、控制台、场景和 auto-tick。在已获辅助功能权限的会话，用包内工具运行 doctor 100 次、真实进程身份、五个原生分支及 D04、D08。权限不足则记录拒绝，不自动操作授权。
4. 依维护说明执行 EditMode、Editor、Extended、Greeting、安装、不同哈希的可信旧版升级、技能、卸载与安装版交互。严格验签并核对安装权限 0700。恢复场景、auto-tick、窗口及控制台，核实真实用户安装和 PATH 未变。

```powershell
Set-Location ~/upe-aot-lab
$archive = (Get-Item ~/upe-aot-input/*.tgz).FullName
$zip = (Get-Item ~/upe-aot-input/unity-dialog-win-x64.zip).FullName
./Tools/Test-UpePackage.ps1 -WindowsAot -Archive $archive -WindowsZip $zip
$lab = ./Tools/New-UpeLab.ps1 -Name UpeLabAotMac -Archive $archive
$mac = (Resolve-Path ./Packages/com.eriseven.unity-pipeline-extension/Tools~/osx-arm64/unity-dialog).Path
codesign --verify --strict $mac
./Tools/Test-UpeMacDoctor.ps1 -Exe $mac -Count 100
```

## 新源码另建验证

另写输出目录，保留原包。按 [维护指南](maintaining.md#apple-silicon-preview) 运行 Mac 解决方案 Release 构建、单元与契约、Debug 探针、跨进程登记和监督、AX 只读 100 轮、D05–D07、真实 Release 拒绝宿主。用同源新 Mac 工具重跑受影响的身份、权限及交互矩阵，记录 PE 离线验证、签名与新二进制哈希。不能用原 tgz 内的旧 Mac 二进制代表新源码，亦不能用重打包产物替代原 tgz 的验收。如需更新交付字节，另开版本并在双端重验。

```powershell
dotnet build Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release -m:1
dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Test-UpeMacHost.ps1 -ReadOnly
# 仅在 AX 已明确授权且只读验证通过后
./Tools/Test-UpeMacHost.ps1
```
