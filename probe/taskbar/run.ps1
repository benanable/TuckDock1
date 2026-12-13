# TaskbarProbe 一键复现：编译 → 运行（隐藏任务栏 5 秒后自动恢复）→ 输出报告
# 重要：请在真实桌面双击或在普通 PowerShell 运行；AI 沙箱子进程为 Low 完整性，切换会被系统静默阻止。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $root 'out'
Push-Location $root
try {
    dotnet build "$root\TaskbarProbe.csproj" -c Release -v minimal
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    $exe = Join-Path $root 'bin\TaskbarProbe.exe'
    if (-not (Test-Path $exe)) { throw "TaskbarProbe.exe not found: $exe" }
    & $exe $out 5
    if ($LASTEXITCODE -ne 0) { throw "TaskbarProbe exited with $LASTEXITCODE" }
    Write-Output "REPORT: $(Join-Path $out 'report.txt')"
}
finally { Pop-Location }
