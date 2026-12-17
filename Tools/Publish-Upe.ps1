param([ValidatePattern('^[a-z0-9.-]+$')][string]$BuildName='win-x64')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if ($BuildName -in '.','..') { throw 'Invalid build name' }
$outDir = "$root/dist/$BuildName"
if (Test-Path $outDir) { throw 'Choose a fresh build name to avoid stale files.' }
New-Item -ItemType Directory -Path $outDir | Out-Null
npm.cmd pack ./Packages/com.local.unity-pipeline-extension --ignore-scripts --pack-destination "$outDir" --silent
if ($LASTEXITCODE) {throw 'npm pack failed'}
dotnet publish Tools/UnityDialog/src/Cli/Cli.csproj -c Release -r win-x64 --self-contained true -m:1 -p:UseSharedCompilation=false -p:DebugType=None -o "$outDir/unity-dialog"
if ($LASTEXITCODE) {throw 'dotnet publish failed'}
& "$outDir/unity-dialog/unity-dialog.exe" doctor --json
if ($LASTEXITCODE) {throw 'Smoke test failed'}
Compress-Archive -Path "$outDir/unity-dialog" -DestinationPath "$outDir/unity-dialog-win-x64.zip"
$checksums = foreach ($file in Get-ChildItem "$outDir/*" -Include *.tgz,*.zip -File) {
    "$((Get-FileHash $file.FullName -Algorithm SHA256).Hash)  $($file.Name)"
}
$checksums | Set-Content "$outDir/SHA256SUMS" -Encoding ascii
$checksums
