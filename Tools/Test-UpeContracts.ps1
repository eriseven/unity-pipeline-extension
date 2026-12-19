param([string]$Directory = "$PSScriptRoot/../contracts/v1")
$ErrorActionPreference = 'Stop'
$required = @('list','query','set','click','dialog-list','dialog-answer','dialog-error',
    'dialog-list.macos','dialog-error.macos')
foreach ($name in $required) {
    $schema = Join-Path $Directory ($name.Split('.')[0] + '.schema.json')
    $example = Join-Path $Directory "$name.example.json"
    $json = Get-Content -LiteralPath $example -Raw
    if (!(Test-Json -Json $json -SchemaFile $schema)) { throw $example }
    Write-Output "PASS $name"
}
