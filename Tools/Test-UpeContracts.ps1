param([string]$Directory = "$PSScriptRoot/../contracts/v1")
$ErrorActionPreference = 'Stop'
foreach ($schema in Get-ChildItem "$Directory/*.schema.json") {
    $example = $schema.FullName.Replace('.schema.json','.example.json')
    $json = Get-Content -LiteralPath $example -Raw
    if (!(Test-Json -Json $json -SchemaFile $schema.FullName)) { throw $example }
    Write-Output "PASS $($schema.Name)"
}
