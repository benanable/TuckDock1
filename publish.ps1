# Package only distribution files. Never remove an existing user's folder.
# 用法: .\publish.ps1 [-SignKey <私钥xml路径>] [-Notes <更新说明>]
param([string]$SignKey, [string]$Notes = "")
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$output = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { Join-Path $root 'bin' }
$exe = Join-Path $output 'TuckDock.exe'
$updater = Join-Path $output 'TuckDock.Updater.exe'
$csproj = [xml](Get-Content -LiteralPath (Join-Path $root 'TuckDock.csproj') -Raw -Encoding UTF8)
$version = $csproj.Project.PropertyGroup.Version
$fileVersion = $csproj.Project.PropertyGroup.FileVersion
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion.Split('+')[0] -ne $version) {
    throw "Expected $version. Rebuild before packaging."
}
if (!(Test-Path -LiteralPath $updater)) { throw 'TuckDock.Updater.exe missing. Run build.ps1 first.' }
$iss = Get-Content -LiteralPath (Join-Path $root 'installer.iss') -Raw
if (!$iss.Contains('#define AppVersion "' + $version + '"')) { throw 'Installer version differs from project version.' }
if (!$iss.Contains('#define NumericVersion "' + $fileVersion + '"')) { throw 'Installer numeric version differs from project FileVersion.' }
$dist = Join-Path $root 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$zip = Join-Path $dist ("TuckDock-$version-portable.zip")
$files = @($exe, ($exe + '.config'), $updater, (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE'))
Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP contents.' }
    foreach ($file in $files) {
        $stream = $archive.GetEntry([IO.Path]::GetFileName($file)).Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
                throw "ZIP verification failed for $file"
            }
        } finally { $stream.Dispose() }
    }
} finally { $archive.Dispose() }
Write-Output "ZIP OK: $zip ($($files.Count) files verified)"

# SHA-256 清单：覆盖本版本全部产物（含安装包，若已编译）。
$artifacts = Get-ChildItem -LiteralPath $dist -File | Where-Object { $_.Name -like "TuckDock-$version-*" -and $_.Extension -in @('.zip', '.exe') }
$sums = Join-Path $dist 'SHA256SUMS.txt'
$lines = foreach ($a in $artifacts) { (Get-FileHash -LiteralPath $a.FullName).Hash.ToLowerInvariant() + '  ' + $a.Name }
Set-Content -LiteralPath $sums -Value $lines -Encoding UTF8
Write-Output "SHA256 OK: $sums ($($artifacts.Count) artifacts)"

# 可选：生成并签名更新清单（逻辑在 tools/sign-manifest.ps1）。私钥只在本机，绝不进仓库。
if ($SignKey) {
    & (Join-Path $root 'tools\sign-manifest.ps1') -Dist $dist -Version $version -Key $SignKey -Notes $Notes
}
