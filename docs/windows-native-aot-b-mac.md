# Windows B 批次 2 → Apple Silicon 交接单

仅限本地验收。固定 Windows B 的字节，不要重打包或发布同版本候选。M1 和 M2 均留待 Apple Silicon 实机。干净 Windows 待验，正式发布仍阻塞。

## 手动复制

从 `E:\source\unity-pipeline-extension\artifacts\windows-aot-b\b19\handoff\` 把下表每个文件、`MAC.md`、`WINDOWS.md` 和 `INPUTS.sha256` 原名复制到空的 `~/upe-aot-b-input/`。不要复制实验工程、日志、缓存、个人配置或历史覆盖包。各文件在两端同名，清单的信任锚由 Windows 交付消息另给。MAC.md 对应 docs/windows-native-aot-b-mac.md，WINDOWS.md 对应 docs/windows-native-aot-stabilization-results.md。两份说明的哈希由 INPUTS.sha256 覆盖。Windows 来源相对本轮 b19 目录，文档副本来自仓库 docs。

| 文件 | 来源及用途 | SHA-256 |
|---|---|---|
| baseline.tar.gz | c2/offline，67f4337353a2ce23f65e4187ae875c4f4b329cb4 完整源码，含 LFS 实体 | DE6DFC372F17EE8E88C9F29F9C27C6CB4E0CD427D9D288DDBDD3B42A2A29C913 |
| BASELINE.txt | c2/offline，父提交与改动路径 | BA4410A1EED861AD053519D9651586EF1BEA8A206DCFAA7F486F77626FA86C9D |
| changes.tar.gz | c2/offline，本轮 10 个新增或修改后的文件 | 444674D28AAF02B409D6E8C3A220AC0D25BA1384AABEA71DB7E607A9CF62B18E |
| source.diff | c2/offline，已跟踪文件审阅用补丁，已含在 changes 中，不重复应用 | B23510653CDA049EB1BF2188C0828F175B875A72C7A3465190095FEB8D3EC108 |
| SOURCE.sha256 | c2/offline，恢复后 235 项逐文件清单 | 58B9EEC2EE949A332A8C06B07B6ECA4770743C4BD170962E745F2DC1B6916A64 |
| unity-dialog.exe | release/publish，Windows Full Release，只作校验 | 8DD0CBE1B010F421CB436BC22228EC99FC35FA7FA43DBE701D9C193EF8DF2BCD |
| unity-dialog-win-x64.zip | c2/stage/dist/aot，独立 Windows 包 | 21F470383DCD9F271A83ED81BF0D37D4266BD903A8570E08D14C545FDDF63EAA |
| com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz | c2/stage/dist/aot，M1 唯一输入包 | 91B043818D77F96090B57A90B8A48865174A2C3CBE4A4F3A6B11631E4D343EDC |
| SHA256SUMS | c2/stage/dist/aot，发布脚本原始双归档清单 | D5E50A243C24456284020F0AB397DCD7367FB3771B22647F0A08D3F5B3053E4C |

## 还原与离线核验

在原生 arm64 终端使用 zsh。先人工比对 INPUTS.sha256 的 SHA-256，任何不符即停。使用空目录，保留未覆盖的源树。此快照不含 .git，不需要远端分支。第二份 payload 目录用于离线归档比较。

```zsh
set -eu
i="$HOME/upe-aot-b-input"
w="$HOME/upe-aot-b-lab"
cd "$i"
shasum -a 256 INPUTS.sha256
# 独立确认上面的清单哈希后继续
shasum -a 256 -c INPUTS.sha256
tr -d '\r' < SHA256SUMS | shasum -a 256 -c -
mkdir "$w"
cd "$w"
tar xzf "$i/baseline.tar.gz"
tar xzf "$i/changes.tar.gz"
shasum -a 256 -c "$i/SOURCE.sha256"
cp "$i/MAC.md" docs/windows-native-aot-b-mac.md
cp "$i/WINDOWS.md" docs/windows-native-aot-stabilization-results.md
mkdir -p artifacts/m1
cd artifacts/m1
unzip -q "$i/unity-dialog-win-x64.zip"
tar tvzf "$i/com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz" package/Tools~/osx-arm64/unity-dialog
tar xzf "$i/com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz"
cmp "$i/unity-dialog.exe" unity-dialog/unity-dialog.exe
cmp "$i/unity-dialog.exe" package/Tools~/win-x64/unity-dialog.exe
cp -R "$w/Packages/com.eriseven.unity-pipeline-extension" .
cp unity-dialog/{unity-dialog.exe,unity-dialog.exe.sha256,ThirdPartyNotices.txt} com.eriseven.unity-pipeline-extension/Tools~/win-x64/
m=package/Tools~/osx-arm64/unity-dialog
stat -f '%Lp' "$m"
shasum -a 256 "$m"
file "$m"
codesign --verify --strict --verbose=2 "$m"
codesign -dv --verbose=4 "$m"
xattr -l "$m"
spctl -a -vv -t exec "$m" || echo "记录评估拒绝，核实是否可运行"
```

Mac 文件须为 arm64、归档 0755、SHA-256 `6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770`。分别报告签名、Gatekeeper、隔离属性和可执行性。禁止解除隔离或改安全设置。权限或签名不足时停止依赖步骤。

## M1　原包实机

在 arm64 PowerShell 7.3+ 运行。每步检查退出码和诊断，遇到拒绝、错误或未知结果立即停止对应步骤。PE 必须为 x64 Native AOT Full Release，版本 0.4.0-preview.1，仅系统导入。原始输入始终只读。

```powershell
Set-Location ~/upe-aot-b-lab
$i="$HOME/upe-aot-b-input"
$archive=(Get-Item "$i/*.tgz").FullName
$zip="$i/unity-dialog-win-x64.zip"
$pkg='com.eriseven.unity-pipeline-extension'
./Tools/Test-UpePackage.ps1 -Package "./artifacts/m1/$pkg" -WindowsAot -Archive $archive -WindowsZip $zip
$mac=(Resolve-Path ./artifacts/m1/package/Tools~/osx-arm64/unity-dialog).Path
& $mac doctor --json
./Tools/Test-UpeMacDoctor.ps1 -Exe $mac -Count 100
$lab=./Tools/New-UpeLab.ps1 -Name UpeLabMacB1 -Archive $archive
Get-FileHash "$lab/Packages/upe.tgz"
unity --non-interactive open $lab --editor-version 6000.6.9f1 --architecture arm64
unity status --project-path $lab --until-ready --timeout 420
unity --json command console status --project-path $lab
unity --json command editor status --project-path $lab
unity --json command scene list_open --project-path $lab
& $mac list --project-path $lab --json
```

1. 确认 arm64、官方 Pipeline 1.1.0、local-tarball 来源和工具哈希。记录原场景、auto-tick、PID、启动时间、控制台。要求 AX granted，缺权限记录退出 4 并停止依赖 AX 的操作。先通过只读，再按维护指南运行 EditMode（含新增共享用例）、Editor、Extended、Greeting、菜单、授权和真实交互。若需 auto-tick，仅临时开启。
2. 升级夹具优先使用 Mac 端自有的已验签、可信旧版，记录路径和 SHA-256。未随包携带历史 Mac 版。缺少时可将 baseline.tar.gz 解压至另一全新目录，仅在那里用 .NET 10 和 `./Tools/Update-UpeDialog.ps1` 构建升级前工具。核对架构、签名、doctor、不同哈希。不能取得不同可信字节则单列 BLOCKED。
3. 仅在标记实验工程的干净 SampleScene 操作。安装器使用独立临时目录，检查技能、命令转义、0700、严格验签和卸载。按两条路径分别验证 Question、Cancel、Save、Ignore、Reload，目标 1、对照 0，D04 自恢复、D08 零分发且同会话恢复。每次重新核对目标和弹窗，未知结果不重发。

```powershell
unity --json command test run --project-path $lab -- --mode editor --filter-type assembly --filter Upe.Tests
./Tools/Test-UpeEditor.ps1 -Project $lab
./Tools/Test-UpeExtended.ps1 -Project $lab
unity command scene open --path Assets/Scenes/SampleScene.unity --project-path $lab
./Tools/Test-UpeDialogs.ps1 -Project $lab -Exe $mac
./Tools/Test-UpeBlocking.ps1 -Project $lab -Exe $mac
# $previous 为独立、已验签并已核对哈希的旧版绝对路径
./Tools/Test-UpeMacInstall.ps1 -Project $lab -PreviousTool $previous -TestInteraction
```

结束时复核场景、哈希、控制台、播放状态和 auto-tick，移除本次示例，关闭已核验的临时窗口，正常退出。保留脱敏证据。

## M2　新源码另测

从已核验的两个源压缩包按相同顺序另行还原到空目录 `~/upe-aot-b-build/`，重新核对 SOURCE.sha256。保留 M1 原始包和源树。B 相对 67f4337 未修改共享 CLI 和 Core。生产安装器抽取 ReplaceVerified，只有 Windows 工具后台替换可在 1175 时有限重试。实测 Mac 仍须确认原单次替换、0700 和验签，A 的共享序列化和监督改动仍须由新 Mac 构建验证。B 新增 1 个共享安装器测试，另 1 个锁测试仅 Windows。

```powershell
Set-Location ~/upe-aot-b-build
dotnet build Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release -m:1
dotnet test Tools/UnityDialog/UnityDialog.MacOS.slnx -c Release --no-build
./Tools/Test-UpeContracts.ps1
./Tools/Update-UpeDialog.ps1
$fresh=(Resolve-Path ./Packages/com.eriseven.unity-pipeline-extension/Tools~/osx-arm64/unity-dialog).Path
Get-FileHash $fresh
codesign --verify --strict $fresh
./Tools/Test-UpeMacHost.ps1 -ReadOnly -ReleaseExe $fresh
# 授权、只读、Release 拒绝宿主通过后
./Tools/Test-UpeMacHost.ps1 -ReleaseExe $fresh
```

复核 MacProbe 的 receipts、supervisor，AX 100 轮、D05–D07 与受影响的身份、授权及真实分支。使用独立标记工程重跑新工具，记录相同 tgz 内原 Mac 工具与新构建的不同哈希和各自结果。任何新归档不能替代 M1。结论分别列 PASS / FAIL / BLOCKED / 未执行，给出清理情况和发布阻塞。

## 新 Mac 会话启动提示词

> 只执行 unity-dialog Windows Native AOT 第二阶段的 M1–M2。先读 ~/upe-aot-b-input/MAC.md 和 WINDOWS.md，按 Windows 交付消息的独立 SHA-256 核对 INPUTS.sha256、全部输入和源树。在空的 ~/upe-aot-b-lab/ 离线还原，读 docs/windows-native-aot-stabilization-plan.md、maintaining.md、windows-release-acceptance.md。先在 Apple Silicon 用原始 B 批次 2 tgz 完成 M1，再在 ~/upe-aot-b-build/ 独立还原并构建 M2。两套字节、证据和结论分列。只操作带 Library/UpeTestLab 的独立工程和隔离安装位置，检查 PID、启动时间、弹窗与授权。未经 AX 授权停止相关操作，未知应答不重发，同因最多两轮有新证据的修复，保留失败和断点。不要触碰真实安装、修改安全设置、重打 Windows 候选、切换默认后端、改版本、提交或发布。结束后恢复现场，提供验收矩阵、哈希、阻塞及回退说明。
