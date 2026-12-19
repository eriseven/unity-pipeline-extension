param(
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][string]$Project,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
$dir=(New-Item -ItemType Directory -Path $Output).FullName
$lab=(Resolve-Path -LiteralPath $Project).Path
if (!(Test-Path "$lab/Library/UpeTestLab")) { throw 'Idle disposable lab required' }
$editor=(Get-Content "$lab/Library/Pipeline/.unity-pipeline-port" -Raw | ConvertFrom-Json).pid
$versions=[ordered]@{baseline=(Resolve-Path $Baseline).Path; candidate=(Resolve-Path $Candidate).Path}
$versions.Values | Get-FileHash | Export-Csv "$dir/inputs.csv"
@([Environment]::OSVersion.VersionString, $env:PROCESSOR_IDENTIFIER,
    "logical=$([Environment]::ProcessorCount) pid=$editor", (Get-Date -Format o)) | Set-Content "$dir/machine.txt"

function Measure-Invocation($version,$operation,$iteration) {
    $info=[Diagnostics.ProcessStartInfo]::new($versions[$version])
    $info.RedirectStandardOutput=$true
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.ArgumentList.Add($operation)
    $info.ArgumentList.Add('--json')
    if ($operation -eq 'list') {
        $info.ArgumentList.Add('--project-path')
        $info.ArgumentList.Add($lab)
    }
    $peak=0L
    $watch=[Diagnostics.Stopwatch]::StartNew()
    $p=[Diagnostics.Process]::Start($info)
    try {
        $read=$p.StandardOutput.ReadToEndAsync()
        while (!$p.WaitForExit(5)) {
            if ($watch.Elapsed.TotalSeconds -gt 15) { $p.Kill($true); throw 'Benchmark timeout' }
            $p.Refresh()
            try { $peak=[Math]::Max($peak,$p.PeakWorkingSet64) }
            catch { if (!$p.HasExited) { throw } }
        }
        $watch.Stop()
        $obj=$read.Result | ConvertFrom-Json
        if ($p.ExitCode -or $obj.status -ne 'ok' -or $obj.backend -ne 'windows-uia' -or
            ($operation -eq 'list' -and ($obj.target.pid -ne $editor -or $obj.dialogs.Count -ne 0))) {
            throw "Invalid $version $operation $iteration exit $($p.ExitCode) $($obj.code)"
        }
        [pscustomobject]@{Version=$version;Operation=$operation;Iteration=$iteration
            Ms=[math]::Round($watch.Elapsed.TotalMilliseconds,3);ParentPeak=$peak}
    } finally { $p.Dispose() }
}
foreach ($op in 'doctor','list') {
    $n=if ($op -eq 'doctor') {100} else {30}
    foreach ($i in 0..$n) {
        foreach ($version in $versions.Keys) {
            Measure-Invocation $version $op $i | Export-Csv "$dir/raw.csv" -Append
        }
    }
}
$all=Import-Csv "$dir/raw.csv"
$summary=foreach ($group in $all | Group-Object Version,Operation) {
    $warm=@($group.Group | Select-Object -Skip 1 | ForEach-Object { [double]$_.Ms } | Sort-Object)
    [pscustomobject]@{Name=$group.Name;First=$group.Group[0].Ms;Warm=$warm.Count
        P50=$warm[[int][math]::Ceiling($warm.Count*.5)-1]
        P95=$warm[[int][math]::Ceiling($warm.Count*.95)-1]
        ParentPeak=($group.Group | Measure-Object ParentPeak -Maximum).Maximum}
}
$summary | Export-Csv "$dir/summary.csv"
$summary
foreach ($op in 'doctor','list') {
    $old=($summary | Where-Object Name -eq "baseline, $op").P95
    $new=($summary | Where-Object Name -eq "candidate, $op").P95
    if (!$old -or !$new -or $new -gt 1.1*$old) { throw "Review p95 $op" }
}
