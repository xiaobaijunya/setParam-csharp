# 启动计时基准（HANDOFF §4 / §15 T1）
#
# 用法：
#   pwsh scripts/measure-startup.ps1                      # 跑 Debug JIT
#   pwsh scripts/measure-startup.ps1 -Configuration Release
#   pwsh scripts/measure-startup.ps1 -ExePath <publish>\setParam.exe   # 跑 AOT
#
# 每次启动由程序内部计时：Main 第一行 → 首帧 Window.Render 完成。
# 本脚本额外记录进程墙钟（含 .NET 宿主启动），20 次取 P95。

param(
    [string]$Configuration = 'Debug',
    [string]$ExePath,
    [int]$Runs = 20,
    [int]$WarmupRuns = 3
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $ExePath) {
    $ExePath = Join-Path $root "src\SetParam.App\bin\$Configuration\net10.0\setParam.exe"
}
if (-not (Test-Path $ExePath)) {
    throw "找不到可执行文件：$ExePath（先 dotnet build -c $Configuration）"
}

$log = Join-Path ([System.IO.Path]::GetTempPath()) "setparam-startup-bench.log"
Remove-Item $log -ErrorAction SilentlyContinue

function Invoke-OneRun {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $ExePath -ArgumentList @('--benchmark-startup', '--startup-log', $log) -PassThru
    if (-not $p.WaitForExit(30000)) {
        $p.Kill()
        throw "启动超时（>30s）：$ExePath"
    }
    $sw.Stop()
    if ($p.ExitCode -ne 0) {
        throw "进程退出码 $($p.ExitCode)"
    }
    return $sw.Elapsed.TotalMilliseconds
}

function Get-Percentile([double[]]$values, [double]$p) {
    $sorted = $values | Sort-Object
    $idx = [Math]::Ceiling($p * $sorted.Count) - 1
    if ($idx -lt 0) { $idx = 0 }
    return $sorted[$idx]
}

Write-Host "Exe: $ExePath"
Write-Host "预热 $WarmupRuns 次，正式 $Runs 次 ..."

for ($i = 0; $i -lt $WarmupRuns; $i++) { [void](Invoke-OneRun) }

$wall = @()
for ($i = 0; $i -lt $Runs; $i++) {
    $wall += Invoke-OneRun
    Write-Progress -Activity '启动基准' -Status "$($i + 1)/$Runs" -PercentComplete (($i + 1) * 100 / $Runs)
}

# 程序内部打点（LastWriteTime 之前的整份日志包含预热，这里全部读入后取最后 $Runs 条）
$lines = Get-Content $log | Where-Object { $_ -match 'first_frame_ms=(\d+)' }
$internal = @()
foreach ($line in $lines | Select-Object -Last $Runs) {
    if ($line -match 'first_frame_ms=(\d+)') { $internal += [double]$Matches[1] }
}
$modes = ($lines | Select-Object -Last 1) -replace '.*mode=(\w+).*', '$1'

$report = [pscustomobject]@{
    Mode        = $modes
    Runs        = $Runs
    FirstFrame  = [pscustomobject]@{
        Min    = ($internal | Measure-Object -Minimum).Minimum
        Median = Get-Percentile $internal 0.50
        P95    = Get-Percentile $internal 0.95
        Max    = ($internal | Measure-Object -Maximum).Maximum
    }
    WallClockMs = [pscustomobject]@{
        Min    = ($wall | Measure-Object -Minimum).Minimum
        Median = Get-Percentile $wall 0.50
        P95    = Get-Percentile $wall 0.95
        Max    = ($wall | Measure-Object -Maximum).Maximum
    }
}

$report | Format-List
Write-Host ''
Write-Host ("内部计时（Main→首帧）：P95 {0:N0} ms" -f $report.FirstFrame.P95)
Write-Host ("墙钟（含宿主启动）：  P95 {0:N0} ms" -f $report.WallClockMs.P95)
