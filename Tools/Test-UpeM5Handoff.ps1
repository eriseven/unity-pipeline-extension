#requires -Version 7.3
# Preflight for the exact Windows M5 candidate. Never publish, sign or launch a tool here.
param(
    [string]$Transfer = "$HOME/Downloads/upe-m5-f4f05a66.zip",
    [string]$MacArchive
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dest = "$root/dist/windows-m5"
$transferPath = (Resolve-Path -LiteralPath $Transfer).Path
function Assert-Digest([string]$path, [string]$expected) {
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $expected) {
        throw "SHA-256 mismatch: $path"
    }
}
Assert-Digest $transferPath '494DEE6AD2F49BC7B618ABB8AEBAE83FEAD180B0AE2CF90CE4B0CBE4452FF022'
if (!(Test-Path -LiteralPath $dest)) {
    Expand-Archive -LiteralPath $transferPath -DestinationPath $dest
}
# A rerun verifies existing files without overwriting them.
$sums = "$dest/SHA256SUMS"
Assert-Digest $sums '1A9D5CA451CCF5DE257CDAB63D190FD95323BE5CDABDF57E75B035D2069DA9A7'
foreach ($line in Get-Content -LiteralPath $sums) {
    $hash, $file = $line -split '  '
    Assert-Digest "$dest/$file" $hash
    Write-Output "PASS $hash  $file"
}
$tgz = "$dest/com.eriseven.unity-pipeline-extension-0.4.0-preview.1.tgz"
& "$PSScriptRoot/Test-UpePackage.ps1" -Archive $tgz -WindowsZip "$dest/unity-dialog-win-x64.zip"
if (!$IsMacOS) {
    Write-Output 'Transfer verified. Apple Silicon signature, installation and runtime checks pending.'
    return
}
if ([Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'Arm64') {
    throw 'Run native arm64 PowerShell on Apple Silicon.'
}
$check = "$root/artifacts/m5-mac-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $check | Out-Null
& /usr/bin/tar -xzf $tgz -C $check 'package/Tools~/osx-arm64' 'package/LICENSE.md'
if ($LASTEXITCODE) { throw 'Could not extract the Mac payload.' }
function Assert-MacTool([string]$tool) {
    Assert-Digest $tool '6A4F513B268C1CFE4ECBF99ED441AFFC8570027F820DF4B7DA265777E1001770'
    & /bin/test -x $tool
    if ($LASTEXITCODE) { throw "Missing execute permission: $tool" }
    & /usr/bin/codesign --verify --strict $tool
    if ($LASTEXITCODE) { throw "Invalid signature: $tool" }
    $details = & /usr/bin/codesign -dv --verbose=4 $tool 2>&1
    if ($LASTEXITCODE -or !($details -match 'Signature=adhoc')) { throw "Expected ad hoc signature: $tool" }
    Write-Output "PASS executable, ad hoc signature and SHA-256: $tool"
}
$mac = "$check/package/Tools~/osx-arm64"
Assert-MacTool "$mac/unity-dialog"
Write-Output ([pscustomobject]@{ Archive = $tgz; MacTool = "$mac/unity-dialog" })
if (!$MacArchive) {
    Write-Warning 'Standalone r4 archive not checked. Pass -MacArchive to compare it before signing off.'
    return
}
Assert-Digest $MacArchive 'C9529A387C8732DC9C61514BDDA38AE6AE72C3A7B44A6B2079013626A5BF73BE'
& /usr/bin/tar -xzf $MacArchive -C $check
if ($LASTEXITCODE) { throw 'Could not extract the Mac standalone archive.' }
Assert-MacTool "$check/unity-dialog/unity-dialog"
foreach ($file in 'unity-dialog.sha256','ThirdPartyNotices.txt','LICENSE.md') {
    $source = if ($file -eq 'LICENSE.md') { "$check/package/$file" } else { "$mac/$file" }
    Assert-Digest "$check/unity-dialog/$file" (Get-FileHash -LiteralPath $source).Hash
}
Write-Output 'PASS standalone r4 files match the Windows M5 package. Interactive checks pending.'
