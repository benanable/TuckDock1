# TuckDock build script: compiles the WPF app with the system csc (.NET Framework 4.8).
# No .NET SDK is required on the target machine.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$gac = 'C:\Windows\Microsoft.NET\assembly'
$outDir = Join-Path $root 'bin'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function Find-GacAssembly([string]$name, [string]$arch) {
    $dir = Join-Path $gac $arch
    if (-not (Test-Path $dir)) { return $null }
    $f = Get-ChildItem (Join-Path $dir $name) -Recurse -Filter "$name.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($f) { return $f.FullName }
    return $null
}

$refs = @()
$pf = Find-GacAssembly 'PresentationFramework' 'GAC_MSIL'
$pc = Find-GacAssembly 'PresentationCore' 'GAC_64'
$wb = Find-GacAssembly 'WindowsBase' 'GAC_MSIL'
$sx = Find-GacAssembly 'System.Xaml' 'GAC_MSIL'
foreach ($r in @($pf, $pc, $wb, $sx)) {
    if ($r) { $refs += "/r:$r" }
}
if ($refs.Count -lt 4) { throw "Missing WPF reference assemblies" }

$sources = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter '*.cs' |
    ForEach-Object { $_.FullName }

$cscArgs = @(
    '/nologo',
    '/platform:x64',
    '/target:exe',
    '/codepage:65001',
    "/win32manifest:$(Join-Path $root 'src\app.manifest')",
    "/out:$outDir\TuckDock.exe"
) + $refs + $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}

$exe = Join-Path $outDir 'TuckDock.exe'
Write-Output "BUILD OK: $exe ($((Get-Item $exe).Length) bytes)"
