param([Parameter(Mandatory=$true)][string]$Exe,
      [Parameter(Mandatory=$true)][string[]]$Path)
# Run in STA with opaque, roughly square samples. Never launch the shortcuts.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$null = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe))
$failed = 0
foreach ($file in $Path) {
    $icon = [TuckDock.Services.IconService]::GetIcon($file)
    if (!$icon) { throw 'No icon returned' }
    $bitmap = [Windows.Media.Imaging.FormatConvertedBitmap]::new($icon, [Windows.Media.PixelFormats]::Bgra32, $null, 0)
    $w = $bitmap.PixelWidth
    $h = $bitmap.PixelHeight
    $data = [byte[]]::new(4*$w*$h)
    $bitmap.CopyPixels($data, 4*$w, 0)
    $left = $w
    $top = $h
    $right = $bottom = -1
    for ($i=3; $i -lt $data.Length; $i+=4) {
        if ($data[$i] -lt 16) { continue }
        $x = (($i-3)/4)%$w
        $y = [Math]::Floor(($i-3)/(4*$w))
        if ($x -lt $left) { $left=$x }
        if ($x -gt $right) { $right=$x }
        if ($y -lt $top) { $top=$y }
        if ($y -gt $bottom) { $bottom=$y }
    }
    $span = [Math]::Max([double]($right-$left+1), [double]($bottom-$top+1)) / [Math]::Max($w,$h)
    $ok = $span -ge .65 -and [Math]::Abs(($left+$right+1)/$w-1) -lt .20 -and [Math]::Abs(($top+$bottom+1)/$h-1) -lt .20
    if (!$ok) { $failed++ }
    if (![object]::ReferenceEquals($icon,[TuckDock.Services.IconService]::GetIcon($file))) { throw 'Cache miss' }
    "${w}x${h} bounds=$left,$top..$right,$bottom span=$([Math]::Round($span,2)) centeredAndFilled=$ok"
}
if ($failed) { throw "$failed images too small or off-center" }
