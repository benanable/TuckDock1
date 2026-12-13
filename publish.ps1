# Package only distribution files. Never remove an existing user's folder.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$output = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { Join-Path $root 'bin' }
$exe = Join-Path $output 'TuckDock.exe'
$version = ([xml](Get-Content -LiteralPath (Join-Path $root 'TuckDock.csproj') -Raw -Encoding UTF8)).Project.PropertyGroup.Version
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion.Split('+')[0] -ne $version) {
    throw "Expected $version. Rebuild before packaging."
}
$definition = '#define AppVersion "' + $version + '"'
if (!(Select-String -LiteralPath (Join-Path $root 'installer.iss') -SimpleMatch -Pattern $definition)) {
    throw 'Installer version differs from project version.'
}
$dist = Join-Path $root 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$zip = Join-Path $dist ("TuckDock-$version-portable.zip")
$files = @($exe, ($exe + '.config'), (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE'))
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
