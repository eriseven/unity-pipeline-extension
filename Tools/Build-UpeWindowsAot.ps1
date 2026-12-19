#requires -Version 7.3
param(
    [Parameter(Mandatory)][string]$Output,
    [ValidateSet('Debug','Release')][string]$Configuration='Release',
    [ValidateSet('Default','Size')][string]$Optimization='Size',
    [ValidateSet('Minimal','Cli','ReadOnly','Full')][string]$Stage='Full'
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') { throw 'Requires Windows x64' }
$dir = (New-Item -ItemType Directory -Path $Output).FullName
$project = "$PSScriptRoot/UnityDialog/src/Cli/Cli.csproj"
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'MSVC x64 tools required' }
# Inherit toolchain settings only in child processes.
$vars = @{}
& cmd.exe /d /c "call `"$vs\Common7\Tools\VsDevCmd.bat`" -no_logo -arch=x64 -host_arch=x64 >nul && set" | ForEach-Object {
    if ($_ -match '^([^=]+)=(.*)$') { $vars[$Matches[1]]=$Matches[2] }
}
if ($LASTEXITCODE -or !$vars.VCToolsInstallDir -or !$vars.WindowsSDKVersion) { throw 'Missing VC or Windows SDK' }
$bin = "$($vars.VCToolsInstallDir)bin\Hostx64\x64"
function Invoke-BuildStep([string]$tool,[string[]]$parameters,[string]$log,[int]$seconds=120) {
    $info = [Diagnostics.ProcessStartInfo]::new($tool)
    $info.UseShellExecute=$false
    $info.WorkingDirectory=$dir
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    foreach ($arg in $parameters) { $info.ArgumentList.Add($arg) }
    foreach ($k in $vars.Keys) { $info.Environment[$k]=$vars[$k] }
    $p = [Diagnostics.Process]::Start($info)
    try {
        $stdout=$p.StandardOutput.ReadToEndAsync()
        $stderr=$p.StandardError.ReadToEndAsync()
        if (!$p.WaitForExit($seconds*1000)) { $p.Kill($true); throw "$tool timeout" }
        $lines = $stdout.Result + $stderr.Result
        $lines | Set-Content "$dir/$log"
        if ($p.ExitCode) { throw "$tool exit $($p.ExitCode) $lines" }
        if ($log -eq 'publish.log' -or $lines -match 'warning') { Write-Host $lines }
    } finally { $p.Dispose() }
}
$opts = @('-p:PublishAot=true','-p:IlcGenerateMapFile=true','-p:UseSharedCompilation=false')
if ($Optimization -eq 'Size') { $opts+='-p:OptimizationPreference=Size' }
if ($Stage -eq 'Minimal') {
    $project = "$dir/Minimal.csproj"
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><AssemblyName>unity-dialog</AssemblyName></PropertyGroup></Project>' | Set-Content $project
    'System.Console.WriteLine("minimal");' | Set-Content "$dir/Program.cs"
} else {
    $opts+=@('-p:UpeWindowsAot=true',"-p:UpeStage=$Stage")
    if ($Stage -ne 'Cli') {
        $flags = if ($Configuration -eq 'Release') { '/O1' } else { '/Od' }
        $flags = @($flags)
        if ($Configuration -eq 'Debug') { $flags += '/DUPE_TEST_BUTTONS' }
        if ($Stage -eq 'Full') { $flags += '/DUPE_ACTIONS' }
        $native = "$PSScriptRoot/UnityDialog/native/Windows/Upe.cpp"
        Invoke-BuildStep "$bin/cl.exe" (@('/nologo','/std:c++17','/EHsc','/MT','/Z7','/W4','/WX','/c',$native)+$flags) 'cl.log'
        Invoke-BuildStep "$bin/lib.exe" @('/nologo','/OUT:UpeWinNative.lib','Upe.obj') 'lib.log'
        $opts+="-p:UpeWinNativeLib=$dir\UpeWinNative.lib"
    }
}
Invoke-BuildStep (Get-Command dotnet.exe).Source (@('publish',$project,'-c',$Configuration,'-r','win-x64','--artifacts-path',"$dir/build",'-m:1','-o',"$dir/publish")+$opts) 'publish.log' 420
$exe = "$dir/publish/unity-dialog.exe"
Invoke-BuildStep "$bin/dumpbin.exe" @('/imports',$exe) 'imports.txt'
Invoke-BuildStep $exe @('doctor','--json') 'doctor.json' 15
$imports = Get-Content "$dir/imports.txt" | Where-Object { $_ -match '^\s+\S+\.dll\s*$' } | ForEach-Object Trim
if (!$imports -or $imports -match 'vcruntime|msvcp|UpeWinNative|coreclr|hostfxr') { throw "Unexpected imports $imports" }
Compress-Archive -LiteralPath $exe -DestinationPath "$dir/size.zip"
$result = [ordered]@{
    Stage=$Stage; Configuration=$Configuration; Optimization=$Optimization
    Toolset=$vars.VCToolsVersion; SDK=$vars.WindowsSDKVersion
    Bytes=(Get-Item $exe).Length; Compressed=(Get-Item "$dir/size.zip").Length
    SHA256=(Get-FileHash $exe).Hash; ProductVersion=(Get-Item $exe).VersionInfo.ProductVersion
    Imports=$imports
}
$result | ConvertTo-Json | Set-Content "$dir/build.json"
[pscustomobject]$result
