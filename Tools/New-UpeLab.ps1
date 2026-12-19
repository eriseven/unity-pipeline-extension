# Creates a disposable Unity project with a local package reference.
param(
    [ValidatePattern('^UpeLab[A-Za-z0-9]*$')][string]$Name='UpeLab',
    [string]$Archive,
    [string]$BackportProject
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lab = Join-Path $root "Library/$Name"
if (Test-Path -LiteralPath $lab) { throw "Lab already exists: $lab" }
$id = 'com.eriseven.unity-pipeline-extension'
if ($Archive) {
    $archivePath = (Resolve-Path -LiteralPath $Archive).Path
    $info = tar -xOf $archivePath package/package.json | ConvertFrom-Json
    if ($LASTEXITCODE -or $info.name -cne $id) { throw "Expected a $id archive" }
}
if ($BackportProject) {
    $port = (Resolve-Path -LiteralPath "$BackportProject/Packages/com.unity.pipeline").Path
    $version = "$BackportProject/ProjectSettings/ProjectVersion.txt"
    if ((Get-Content -LiteralPath $version -First 1) -notmatch '^m_EditorVersion: 2022\.3\.') {
        throw 'Expected a Unity 2022.3 backport project.'
    }
    # Only copy built-in module dependencies. Never import the backport host's assets or tools.
    $source = Get-Content "$BackportProject/Packages/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
    $manifest = @{ dependencies = @{} }
    foreach ($key in $source.dependencies.Keys) {
        if ($key -like 'com.unity.modules.*') { $manifest.dependencies[$key] = $source.dependencies[$key] }
    }
    $manifest.dependencies['com.unity.pipeline'] = 'file:' + $port.Replace('\','/')
} else {
    $manifest = Get-Content "$root/Packages/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
}
New-Item -ItemType Directory -Path "$lab/Packages","$lab/Library" | Out-Null
if ($BackportProject) {
    New-Item -ItemType Directory -Path "$lab/Assets","$lab/ProjectSettings" | Out-Null
    Copy-Item -LiteralPath $version -Destination "$lab/ProjectSettings"
} else {
    # The tutorial opens a Readme at startup and its icon may be a Git LFS
    # pointer. Neither is needed for the disposable scene and window probes.
    Copy-Item -LiteralPath "$root/ProjectSettings" -Destination "$lab/ProjectSettings" -Recurse
    New-Item -ItemType Directory -Path "$lab/Assets" | Out-Null
    Get-ChildItem -LiteralPath "$root/Assets" |
        Where-Object { $_.Name -notin 'TutorialInfo','TutorialInfo.meta','Readme.asset','Readme.asset.meta' } |
        Copy-Item -Destination "$lab/Assets" -Recurse
}
if ($Archive) {
    Copy-Item -LiteralPath $archivePath -Destination "$lab/Packages/upe.tgz"
    $manifest.dependencies[$id] = "file:upe.tgz"
} else {
    $manifest.dependencies[$id] = "file:../../../Packages/$id"
}
$manifest.testables = @($id)
$manifest | ConvertTo-Json -Depth 20 | Set-Content "$lab/Packages/manifest.json" -Encoding utf8NoBOM
Set-Content -LiteralPath "$lab/Library/UpeTestLab" -Value 'UPE disposable lab'
Write-Output $lab
