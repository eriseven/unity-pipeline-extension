# Creates a disposable Unity project with a local package reference.
param([ValidatePattern('^UpeLab[A-Za-z0-9]*$')][string]$Name='UpeLab', [string]$Archive)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$lab = Join-Path $root "Library/$Name"
if (Test-Path -LiteralPath $lab) { throw "Lab already exists: $lab" }
New-Item -ItemType Directory -Path "$lab/Packages","$lab/Library" | Out-Null
foreach ($item in 'Assets','ProjectSettings') {
    Copy-Item -LiteralPath "$root/$item" -Destination "$lab/$item" -Recurse
}
$id = 'com.local.unity-pipeline-extension'
$manifest = Get-Content "$root/Packages/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
if ($Archive) {
    Copy-Item -LiteralPath (Resolve-Path $Archive).Path -Destination "$lab/Packages/upe.tgz"
    $manifest.dependencies[$id] = "file:upe.tgz"
} else {
    $manifest.dependencies[$id] = "file:../../../Packages/$id"
}
$manifest.testables = @($id)
$manifest | ConvertTo-Json -Depth 20 | Set-Content "$lab/Packages/manifest.json" -Encoding utf8NoBOM
Set-Content -LiteralPath "$lab/Library/UpeTestLab" -Value 'UPE disposable lab'
Write-Output $lab
