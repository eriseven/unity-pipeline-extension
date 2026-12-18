param(
    [ValidatePattern('^[a-z0-9.-]+$')][string]$BuildName,
    [switch]$PackageOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$package = "$root/Packages/com.eriseven.unity-pipeline-extension"
$manifest = Get-Content "$package/package.json" -Raw | ConvertFrom-Json
if ($manifest.name -cne (Split-Path $package -Leaf) -or $manifest.version -notmatch '^\d+\.\d+\.\d+(-[0-9a-z.-]+)?$') {
    throw 'Check package folder, name and version.'
}
if (!$BuildName) { $BuildName = if ($PackageOnly) { $manifest.version } else { 'win-x64' } }
if ($BuildName -in '.','..') { throw 'Invalid build name' }
$outDir = "$root/dist/$BuildName"
if (Test-Path $outDir) { throw 'Choose a fresh build name to avoid stale files.' }
& "$PSScriptRoot/Test-UpePackage.ps1" -Package $package
New-Item -ItemType Directory -Path $outDir | Out-Null
$npm = if ($IsWindows) { 'npm.cmd' } else { 'npm' }
$packed = & $npm pack $package --ignore-scripts --pack-destination $outDir --json | ConvertFrom-Json
if ($LASTEXITCODE -or !$packed.filename) { throw 'npm pack failed' }
& "$PSScriptRoot/Test-UpePackage.ps1" -Package $package -Archive "$outDir/$($packed.filename)"
if (!$PackageOnly) {
    dotnet publish "$root/Tools/UnityDialog/src/Cli/Cli.csproj" -c Release -r win-x64 --self-contained true -m:1 -p:UseSharedCompilation=false -p:DebugType=None -o "$outDir/unity-dialog"
    if ($LASTEXITCODE) {throw 'dotnet publish failed'}
    & "$outDir/unity-dialog/unity-dialog.exe" doctor --json
    if ($LASTEXITCODE) {throw 'Smoke test failed'}
    Compress-Archive -Path "$outDir/unity-dialog" -DestinationPath "$outDir/unity-dialog-win-x64.zip"
}
$checksums = foreach ($file in Get-ChildItem "$outDir/*" -Include *.tgz,*.zip -File) {
    "$((Get-FileHash $file.FullName -Algorithm SHA256).Hash)  $($file.Name)"
}
$checksums | Set-Content "$outDir/SHA256SUMS" -Encoding ascii
$checksums
