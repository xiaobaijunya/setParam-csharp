# NativeAOT 发布（HANDOFF §2 / §10 / §15 T1）
#
# 用法：
#   pwsh scripts/publish-aot.ps1                 # win-x64，输出到 publish-aot\
#   pwsh scripts/publish-aot.ps1 -Runtime linux-x64
#
# 注意：PublishAot 只在发布时开启，不要写进 csproj（否则普通 build 的 runtimeconfig
# 也会带 IsDynamicCodeSupported=false，JIT 启动计时与反射行为都会被污染）。

param(
    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "publish-aot\$Runtime"

dotnet publish (Join-Path $root 'src\SetParam.App\SetParam.App.csproj') `
    -c $Configuration `
    -r $Runtime `
    -p:PublishAot=true `
    -o $out

if ($LASTEXITCODE -ne 0) {
    throw "AOT 发布失败（exit $LASTEXITCODE）"
}

Write-Host ''
Write-Host "AOT 产物：$out\setParam.exe"
Get-ChildItem $out | Sort-Object Length -Descending | Select-Object -First 5 Name, Length
