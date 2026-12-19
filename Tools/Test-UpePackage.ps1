#requires -Version 7.3
using namespace System.Formats.Tar
using namespace System.IO.Compression
# Validate the source and, optionally, the files that consumers actually receive.
param(
    [string]$Package = "$PSScriptRoot/../Packages/com.eriseven.unity-pipeline-extension",
    [string]$Archive,
    [string]$WindowsZip,
    [switch]$WindowsAot
)
$ErrorActionPreference = 'Stop'
$Package = (Resolve-Path -LiteralPath $Package).Path
$manifest = Get-Content "$Package/package.json" -Raw | ConvertFrom-Json
if ($manifest.name -cne 'com.eriseven.unity-pipeline-extension' -or
    $manifest.name -cne (Split-Path $Package -Leaf) -or $manifest.license -cne 'MIT') {
    throw 'Package identity or license mismatch.'
}
if ($manifest.dependencies.'com.unity.pipeline') { throw 'Pipeline must remain optional.' }
$version = [regex]::Escape($manifest.version)
if (!(Select-String -LiteralPath "$Package/CHANGELOG.md" -Pattern "^## \[$version\] -" -Quiet)) {
    throw 'Missing changelog entry for current version.'
}
$payloads = @('Tools~/win-x64/unity-dialog.exe', 'Tools~/osx-arm64/unity-dialog')
$bundleFiles = @('Skills~/unity-dialog/SKILL.md')
foreach ($payload in $payloads) {
    $notice = (Split-Path $payload -Parent).Replace('\','/') + '/ThirdPartyNotices.txt'
    $bundleFiles += @($payload, "$payload.sha256", $notice)
    if (!(Select-String -LiteralPath "$Package/$notice" -Pattern '^Microsoft\.NETCore\.App\.Runtime\.' -Quiet)) {
        throw "Runtime notices missing in $notice"
    }
}
$expected = $bundleFiles + @('package.json','README.md','README.zh-CN.md','CHANGELOG.md','LICENSE.md',
    'Editor/Core/Upe.Core.asmdef','Editor/Commands/Upe.Commands.asmdef','Tests/Editor/Upe.Tests.asmdef',
    'Documentation~/index.md')
$samplePaths = @($manifest.samples.path)
if (!$samplePaths.Count) { throw 'Missing samples.' }
foreach ($path in $samplePaths) {
    if ($path -cnotmatch '^Samples~/[A-Za-z0-9_-]+$' -or
        !(Get-ChildItem -LiteralPath "$Package/$path" -File -Recurse -Filter '*.cs')) {
        throw "Invalid sample path $path"
    }
}
$guids = @{}
$files = foreach ($entry in Get-ChildItem -LiteralPath $Package -Recurse) {
    $path = [IO.Path]::GetRelativePath($Package, $entry.FullName).Replace('\','/')
    if ($entry.PSIsContainer -and $path -cin 'Tools~','Tools~/win-x64','Tools~/osx-arm64','Skills~','Skills~/unity-dialog') { continue }
    if ($path -cin $bundleFiles -and !$entry.PSIsContainer) {
        "package/$path"
        continue
    }
    if ($path -cmatch '^(Documentation~|Samples~)/') {
        if ($path.EndsWith('.meta')) { throw "Unexpected metadata in $path" }
    } elseif ($entry.Extension -eq '.meta') {
        if (!(Test-Path -LiteralPath $entry.FullName.Substring(0,$entry.FullName.Length-5))) {
            throw "Orphan metadata: $path"
        }
        $guid = (Select-String -LiteralPath $entry.FullName -Pattern '^guid: ([a-f0-9]{32})$').Matches.Groups[1].Value
        if (!$guid -or $guids.ContainsKey($guid)) { throw "Invalid or duplicate GUID in $path" }
        $guids[$guid] = $path
    } elseif ($path -notin 'Documentation~','Samples~' -and !(Test-Path -LiteralPath "$($entry.FullName).meta")) {
        throw "Missing $path.meta. Open the development project in Unity to import it."
    }
    if (!$entry.PSIsContainer) {
        if ($path -cnotmatch '^(?:Editor/|Tests/Editor/|Samples~/|Documentation~/|(?:Editor|Tests|Tests/Editor)\.meta$|(?:package\.json|(?:README(?:\.zh-CN)?|CHANGELOG|LICENSE)\.md)(?:\.meta)?$)' -or
            $path -match '\.(dll|exe|pdb|tgz|zip)$') { throw "Unexpected package file: $path" }
        "package/$path"
    }
}
foreach ($path in $expected) {
    if ("package/$path" -cnotin $files) { throw "Missing $path" }
}
foreach ($payload in $payloads) {
    $digest = (Get-Content -LiteralPath "$Package/$payload.sha256" -Raw).Trim()
    if ($digest -cne (Get-FileHash -LiteralPath "$Package/$payload" -Algorithm SHA256).Hash) {
        throw "Bundled $payload failed SHA-256 verification."
    }
}
# Read the .NET apphost's UTF-16 version resource even on Mac. Never execute
# a prebuilt payload for package-only checks. Ignore the SDK's own version.
$win = "$Package/Tools~/win-x64"
if ($WindowsAot) {
    $noticeText=Get-Content "$win/ThirdPartyNotices.txt" -Raw
    foreach ($component in 'Microsoft.NETCore.App.Runtime.NativeAOT.win-x64','Microsoft.DotNet.ILCompiler',
        'runtime.win-x64.Microsoft.DotNet.ILCompiler','System.CommandLine') {
        $pattern='(?m)^'+[regex]::Escape($component)+' \d+\.\d+\.\d+\r?\nMIT '
        if ($noticeText -cnotmatch $pattern) { throw "Missing AOT notices for $component" }
    }
    if (!$noticeText.Contains('Permission is hereby granted') -or
        $noticeText -cnotmatch '(?m)^Third-party notices [A-F0-9]{64}\r?\n' -or
        $noticeText -cnotmatch '(?m)^Content-SHA256 ([A-F0-9]{64})\r?$') { throw 'Missing license or third-party text' }
    $body=($noticeText -split '\r?\n',2)[1].Replace("`r`n","`n").TrimEnd()
    $actualHash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($body)))
    if ($actualHash -cne $Matches[1]) { throw 'AOT notices checksum mismatch' }
} elseif (!(Select-String -LiteralPath "$win/ThirdPartyNotices.txt" -Pattern '^Microsoft\.WindowsDesktop\.App\.Runtime\.win-x64 ' -Quiet)) {
    throw 'Windows Desktop notices missing.'
}
$pe = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead("$win/unity-dialog.exe"))
try {
    $resources = $pe.PEHeaders.PEHeader.ResourceTableDirectory
    $section = $pe.GetSectionData($resources.RelativeVirtualAddress)
    $strings = [Text.Encoding]::Unicode.GetString([byte[]]$section.GetContent(0, $resources.Size))
    $aotProduct = $strings -cmatch 'ProductName\x00+Unity Dialog Native AOT Full Release\x00'
    if ($WindowsAot.IsPresent -ne $aotProduct) { throw 'Windows backend or release configuration mismatch' }
    if ($WindowsAot) {
        if ($pe.PEHeaders.CoffHeader.Machine -ne 'Amd64' -or $pe.HasMetadata -or
            (Get-Item "$win/unity-dialog.exe").Length -gt 10485760) { throw 'Expected native x64 EXE within limit' }
        # IMAGE_IMPORT_DESCRIPTOR is 20 bytes. Reject any non-system dependency offline, also on Mac.
        $directory=$pe.PEHeaders.PEHeader.ImportTableDirectory
        $table=[byte[]]$pe.GetSectionData($directory.RelativeVirtualAddress).GetContent(0,$directory.Size)
        $imports=@()
        for ($i=0; $i+20 -le $table.Length; $i+=20) {
            $rva=[BitConverter]::ToInt32($table,$i+12)
            if (!$rva) { break }
            $block=$pe.GetSectionData($rva)
            $bytes=[byte[]]$block.GetContent(0,[Math]::Min(128,$block.Length))
            if (0 -notin $bytes) { throw 'Invalid PE import name' }
            $dll=[Text.Encoding]::ASCII.GetString($bytes).Split([char]0)[0]
            if ($dll -notmatch '^(ADVAPI32|bcrypt|KERNEL32|ole32|OLEAUT32|USER32|api-ms-win-crt-[a-z0-9-]+)\.dll$') {
                throw "Unexpected AOT import $dll"
            }
            $imports+=$dll
        }
        if ('ole32.dll' -notin $imports -or 'user32.dll' -notin $imports -or 'oleaut32.dll' -notin $imports) {
            throw 'Missing expected Windows imports'
        }
    }
    if ($strings -cnotmatch "ProductVersion\x00+$version(?:\+[^\x00]+)?\x00" -or
        ($IsWindows -and [Diagnostics.FileVersionInfo]::GetVersionInfo("$win/unity-dialog.exe").ProductVersion.Split('+')[0] -cne $manifest.version)) {
        throw "Windows unity-dialog ProductVersion must match $($manifest.version). Rebuild it on Windows."
    }
} finally { $pe.Dispose() }
foreach ($asmdef in Get-ChildItem -LiteralPath $Package -Filter '*.asmdef' -Recurse) {
    $definition = Get-Content $asmdef.FullName -Raw | ConvertFrom-Json
    if (($definition.includePlatforms -join ',') -cne 'Editor') { throw "Expected Editor-only assembly: $asmdef" }
}
if ($Archive) {
    $stream = [GZipStream]::new([IO.File]::OpenRead((Resolve-Path -LiteralPath $Archive).Path), [CompressionMode]::Decompress)
    $reader = [TarReader]::new($stream)
    $actual = try {
        while ($entry = $reader.GetNextEntry()) {
            $path = $entry.Name
            if ($entry.EntryType -ne 'RegularFile' -or $path -cnotin $files) { throw "Unexpected entry: $path" }
            if ($path -ceq 'package/Tools~/osx-arm64/unity-dialog' -and [int]$entry.Mode -ne 493) {
                throw 'Expected Mac executable mode 0755.'
            }
            $source = Join-Path $Package $path.Substring('package/'.Length)
            $data = $entry.DataStream ?? [IO.Stream]::Null
            if ((Get-FileHash -InputStream $data).Hash -cne (Get-FileHash -LiteralPath $source).Hash) {
                throw "Archive content mismatch: $path"
            }
            $path
        }
    } finally { $reader.Dispose() }
    $diff = Compare-Object $files $actual -CaseSensitive
    if ($diff) { throw "Archive file mismatch: $($diff.InputObject -join ', ')" }
}
if ($WindowsZip) {
    $zip = [ZipFile]::OpenRead((Resolve-Path -LiteralPath $WindowsZip).Path)
    try {
        $names = @('LICENSE.md','ThirdPartyNotices.txt','unity-dialog.exe','unity-dialog.exe.sha256')
        $paths = $names | ForEach-Object { "unity-dialog/$_" }
        if (Compare-Object $paths $zip.Entries.FullName -CaseSensitive) { throw 'Windows ZIP file mismatch.' }
        foreach ($name in $names) {
            $source = if ($name -eq 'LICENSE.md') { "$Package/$name" } else { "$win/$name" }
            $data = $zip.GetEntry("unity-dialog/$name").Open()
            try {
                if ((Get-FileHash -InputStream $data).Hash -cne (Get-FileHash -LiteralPath $source).Hash) {
                    throw "Windows ZIP content mismatch: $name"
                }
            } finally { $data.Dispose() }
        }
    } finally { $zip.Dispose() }
    Write-Output 'PASS Windows ZIP matches package (4 files)'
}
Write-Output "PASS $($manifest.name)@$($manifest.version) ($($files.Count) files, $($guids.Count) GUIDs)"
