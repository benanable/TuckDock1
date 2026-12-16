using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace TuckDock.Services;

internal sealed class UpdateAsset
{
    internal string Name = "";
    internal string Url = "";
    internal long Size;
    internal string Sha256 = "";
}

internal sealed class UpdateManifest
{
    internal string Version = "";
    internal string Channel = "";
    internal string Notes = "";
    internal List<UpdateAsset> Assets = new();

    internal static UpdateManifest? Parse(string json)
    {
        try
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
            var root = serializer.Deserialize<Dictionary<string, object>>(json);
            if (root == null || !root.TryGetValue("version", out object? v)) return null;
            var manifest = new UpdateManifest { Version = v as string ?? "" };
            if (root.TryGetValue("channel", out object? c)) manifest.Channel = c as string ?? "";
            if (root.TryGetValue("notes", out object? n)) manifest.Notes = n as string ?? "";
            if (root.TryGetValue("assets", out object? a) && a is System.Collections.ArrayList list)
            {
                foreach (var item in list.OfType<Dictionary<string, object>>())
                {
                    manifest.Assets.Add(new UpdateAsset
                    {
                        Name = item.TryGetValue("name", out object? x) ? x as string ?? "" : "",
                        Url = item.TryGetValue("url", out object? y) ? y as string ?? "" : "",
                        Size = item.TryGetValue("size", out object? z) && z is long l ? l : Convert.ToInt64(z ?? 0),
                        Sha256 = item.TryGetValue("sha256", out object? h) ? h as string ?? "" : "",
                    });
                }
            }
            return manifest.Version.Length > 0 ? manifest : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException)
        {
            LogService.Warn("更新清单解析失败：" + ex.Message);
            return null;
        }
    }
}

/// <summary>更新信任根：内置公钥验签清单。公钥为空表示尚未建立签名体系，只允许检查与手动下载。</summary>
internal static class UpdateTrust
{
    // 正式发布前由 tools/make-update-key.ps1 生成密钥对后填入公钥；私钥离线保存，绝不进仓库。
    internal const string PublicKeyXml = "";

    internal static bool SigningReady => PublicKeyXml.Length > 0;

    internal static bool Verify(byte[] manifestBytes, string signatureBase64, string publicKeyXml)
    {
        try
        {
            using var rsa = new RSACryptoServiceProvider();
            rsa.FromXmlString(publicKeyXml);
            byte[] signature = Convert.FromBase64String(signatureBase64);
            return rsa.VerifyData(manifestBytes, SHA256.Create(), signature);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            LogService.Warn("更新清单验签失败：" + ex.Message);
            return false;
        }
    }

    internal static string Sha256Hex(byte[] data)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2")));
    }
}
