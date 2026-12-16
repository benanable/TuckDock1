param([Parameter(Mandatory=$true)][string]$Exe)
# Preview 9 更新器端到端：便携替换+就绪握手（成功）、无就绪超时回退（失败）。隔离 APPDATA，不动真实数据与系统界面。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Join-Path ([IO.Path]::GetTempPath()) ('TuckDock-upd-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
$oldAppData = $env:APPDATA
$env:APPDATA = Join-Path $root 'appdata'
[void][IO.Directory]::CreateDirectory($env:APPDATA)
$script:errors = [Collections.ArrayList]::new()
function Confirm-Upd($ok, $msg) { if ($ok) { "PASS $msg" } else { "FAIL $msg"; [void]$script:errors.Add($msg) } }
$updater = Join-Path (Split-Path $Exe) 'TuckDock.Updater.exe'
$stub = Join-Path (Split-Path $Exe) '..\..\..\deepseek_harness\desktop\tuckdock\tests\bin\TuckDock.Tests.exe'
if (!(Test-Path $stub)) { $stub = Join-Path (Get-Location) 'tests\bin\TuckDock.Tests.exe' }
try {
    # --- 成功路径 ---
    $target = Join-Path $root 'ok-target'; [void][IO.Directory]::CreateDirectory($target)
    Copy-Item $Exe (Join-Path $target 'TuckDock.exe')
    [IO.File]::WriteAllText((Join-Path $target 'TuckDock.exe.config'), '<?xml version="1.0"?><!--OLD--><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
    $staged = Join-Path $root 'ok-staged'; [void][IO.Directory]::CreateDirectory($staged)
    $src = Join-Path $root 'ok-src'; [void][IO.Directory]::CreateDirectory($src)
    Copy-Item $Exe (Join-Path $src 'TuckDock.exe')
    [IO.File]::WriteAllText((Join-Path $src 'TuckDock.exe.config'), '<?xml version="1.0"?><!--NEW--><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
    $zip = Join-Path $staged 'portable.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($src, $zip)
    $ready = Join-Path $staged 'ready.flag'
    $argsOk = @{ pid = 999999; mode = 'portable'; targetDir = $target; stagedDir = $staged; packagePath = $zip; readyFile = $ready; tag = 'v9.9.9-ok' } | ConvertTo-Json
    [IO.File]::WriteAllText((Join-Path $staged 'args.json'), $argsOk)
    $p = Start-Process -FilePath $updater -ArgumentList ('"' + (Join-Path $staged 'args.json') + '"') -PassThru -WindowStyle Hidden
    if (!$p.WaitForExit(60000)) { $p.Kill(); throw '成功路径超时' }
    Confirm-Upd ($p.ExitCode -eq 0) 'Updater exits 0 on ready handshake'
    Confirm-Upd ([IO.File]::ReadAllText((Join-Path $target 'TuckDock.exe.config')) -match '<!--NEW-->') 'Whitelist file replaced'
    Confirm-Upd (!(Test-Path (Join-Path $staged 'backup'))) 'Backup cleaned after success'
    Get-Process TuckDock -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$root*" } | Stop-Process -Force
    # --- 失败路径：stub 不写就绪 ---
    $target2 = Join-Path $root 'fail-target'; [void][IO.Directory]::CreateDirectory($target2)
    Copy-Item $stub (Join-Path $target2 'TuckDock.exe')
    [IO.File]::WriteAllText((Join-Path $target2 'TuckDock.exe.config'), '<?xml version="1.0"?><!--OLD2--><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
    $staged2 = Join-Path $root 'fail-staged'; [void][IO.Directory]::CreateDirectory($staged2)
    $src2 = Join-Path $root 'fail-src'; [void][IO.Directory]::CreateDirectory($src2)
    Copy-Item $stub (Join-Path $src2 'TuckDock.exe')
    [IO.File]::WriteAllText((Join-Path $src2 'TuckDock.exe.config'), '<?xml version="1.0"?><!--NEW2--><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
    $zip2 = Join-Path $staged2 'portable.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($src2, $zip2)
    $argsFail = @{ pid = 999999; mode = 'portable'; targetDir = $target2; stagedDir = $staged2; packagePath = $zip2; readyFile = (Join-Path $staged2 'ready.flag'); tag = 'v9.9.9-fail' } | ConvertTo-Json
    [IO.File]::WriteAllText((Join-Path $staged2 'args.json'), $argsFail)
    $p2 = Start-Process -FilePath $updater -ArgumentList ('"' + (Join-Path $staged2 'args.json') + '"') -PassThru -WindowStyle Hidden
    if (!$p2.WaitForExit(90000)) { $p2.Kill(); throw '失败路径超时' }
    Confirm-Upd ($p2.ExitCode -eq 1) 'Updater exits 1 when new version never ready'
    Confirm-Upd ([IO.File]::ReadAllText((Join-Path $target2 'TuckDock.exe.config')) -match '<!--OLD2-->') 'Rollback restores old whitelist files'
    Confirm-Upd ((Test-Path (Join-Path $staged2 'failed.txt')) -and ([IO.File]::ReadAllText((Join-Path $staged2 'failed.txt')) -eq 'v9.9.9-fail')) 'Failed version recorded'
    if ($script:errors.Count) { throw ("FAILED: " + $script:errors.Count) }
    'UPDATE OK'
} finally {
    $env:APPDATA = $oldAppData
    Get-Process | Where-Object { $_.Path -like "$root*" } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
    for ($i = 0; $i -lt 5; $i++) {
        try { [IO.Directory]::Delete($root, $true); break } catch { Start-Sleep -Milliseconds 600 }
    }
}
