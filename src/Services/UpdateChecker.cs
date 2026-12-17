using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace TuckDock.Services;

internal sealed class UpdateAsset
{
    internal string Name = "";
    internal string Url = "";
    internal long Size;
    internal string Sha256 = "";
}

internal sealed class ReleaseInfo
{
    internal string Tag = "";
    internal bool Prerelease;
    internal string Notes = "";
    internal List<UpdateAsset> Assets = new();
}

/// <summary>读取 GitHub Releases 列表（/releases/latest 排除预发布，故读列表自行筛选）。</summary>
internal static class UpdateChecker
{
    internal static string CurrentVersion
    {
        get
        {
            var info = typeof(UpdateChecker).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion;
            return info.Split('+')[0];
        }
    }

    private const string Api = "https://api.github.com/repos/benanable/TuckDock1/releases?per_page=30";

    internal static async Task<List<ReleaseInfo>?> FetchAsync()
    {
        try
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls13;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TuckDock-Updater");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            string json = await http.GetStringAsync(Api);
            return ParseReleases(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            LogService.Warn("检查更新失败（静默降级）：" + ex.Message);
            return null;
        }
    }

    internal static List<ReleaseInfo> ParseReleases(string json)
    {
        var result = new List<ReleaseInfo>();
        var serializer = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        var list = serializer.Deserialize<System.Collections.ArrayList>(json);
        if (list == null) return result;
        foreach (var item in list.OfType<Dictionary<string, object>>())
        {
            if (item.TryGetValue("draft", out object? d) && d is bool db && db) continue;
            string tag = item.TryGetValue("tag_name", out object? t) ? t as string ?? "" : "";
            if (tag.Length == 0) continue;
            var release = new ReleaseInfo
            {
                Tag = tag,
                Prerelease = item.TryGetValue("prerelease", out object? p) && p is bool pb && pb,
                Notes = item.TryGetValue("body", out object? b) ? b as string ?? "" : "",
            };
            if (item.TryGetValue("assets", out object? a) && a is System.Collections.ArrayList assets)
            {
                foreach (var asset in assets.OfType<Dictionary<string, object>>())
                {
                    release.Assets.Add(new UpdateAsset
                    {
                        Name = asset.TryGetValue("name", out object? n) ? n as string ?? "" : "",
                        Url = asset.TryGetValue("browser_download_url", out object? u) ? u as string ?? "" : "",
                        Size = asset.TryGetValue("size", out object? s) ? Convert.ToInt64(s ?? 0) : 0,
                    });
                }
            }
            result.Add(release);
        }
        return result;
    }

    /// <summary>通道筛选 + 取最新：channel 0 仅正式版，1 含预发布。纯函数部分便于单测。</summary>
    internal static ReleaseInfo? SelectLatest(List<ReleaseInfo> releases, int channel, string currentVersion)
    {
        ReleaseInfo? best = null;
        foreach (var release in releases)
        {
            bool prerelease = release.Prerelease || VersionCompare.IsPrerelease(release.Tag);
            if (channel == 0 && prerelease) continue;
            if (VersionCompare.Compare(release.Tag, currentVersion) <= 0) continue;
            if (best == null || VersionCompare.Compare(release.Tag, best.Tag) > 0) best = release;
        }
        return best;
    }
}
