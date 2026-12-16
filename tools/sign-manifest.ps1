# 生成 update-manifest.json 并用本机私钥签名。私钥绝不进仓库；公钥内置于 UpdateTrust.PublicKeyXml。
param(
    [Parameter(Mandatory=$true)][string]$Dist,
    [Parameter(Mandatory=$true)][string]$Version,
    [Parameter(Mandatory=$true)][string]$Key,
    [string]$Notes = ""
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Key)) { throw "Sign key not found: $Key" }
$channel = 'stable'
if ($Version -match '-') { $channel = 'preview' }
$artifacts = Get-ChildItem -LiteralPath $Dist -File | Where-Object { $_.Name -like "TuckDock-$Version-*" -and ($_.Extension -eq '.zip' -or $_.Extension -eq '.exe') }
$assets = @()
foreach ($a in $artifacts) {
    $hash = (Get-FileHash -LiteralPath $a.FullName).Hash.ToLowerInvariant()
    $url = "https://github.com/theGu218/TuckDock/releases/download/v$Version/" + $a.Name
    $assets += @{ name = $a.Name; url = $url; size = $a.Length; sha256 = $hash }
}
$manifest = @{ version = $Version; channel = $channel; notes = $Notes; assets = $assets } | ConvertTo-Json -Depth 5
$manifestPath = Join-Path $Dist 'update-manifest.json'
[IO.File]::WriteAllText($manifestPath, $manifest, [Text.UTF8Encoding]::new($false))
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.FromXmlString((Get-Content -LiteralPath $Key -Raw))
$bytes = [IO.File]::ReadAllBytes($manifestPath)
$sig = $rsa.SignData($bytes, [System.Security.Cryptography.SHA256]::Create())
[IO.File]::WriteAllText((Join-Path $Dist 'update-manifest.json.sig'), [Convert]::ToBase64String($sig))
Write-Output 'MANIFEST SIGNED: update-manifest.json + .sig'
