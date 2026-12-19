# Rebuild the Windows payload only when updating the checked-in single-file tool.
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Run this build on Windows x64 with PowerShell 7 and .NET SDK 10.' }
$root = Split-Path $PSScriptRoot -Parent
$cli = "$PSScriptRoot/UnityDialog/src/Cli"
$output = "$root/artifacts/dialog-$([guid]::NewGuid().ToString('N'))"
$bundle = "$root/Packages/com.eriseven.unity-pipeline-extension/Tools~/win-x64"
dotnet publish "$cli/Cli.csproj" -c Release -r win-x64 --self-contained true -m:1 -o $output `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:UseSharedCompilation=false -p:DebugType=None
if ($LASTEXITCODE) { throw 'Single-file publish failed.' }
$exe = "$output/unity-dialog.exe"
if (!(Test-Path -LiteralPath $exe) -or @(Get-ChildItem -LiteralPath $output -Recurse -File).Count -ne 1) {
    throw "Expected one executable in $output"
}
$doctor = & $exe doctor --json | ConvertFrom-Json
if ($LASTEXITCODE -or $doctor.status -ne 'ok' -or $doctor.architecture -ne 'X64') {
    throw 'Single-file self-test failed.'
}

# Include runtime license and attribution files from the packs used by this build.
$assets = Get-Content "$cli/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
$notices = foreach ($pack in $assets.project.frameworks.Values.downloadDependencies) {
    if ($pack.name -notmatch '^Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64$') { continue }
    $version = $pack.version.Trim('[',']').Split(',')[0].Trim()
    $path = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$($pack.name)/$version" } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (!$path) { throw "Runtime pack missing: $($pack.name)" }
    "$($pack.name) $version"
    Get-ChildItem -LiteralPath $path -File | Where-Object Name -Match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$' |
        Sort-Object Name | ForEach-Object { Get-Content -LiteralPath $_.FullName }
}
if (!($notices -match '^Microsoft.NETCore.App.Runtime') -or !($notices -match '^Microsoft.WindowsDesktop.App.Runtime')) {
    throw 'Runtime notices missing.'
}
New-Item -ItemType Directory -Force -Path $bundle | Out-Null
Copy-Item -LiteralPath $exe -Destination "$bundle/unity-dialog.exe" -Force
(Get-FileHash $exe -Algorithm SHA256).Hash | Set-Content "$bundle/unity-dialog.exe.sha256" -Encoding ascii
$notices | ForEach-Object { $_.TrimEnd() } | Set-Content "$bundle/ThirdPartyNotices.txt" -Encoding utf8NoBOM
$doctor
