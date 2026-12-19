# Validate the source and, optionally, the file list that consumers actually receive.
param(
    [string]$Package = "$PSScriptRoot/../Packages/com.eriseven.unity-pipeline-extension",
    [string]$Archive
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
$digests = @{}
foreach ($payload in $payloads) {
    $digest = (Get-Content -LiteralPath "$Package/$payload.sha256" -Raw).Trim()
    if ($digest -cne (Get-FileHash -LiteralPath "$Package/$payload" -Algorithm SHA256).Hash) {
        throw "Bundled $payload failed SHA-256 verification."
    }
    $digests[$payload] = $digest
}
foreach ($asmdef in Get-ChildItem -LiteralPath $Package -Filter '*.asmdef' -Recurse) {
    $definition = Get-Content $asmdef.FullName -Raw | ConvertFrom-Json
    if (($definition.includePlatforms -join ',') -cne 'Editor') { throw "Expected Editor-only assembly: $asmdef" }
}
if ($Archive) {
    $actual = tar -tf $Archive
    if ($LASTEXITCODE) { throw 'Cannot read archive.' }
    $diff = Compare-Object $files $actual -CaseSensitive
    if ($diff) { throw "Archive file mismatch: $($diff.InputObject -join ', ')" }
    $packed = tar -xOf $Archive package/package.json | ConvertFrom-Json
    if ($LASTEXITCODE -or $packed.name -cne $manifest.name -or $packed.version -cne $manifest.version) {
        throw 'Archive manifest mismatch.'
    }
    foreach ($payload in $payloads) {
        $digest = $digests[$payload]
        # Read the binary stream directly. PowerShell text pipelines can corrupt native output.
        $start = [Diagnostics.ProcessStartInfo]::new('tar')
        $start.UseShellExecute = $false
        $start.RedirectStandardOutput = $true
        $start.CreateNoWindow = $true
        foreach ($arg in '-xOf', (Resolve-Path -LiteralPath $Archive).Path, "package/$payload") {
            $start.ArgumentList.Add($arg)
        }
        $reader = [Diagnostics.Process]::Start($start)
        try {
            $actualDigest = (Get-FileHash -InputStream $reader.StandardOutput.BaseStream -Algorithm SHA256).Hash
            $reader.WaitForExit()
            if ($reader.ExitCode -or $actualDigest -cne $digest) { throw 'Archive executable mismatch.' }
        } finally { $reader.Dispose() }
        $packedDigest = tar -xOf $Archive "package/$payload.sha256"
        if ($LASTEXITCODE -or $packedDigest -cne $digest) { throw 'Archive checksum mismatch.' }
    }
}
Write-Output "PASS $($manifest.name)@$($manifest.version) ($($files.Count) files, $($guids.Count) GUIDs)"
