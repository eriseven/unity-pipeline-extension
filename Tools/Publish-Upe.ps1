param(
    [ValidatePattern('^[a-z0-9.-]+$')][string]$BuildName,
    [switch]$PackageOnly,
    [string]$SigningIdentity
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$package = "$root/Packages/com.eriseven.unity-pipeline-extension"
$manifest = Get-Content "$package/package.json" -Raw | ConvertFrom-Json
if ($manifest.name -cne (Split-Path $package -Leaf) -or $manifest.version -notmatch '^\d+\.\d+\.\d+(-[0-9a-z.-]+)?$') {
    throw 'Check package folder, name and version.'
}
if ($PackageOnly -and $SigningIdentity) { throw 'PackageOnly does not sign tools.' }
$rid = if ($IsMacOS) { 'osx-arm64' } else { 'win-x64' }
if (!$BuildName) { $BuildName = if ($PackageOnly) { $manifest.version } else { $rid } }
if ($BuildName -in '.','..') { throw 'Invalid build name' }
$outDir = "$root/dist/$BuildName"
if (Test-Path $outDir) { throw 'Choose a fresh build name to avoid stale files.' }
if (!$PackageOnly) { & "$PSScriptRoot/Update-UpeDialog.ps1" -SigningIdentity $SigningIdentity }
& "$PSScriptRoot/Test-UpePackage.ps1" -Package $package
New-Item -ItemType Directory -Path $outDir | Out-Null
$npm = if ($IsWindows) { 'npm.cmd' } else { 'npm' }
$packed = & $npm pack $package --ignore-scripts --pack-destination $outDir --json | ConvertFrom-Json
if ($LASTEXITCODE -or !$packed.filename) { throw 'npm pack failed' }
& "$PSScriptRoot/Test-UpePackage.ps1" -Package $package -Archive "$outDir/$($packed.filename)"
if (!$PackageOnly) {
    New-Item -ItemType Directory -Path "$outDir/unity-dialog" | Out-Null
    Copy-Item "$package/Tools~/$rid/*" -Destination "$outDir/unity-dialog"
    Copy-Item "$package/LICENSE.md" -Destination "$outDir/unity-dialog"
    if ($IsMacOS) {
        tar -czf "$outDir/unity-dialog-$rid.tar.gz" -C $outDir unity-dialog
        if ($LASTEXITCODE) { throw 'Mac archive failed.' }
    } else {
        Compress-Archive -Path "$outDir/unity-dialog" -DestinationPath "$outDir/unity-dialog-$rid.zip"
    }
}
$checksums = foreach ($file in Get-ChildItem "$outDir/*" -Include *.tgz,*.zip,*.tar.gz -File) {
    "$((Get-FileHash $file.FullName -Algorithm SHA256).Hash)  $($file.Name)"
}
$checksums | Set-Content "$outDir/SHA256SUMS" -Encoding ascii
$checksums
