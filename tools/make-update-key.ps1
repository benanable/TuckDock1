# 生成更新签名密钥对。私钥保存到 -Out 私钥.xml（离线备份，绝不进仓库）；
# 输出的公钥 XML 填入 src/Services/UpdateManifest.cs 的 UpdateTrust.PublicKeyXml 后签名体系才就绪。
param([Parameter(Mandatory=$true)][string]$Out)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Out) { throw "拒绝覆盖已有私钥: $Out" }
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(2048)
Set-Content -LiteralPath $Out -Value $rsa.ToXmlString($true) -Encoding UTF8
Write-Output '私钥已保存（请离线备份多处）：' + $Out
Write-Output '公钥（填入 UpdateTrust.PublicKeyXml）：'
Write-Output $rsa.ToXmlString($false)
