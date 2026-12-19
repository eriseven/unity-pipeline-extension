# Rebuild only the current platform. Packaging can reuse both checked-in payloads.
param([string]$SigningIdentity, [switch]$WindowsAot, [string]$AotBuild)
$ErrorActionPreference = 'Stop'
if ($AotBuild -and !$WindowsAot) { throw 'Pass -WindowsAot explicitly' }
if ($WindowsAot -and !$IsWindows) { throw 'Rebuild Windows tools on Windows x64' }
if ($IsMacOS -and [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -eq 'Arm64') {
    $rid = 'osx-arm64'
    $file = 'unity-dialog'
} elseif ($IsWindows -and !$SigningIdentity) {
    $rid = 'win-x64'
    $file = 'unity-dialog.exe'
} else { throw 'Use Windows x64 or Apple Silicon. SigningIdentity is for Mac only.' }
$root = Split-Path $PSScriptRoot -Parent
$cli = "$PSScriptRoot/UnityDialog/src/Cli"
$output = "$root/artifacts/dialog-$([guid]::NewGuid().ToString('N'))"
$bundle = "$root/Packages/com.eriseven.unity-pipeline-extension/Tools~/$rid"
$version = (Get-Content "$bundle/../../package.json" -Raw | ConvertFrom-Json).version
if ($WindowsAot) {
    if (!$AotBuild) {
        $AotBuild=$output
        & "$PSScriptRoot/Build-UpeWindowsAot.ps1" -Output $AotBuild | Out-Host
    }
    $AotBuild=(Resolve-Path -LiteralPath $AotBuild).Path
    $build=Get-Content "$AotBuild/build.json" -Raw | ConvertFrom-Json
    $exe="$AotBuild/publish/$file"
    $pe=[Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    if ($build.Stage -ne 'Full' -or $build.Configuration -ne 'Release' -or
        $pe.ProductName -cne 'Unity Dialog Native AOT Full Release' -or
        $pe.ProductVersion.Split('+')[0] -cne $version -or
        $build.SHA256 -cne (Get-FileHash -LiteralPath $exe).Hash -or
        (Get-Item $exe).Length -gt 10485760) { throw 'Expected verified full AOT release' }
    $notices=& "$PSScriptRoot/Get-UpeAotNotices.ps1" -Build $AotBuild
} else {
    dotnet publish "$cli/Cli.csproj" -c Release -r $rid --self-contained true -m:1 -o $output `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:UseSharedCompilation=false -p:DebugType=None
    if ($LASTEXITCODE) { throw 'Single-file publish failed.' }
    $exe = "$output/$file"
    if (!(Test-Path -LiteralPath $exe) -or @(Get-ChildItem -LiteralPath $output -Recurse -File).Count -ne 1) {
        throw "Expected one executable in $output"
    }
}
if ($IsMacOS) {
    if ($SigningIdentity) {
        codesign --force --options runtime --timestamp --sign $SigningIdentity $exe
        if ($LASTEXITCODE) { throw 'Signing failed.' }
    } else { Write-Warning 'Using the SDK ad hoc signature. Gatekeeper may block downloaded copies.' }
    codesign --verify --strict $exe
    if ($LASTEXITCODE) { throw 'Signature verification failed.' }
}
$doctor = & $exe doctor --json | ConvertFrom-Json
$exitCode = $LASTEXITCODE
$denied = $IsMacOS -and $exitCode -eq 4 -and $doctor.code -eq 'ACCESS_DENIED' -and
    $doctor.access -eq 'denied' -and $doctor.dispatched -eq $false
if ($doctor.version -cne $version -or (!$denied -and ($exitCode -or $doctor.status -ne 'ok')) -or
    ($IsWindows -and ($doctor.architecture -ne 'X64' -or $doctor.backend -ne 'windows-uia')) -or
    ($IsMacOS -and ($doctor.architecture -ne 'Arm64' -or $doctor.backend -ne 'macos-ax'))) {
    throw "Single-file self-test failed for $rid. Expected $version, got $($doctor.version)."
}
if ($denied) { Write-Warning 'AX access denied. Read and press validation remain blocked.' }

if (!$WindowsAot) {
    # Include runtime license and attribution files from the packs used by this build.
    $assets = Get-Content "$cli/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    $config = Get-Content "$cli/bin/Release/net10.0$(if ($IsWindows) { '-windows' })/$rid/unity-dialog.runtimeconfig.json" -Raw | ConvertFrom-Json
    $notices = foreach ($framework in $config.runtimeOptions.includedFrameworks) {
        $name = "$($framework.name).Runtime.$rid"
        $version = $framework.version
        $paths = @($assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$($name.ToLowerInvariant())/$version" })
        if ($IsMacOS) {
            # The Homebrew SDK ships runtime packs locally and moves notices to share/doc.
            $runtime = dotnet --list-runtimes | Where-Object { $_.StartsWith("$($framework.name) $version [") } | Select-Object -First 1
            if ($runtime -match '\[(.+)\]$') {
                $sdkRoot = Split-Path (Split-Path $Matches[1])
                $paths += "$sdkRoot/../share/doc/dotnet", "$sdkRoot"
            }
        }
        $found = $false
        foreach ($path in $paths) {
            if (!(Test-Path -LiteralPath $path)) { continue }
            $files = Get-ChildItem -LiteralPath $path -File
            $license = $files | Where-Object Name -Match '^LICENSE(\.TXT)?$' | Select-Object -First 1
            $notice = $files | Where-Object Name -Match '^THIRD-?PARTY-?NOTICES\.TXT$' | Select-Object -First 1
            if (!$license -or !$license.Length) { continue }
            if (!$notice -and $name -eq 'Microsoft.WindowsDesktop.App.Runtime.win-x64') {
                # Desktop 10.0.16 ships LICENSE alone. Distinguish that case
                # from a missing file in an incompletely extracted NuGet cache.
                $pack = [IO.Compression.ZipFile]::OpenRead("$path/$($name.ToLowerInvariant()).$version.nupkg")
                try {
                    if (!$pack.GetEntry($license.Name) -or ($pack.Entries.Name -match '^THIRD-?PARTY-?NOTICES\.TXT$')) {
                        throw "Incomplete runtime pack: $name $version"
                    }
                } finally { $pack.Dispose() }
            } elseif (!$notice -or !$notice.Length) { continue }
            "$name $version"
            Get-Content -LiteralPath $license.FullName
            if ($notice) { Get-Content -LiteralPath $notice.FullName }
            $found = $true
            break
        }
        if (!$found) { throw "Missing license or notices for $name $version" }
    }
    if (!($notices -match '^Microsoft.NETCore.App.Runtime') -or
        ($IsWindows -and !($notices -match '^Microsoft.WindowsDesktop.App.Runtime'))) {
        throw 'Runtime notices missing.'
    }
}
New-Item -ItemType Directory -Force -Path $bundle | Out-Null
Copy-Item -LiteralPath $exe -Destination "$bundle/$file" -Force
(Get-FileHash $exe -Algorithm SHA256).Hash | Set-Content "$bundle/$file.sha256" -Encoding ascii
if ($WindowsAot) {
    $body=($notices -join "`n").Replace("`r`n","`n").TrimEnd()
    $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($body)))
    "Content-SHA256 $hash`n$body" | Set-Content "$bundle/ThirdPartyNotices.txt" -Encoding utf8NoBOM
} else {
    $notices | ForEach-Object { $_.TrimEnd() } | Set-Content "$bundle/ThirdPartyNotices.txt" -Encoding utf8NoBOM
}
$doctor
