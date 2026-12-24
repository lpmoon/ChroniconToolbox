# Chronicon 工具箱 —— 单元测试脚本（.NET Framework 4.0，无第三方依赖）
# 用法：
#   powershell -ExecutionPolicy Bypass -File test.ps1            编译并运行全部用例
#   powershell -ExecutionPolicy Bypass -File test.ps1 -NoBuild   跳过编译，直接运行上次的测试程序
param(
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root "tests\ChroniconToolbox.Tests.csproj"
$exe = Join-Path $root "tests\bin\ChroniconToolbox.Tests.exe"

if (-not $NoBuild) {
    $msbuild = $null
    foreach ($p in @(
        "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe",
        "C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe"
    )) {
        if (Test-Path $p) { $msbuild = $p; break }
    }
    if (-not $msbuild) { throw "未找到 MSBuild.exe，无法编译测试工程。" }
    Write-Host "编译测试工程：$proj"
    & $msbuild $proj /nologo /v:minimal /p:Configuration=Release
    if ($LASTEXITCODE -ne 0) { throw "测试工程编译失败，退出码 $LASTEXITCODE" }
}

if (-not (Test-Path $exe)) { throw "未找到测试程序 $exe，请先不带 -NoBuild 运行一次。" }
& $exe
exit $LASTEXITCODE
