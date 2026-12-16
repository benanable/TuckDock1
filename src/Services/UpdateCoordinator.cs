using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using TuckDock.Views;

namespace TuckDock.Services;

/// <summary>更新编排：检查、验签、下载、 staging、交接更新器并退出。签名体系就绪前只检查与手动下载。</summary>
internal sealed class UpdateCoordinator
{
    private readonly DockWindow _dock;
    internal ReleaseInfo? Pending;
    internal string? Status;

    internal UpdateCoordinator(DockWindow dock) { _dock = dock; }

    internal static string CurrentVersion
    {
        get
        {
            var info = typeof(UpdateCoordinator).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion;
            return info.Split('+')[0];
        }
    }

    internal static string UpdatesRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TuckDock", "Updates");

    internal async Task<ReleaseInfo?> CheckAsync(bool manual)
    {
        var settings = _dock.Settings;
        if (!manual && DateTime.UtcNow.Ticks - settings.LastUpdateCheckUtc < TimeSpan.TicksPerDay) return Pending;
        var releases = await UpdateChecker.FetchAsync();
        settings.LastUpdateCheckUtc = DateTime.UtcNow.Ticks;
        _dock.SavePreferences();
        if (releases == null) { Status = Strings.L("检查失败，稍后重试或手动检查。", "Check failed; retry later."); return null; }
        var latest = UpdateChecker.SelectLatest(releases, settings.UpdateChannel, CurrentVersion);
        if (latest != null && latest.Tag == settings.UpdateFailedVersion)
        {
            Status = Strings.L($"版本 {latest.Tag} 上次更新失败，已跳过自动重试。", $"Version {latest.Tag} failed before; auto retry skipped.");
            latest = null;
        }
        Pending = latest;
        Status = latest == null
            ? Strings.L("已是当前通道最新版本。", "Up to date on this channel.")
            : Strings.L($"发现新版本 {latest.Tag}。", $"New version {latest.Tag} available.");
        return latest;
    }

    /// <summary>空闲判定：自动安装避开全屏/拖动/菜单/未保存设置/弹窗。</summary>
    internal bool IdleEnough =>
        !_dock.AutoHide.ContactOverride() && _dock.Settings.SaveError == null &&
        !System.Windows.Application.Current.Windows.Cast<System.Windows.Window>()
            .Any(w => w.IsVisible && w is SettingsWindow or FolderWindow or SearchWindow or AppCenterWindow or ImportPreviewWindow);

    internal async Task<bool> PrepareAndInstallAsync(ReleaseInfo release)
    {
        if (!UpdateTrust.SigningReady)
        {
            Status = Strings.L("签名体系尚未建立，仅提供手动下载。", "Signing not established; manual download only.");
            return false;
        }
        var manifestAsset = release.Assets.FirstOrDefault(a => a.Name == "update-manifest.json");
        var sigAsset = release.Assets.FirstOrDefault(a => a.Name == "update-manifest.json.sig");
        if (manifestAsset == null || sigAsset == null) { Status = Strings.L("该发布缺少签名清单。", "Release lacks signed manifest."); return false; }
        string staged = Path.Combine(UpdatesRoot, release.Tag);
        Directory.CreateDirectory(staged);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("TuckDock-Updater");
        byte[] manifestBytes = await http.GetByteArrayAsync(manifestAsset.Url);
        string sig = await http.GetStringAsync(sigAsset.Url);
        if (!UpdateTrust.Verify(manifestBytes, sig.Trim(), UpdateTrust.PublicKeyXml))
        { Status = Strings.L("清单验签失败，已拒绝更新。", "Manifest signature invalid; update refused."); return false; }
        var manifest = UpdateManifest.Parse(System.Text.Encoding.UTF8.GetString(manifestBytes));
        if (manifest == null || manifest.Version != release.Tag ||
            VersionCompare.Compare(manifest.Version, CurrentVersion) <= 0)
        { Status = Strings.L("清单版本不符或为降级，已拒绝。", "Manifest version mismatch or downgrade; refused."); return false; }
        bool installed = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "unins000.exe"));
        string packageName = installed ? "setup.exe" : "portable.zip";
        var package = manifest.Assets.FirstOrDefault(a => a.Name.EndsWith(packageName, StringComparison.OrdinalIgnoreCase));
        if (package == null) { Status = Strings.L("清单缺少对应安装包。", "Manifest lacks matching package."); return false; }
        string packagePath = Path.Combine(staged, package.Name);
        byte[] data = await http.GetByteArrayAsync(package.Url);
        if (data.LongLength != package.Size || UpdateTrust.Sha256Hex(data) != package.Sha256.ToLowerInvariant())
        { Status = Strings.L("安装包校验失败，已拒绝。", "Package hash/size mismatch; refused."); return false; }
        File.WriteAllBytes(packagePath, data);
        string updaterSource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TuckDock.Updater.exe");
        if (!File.Exists(updaterSource)) { Status = Strings.L("缺少更新器组件。", "Updater component missing."); return false; }
        File.Copy(updaterSource, Path.Combine(staged, "TuckDock.Updater.exe"), true);
        string ready = Path.Combine(staged, "ready.flag");
        var args = new Dictionary<string, object>
        {
            ["pid"] = Process.GetCurrentProcess().Id,
            ["mode"] = installed ? "installed" : "portable",
            ["targetDir"] = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),
            ["stagedDir"] = staged,
            ["packagePath"] = packagePath,
            ["readyFile"] = ready,
            ["tag"] = release.Tag,
        };
        File.WriteAllText(Path.Combine(staged, "args.json"), new JavaScriptSerializer().Serialize(args));
        _dock.RestoreForExit();
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(staged, "TuckDock.Updater.exe"),
            Arguments = """ + Path.Combine(staged, "args.json") + """,
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        _dock.ExitApplication();
        return true;
    }
}
