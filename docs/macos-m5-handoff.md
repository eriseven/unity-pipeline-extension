# M5 · Apple Silicon 最终组合包复验

**给 Mac 端 Codex 的任务**　在原生 Apple Silicon 上实际验证 Windows M5 的 `0.4.0-preview.1` 组合包并更新验收记录。仅操作本轮标记工程、自建宿主、临时用户目录。不要替用户授权、移除隔离属性、更改安全策略或全局 PATH，不覆盖真实 Skill 和工具。仅在明确获准时操作本轮测试弹窗。未经另行授权不提交、推送或发布。

## 交接与校验

Windows 端只需复制一个文件 `dist/upe-m5-f4f05a66.zip` 至 Mac 的 `~/Downloads/upe-m5-f4f05a66.zip`。请保留原 ZIP。外层 SHA-256 为 `494DEE6AD2F49BC7B618ABB8AEBAE83FEAD180B0AE2CF90CE4B0CBE4452FF022`。其中只有 [Windows M5](windows-release-acceptance.md) 实测的 tgz、Windows ZIP 和 SHA256SUMS。不要用 mac-preview-r4 的 tgz 或重新打包的文件代替。

建议在 Mac 现有仓库根目录新建独立工作树，避免覆盖本地改动和上一轮产物。将下面的 `<交接提交>` 换为 Windows 端提供的完整提交号。选未占用的工作树路径。Git 检出会为 Windows 许可与校验文本还原 CRLF。不要用文本编辑器改写。

```zsh
export UPE_MAC_BASE="$PWD"
git status --short --branch
git fetch origin main
git worktree add --detach ../upe-m5-f4f05a66 <交接提交>
cd ../upe-m5-f4f05a66
git rev-parse HEAD
shasum -a 256 ~/Downloads/upe-m5-f4f05a66.zip
pwsh -NoProfile
```

以下用 PowerShell 7.3+。核实 macOS、arm64 原生进程、Unity 6000.6.9f1 arm64、官方 Pipeline 1.1.0、Unity CLI、.NET 10 SDK、clang 以及实际调用应用的辅助功能状态。使用本地 Unity、unity-pipeline、unity-dialog 技能，参考 [维护指南](maintaining.md)、[M3/M4](macos-arm64-plan.md) 和 [历史记录](validation.md)。Mac 端 r4 独立包和旧升级夹具默认取自原仓库，均不随 Git 同步。

```powershell
$ErrorActionPreference = 'Stop'
$r4 = "$env:UPE_MAC_BASE/dist/mac-preview-r4/unity-dialog-osx-arm64.tar.gz"
$old = "$env:UPE_MAC_BASE/artifacts/upgrade-from/unity-dialog"
$options = @{}
if (Test-Path -LiteralPath $r4) { $options.MacArchive = $r4 }
./Tools/Test-UpeM5Handoff.ps1 @options | Tee-Object -Variable preflight
$candidate = $preflight | Where-Object MacTool
if (!$candidate.MacTool) { throw '缺少已验签的 Mac 工具' }
$archive = $candidate.Archive
$exe = $candidate.MacTool
```

脚本首次解包至新工作树的 `dist/windows-m5/`。已有目录只校验，不覆盖。核对 tgz 哈希 `F4F05A66BA9AA7D4C2ACCEA485BFD375817DB0FEEE4DEB6D904A2B178118B7A8`、76 个文件、36 个 GUID、Windows ZIP 四个文件以及 Mac 工具 0755、Ad Hoc 签名和哈希。`$exe` 指向从 tgz 提取并验签的工具。源码检出中的同字节文件也须保持可执行。核对实际 Gatekeeper 和下载隔离状态，记录未公证。若系统阻止运行，保留现场并向用户说明。

- r4 独立归档应为 `C9529A387C8732DC9C61514BDDA38AE6AE72C3A7B44A6B2079013626A5BF73BE`。若缺失，可从原机备份找回并传入 `-MacArchive`。仅此项缺失时，继续验证当前 tgz，独立包比对列为待验。
- `$old` 应是本机上次验证过、来源可信且哈希不同的 Mac 工具。不存在时，先核查旧构建及其签名，或从可信源码向独立临时目录构建不同的安装夹具。记录真实版本与哈希，禁止把同一二进制用于升级前后。缺少可信夹具时继续其他项。
- 如原仓库没有历史文件，可在干净检出中直接运行上述预检脚本，省略 `-MacArchive`。传输校验、文件内容或签名不符时停止使用相关文件，禁止放宽断言。

## 实机验证

1. 在授权的交互会话重跑基础测试和宿主。依次检查每条命令的结果和退出码。先确认 doctor 的版本、interactive、Arm64、macos-ax 和 granted。拒绝路径只记为权限诊断。新参数 `-ReleaseExe` 用本轮真实工具验证 Release 拒绝现场宿主，Debug 仍独立构建。若缺 AX 权限，记录 ACCESS_DENIED 并等待用户授权后复测，不能将拒绝计作交互通过。

```powershell
./Tools/Test-UpeContracts.ps1
dotnet build Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release -m:1
dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release --no-build
& $exe doctor --json
./Tools/Test-UpeMacDoctor.ps1 -Exe $exe -Count 100
./Tools/Test-UpeMacHost.ps1 -ReleaseExe $exe -ReadOnly
./Tools/Test-UpeMacHost.ps1 -ReleaseExe $exe
```

2. 建新工程，按工程路径连接。核实包来源 local-tarball、两份 tgz 哈希相同、编译成功、无控制台错误、无待处理模态。先记录初始场景、脏状态、文件哈希、auto-tick 和控制台游标，必要时临时启用 auto-tick。

```powershell
$lab = ./Tools/New-UpeLab.ps1 -Name UpeLabMacM5 -Archive $archive
Get-FileHash $archive,"$lab/Packages/upe.tgz"
unity --non-interactive open $lab --editor-version 6000.6.9f1 --architecture arm64
unity status --project-path $lab --until-ready --timeout 600
unity --json command console status --project-path $lab
unity --json command editor status --project-path $lab
unity --json command scene list_open --project-path $lab
& $exe list --project-path $lab --json
```

3. 执行交互回归。预计 Mac 为 20 项 EditMode（原 19 项加一项校验异常测试），核实实际数量与名称。验证菜单、双语提示和安装窗口，保持真实用户目录不变。检查 IMGUI 两种缩放、密码脱敏、同名窗口、失效引用与 UI Toolkit 操作。只在干净的本轮 SampleScene 上执行原生场景。

```powershell
unity --json command test run --project-path $lab -- --mode editor --filter-type assembly --filter Upe.Tests
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
unity --json command scene open --path Assets/Scenes/SampleScene.unity --project-path $lab
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $exe
./Tools/Test-UpeMacInstall.ps1 -Project $lab -PreviousTool $old -TestInteraction
```

4. 核对 Question、Cancel、Save、Ignore、Reload 的业务回读，D04 自恢复、D08 域重载和同一会话可用。安装测试须覆盖旧版、升级、签名、可执行权限、技能定位、安装文件的五个分支和卸载。另按[离线手册](../Packages/com.eriseven.unity-pipeline-extension/Documentation~/index.md#try-the-sample)导入 Greeting Window，确认 Hello, Ada!。Agent 自动触发单列。未知应答结果禁止重放，先检查原操作和 runId。
5. 恢复场景、auto-tick 和临时设置，核对控制台、进程和窗口，正常退出本轮工程。把实际环境、命令、计数、哈希、失败和恢复证据写入 `docs/validation.md` 与 `docs/windows-release-acceptance.md`。保留工作树中的未提交记录。只有所有必测项通过后才判定双平台 M5 通过。若变更发布文件，生成新候选，重新安排受影响平台验证。
