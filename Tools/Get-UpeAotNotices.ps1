# Use only the packs selected by this build. Neither Desktop nor the JIT runtime is linked.
param([Parameter(Mandatory)][string]$Build)
$ErrorActionPreference='Stop'
$base=(Resolve-Path -LiteralPath $Build).Path
$assets=Get-Content "$base/build/obj/Cli/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
$native="$base/build/obj/Cli/release_win-x64/native"
$link=Get-Content "$native/link.rsp" -Raw
$runtime='Microsoft.NETCore.App.Runtime.NativeAOT.win-x64'
if ($link -notmatch 'microsoft\.netcore\.app\.runtime\.nativeaot\.win-x64[\\/]([\d.]+)[\\/]' -or
    !$link.Contains('UpeWinNative.lib')) { throw 'Unexpected link inputs' }
$version=$Matches[1]
$components=@("$runtime/$version")
foreach($name in 'Microsoft.DotNet.ILCompiler','runtime.win-x64.Microsoft.DotNet.ILCompiler','System.CommandLine') {
    $key=@($assets.libraries.Keys | Where-Object { $_.StartsWith("$name/") })
    if ($key.Count -ne 1) { throw "Missing or ambiguous $name" }
    $components+=$key
}
$notices=@{}
foreach ($component in $components) {
    $name,$v=$component.Split('/')
    $root=$assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $component.ToLowerInvariant() } |
        Where-Object { Test-Path -LiteralPath "$_/$name.nuspec" } | Select-Object -First 1
    if (!$root) { throw "Pack unavailable for $component" }
    $meta=([xml](Get-Content "$root/$name.nuspec" -Raw)).package.metadata
    if ($meta.license.InnerText -ne 'MIT' -or $meta.version -ne $v -or $meta.id -ne $name) { throw "Review license for $component" }
    "$name $v"
    "MIT $($meta.copyright)"
    if ($name -eq $runtime) {
        $license=Get-Content "$root/LICENSE.TXT" -Raw
        if (!$license.Contains('Permission is hereby granted')) { throw 'Missing MIT license' }
    }
    if ($name -ne 'System.CommandLine') {
        $path="$root/THIRD-PARTY-NOTICES.TXT"
        $digest=(Get-FileHash $path).Hash
        if (!(Get-Item $path).Length) { throw "Empty notice for $name" }
        $notices[$digest]=$path
        "THIRD-PARTY-NOTICES.TXT SHA256 $digest"
    }
}
''
$license
foreach ($digest in $notices.Keys | Sort-Object) {
    "Third-party notices $digest"
    Get-Content -LiteralPath $notices[$digest] -Raw
}
