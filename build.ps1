# Chronicon 工具箱 —— 构建脚本（.NET Framework 4.0）
# 用法：
#   powershell -ExecutionPolicy Bypass -File build.ps1            编译 Release 到 dist\ChroniconTool.exe
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Clean     先清理 obj 再编译
param(
    [switch]$Clean
)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

if ($Clean) {
    foreach ($p in @("$root\obj", "$root\bin")) {
        if (Test-Path $p) { Remove-Item -Recurse -Force $p }
    }
}

$msbuild = $null
foreach ($p in @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe"
)) {
    if (Test-Path $p) { $msbuild = $p; break }
}

if ($msbuild) {
    Write-Host "使用 MSBuild 编译：$msbuild"
    & $msbuild "$root\ChroniconToolbox.csproj" /nologo /v:minimal /p:Configuration=Release
    if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
} else {
    # 没有 MSBuild 时退回 csc 直接编译（递归收集源码）
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $csc)) { throw "未找到 csc.exe / MSBuild.exe，无法编译。" }
    Write-Host "使用 csc 编译：$csc"
    $sources = Get-ChildItem -Recurse -File "$root\src\*.cs" | ForEach-Object { $_.FullName }
    $cscArgs = @(
        '/nologo', '/target:winexe', '/platform:x64', '/optimize+',
        "/out:$root\dist\ChroniconTool.exe",
        "/win32icon:$root\src\Resources\app.ico",
        "/win32manifest:$root\src\Resources\app.manifest",
        "/resource:$root\src\Resources\itemdb.tsv,itemdb.tsv",
        "/resource:$root\src\Resources\itemicons.png,itemicons.png",
        '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll'
    ) + $sources
    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
}

$exe = "$root\dist\ChroniconTool.exe"
if (-not (Test-Path $exe)) { throw "未生成 $exe" }
$info = Get-Item $exe
Write-Host ("完成：" + $info.FullName + "  " + $info.Length + " 字节")
