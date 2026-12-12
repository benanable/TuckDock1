# GlassProbe 一键复现脚本：编译 → 运行 → 输出路径
# 产物：probe\glass\out\report.txt 与 out\shots\*.png
# 注意：运行时会短暂全屏置顶一块自绘背景画布（约 20 秒），截屏区域只在画布内部，不含桌面内容。
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $root 'out'

Push-Location $root
try {
    dotnet build "$root\GlassProbe.csproj" -c Release -v minimal
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

    if (Test-Path $out) { Remove-Item $out -Recurse -Force }

    $exe = Join-Path $root 'bin\GlassProbe.exe'
    if (-not (Test-Path $exe)) { throw "GlassProbe.exe not found: $exe" }

    $stdout = Join-Path $env:TEMP 'glassprobe-stdout.txt'
    $stderr = Join-Path $env:TEMP 'glassprobe-stderr.txt'
    $p = Start-Process -FilePath $exe -ArgumentList $out -WorkingDirectory $root -PassThru `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr

    if (-not $p.WaitForExit(120000)) {
        $p.Kill()
        throw 'GlassProbe did not exit within 120s (killed)'
    }
    $p.Refresh()  # Start-Process 返回的对象有时读不到 ExitCode，刷新一次

    $report = Join-Path $out 'report.txt'
    if (-not (Test-Path $report)) {
        $err = if (Test-Path $stderr) { Get-Content $stderr -Raw } else { '(no stderr)' }
        throw "GlassProbe 未产出 report.txt（ExitCode=$($p.ExitCode)）。stderr: $err"
    }

    $shots = Get-ChildItem (Join-Path $out 'shots') -Filter *.png
    Write-Output "REPORT: $report"
    Write-Output "SHOTS:  $($shots.Count) files -> $(Join-Path $out 'shots')"
}
finally {
    Pop-Location
}
