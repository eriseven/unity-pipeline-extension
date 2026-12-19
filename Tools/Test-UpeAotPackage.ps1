param([Parameter(Mandatory)][string]$Package, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory -Path $Output).FullName
$source=(Resolve-Path -LiteralPath $Package).Path
$test="$PSScriptRoot/Test-UpePackage.ps1"
& $test -WindowsAot -Package $source
foreach ($case in 'version','notices','checksum','backend') {
    $parent=(New-Item -ItemType Directory -Path "$dir/$case").FullName
    Copy-Item -LiteralPath $source -Destination $parent -Recurse
    $copy=Join-Path $parent (Split-Path $source -Leaf)
    $win="$copy/Tools~/win-x64"
    $exe="$win/unity-dialog.exe"
    $reason=switch($case) {
        'version' {
            # Change only the fixture's product version, then give it a matching digest.
            $version=(Get-Content "$copy/package.json" -Raw |ConvertFrom-Json).version
            $bytes=[IO.File]::ReadAllBytes($exe)
            $text=[Text.Encoding]::Unicode.GetString($bytes)
            $match=[regex]::Match($text,'ProductVersion\x00+('+[regex]::Escape($version)+')')
            if (!$match.Success){throw 'No version resource'}
            $bytes[2*$match.Groups[1].Index]=[byte][char]'9'
            [IO.File]::WriteAllBytes($exe,$bytes)
            (Get-FileHash $exe).Hash |Set-Content "$exe.sha256"
            'ProductVersion must match'
        }
        'notices' {
            Get-Content "$source/Tools~/win-x64/ThirdPartyNotices.txt" |
                Where-Object {$_ -notmatch '^Microsoft\.DotNet\.ILCompiler '} |Set-Content "$win/ThirdPartyNotices.txt"
            'Missing AOT notices'
        }
        'checksum' { 'invalid' |Set-Content "$exe.sha256"; 'failed SHA-256' }
        'backend' { 'Desktop notices missing' }
    }
    $rejected=$false
    try { & $test -Package $copy -WindowsAot:($case -ne 'backend') }
    catch {
        if (!$_.Exception.Message.Contains($reason)) { throw }
        $rejected=$true
    }
    if (!$rejected) { throw "Accepted bad $case" }
    "PASS rejected $case ($reason)"
}
