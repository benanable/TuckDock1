using System;
using System.Diagnostics;
using System.IO;

namespace TuckDock.Services;

/// <summary>
/// 桌面图标可见性的「期望状态」管理。
///
/// 三层保障：
/// <list type="number">
/// <item>Dock 运行期间每 2 秒校正一次：explorer 重启、或用户右键「显示桌面图标」后，
///       只要开关仍是「隐藏」，就会被重新隐藏。</item>
/// <item>正常退出（关闭窗口、进程退出、未处理异常）时恢复图标。</item>
/// <item>崩溃 / 被强杀时来不及恢复，会留下标记文件；下次启动检测到残留标记，
///       先恢复图标再继续，保证用户不会看到一个永远没有图标的桌面。</item>
/// </list>
/// </summary>
public class IconVisibilityController
{
    private const string FlagFileName = "icons-hidden.flag";

    private readonly string _flagPath;
    private bool _desiredVisible = true;

    public IconVisibilityController(string stateDirectory)
    {
        _flagPath = Path.Combine(stateDirectory, FlagFileName);
    }

    /// <summary>当前期望的图标可见性。</summary>
    public bool DesiredVisible => _desiredVisible;

    /// <summary>设置并立即应用图标可见性；成功后同步标记文件。</summary>
    public bool SetVisible(bool visible, out string error)
    {
        if (!DesktopIconService.TrySetVisible(visible, out error))
        {
            return false;
        }

        _desiredVisible = visible;

        if (visible)
        {
            ClearFlag();
        }
        else
        {
            WriteFlag();
        }

        LogService.Info("桌面图标切换为：" + (visible ? "可见" : "隐藏"));
        return true;
    }

    /// <summary>
    /// 按期望状态校正实际状态。用于定时轮询：
    /// explorer 重启会重建桌面窗口，图标会重新变为可见。
    /// </summary>
    public void SyncToDesired()
    {
        if (_desiredVisible)
        {
            // 期望可见时不做任何强制动作，避免和用户操作打架。
            return;
        }

        if (!DesktopIconService.TryGetVisible(out bool actual))
        {
            return; // explorer 正在重启，下一轮再试。
        }

        if (actual)
        {
            if (DesktopIconService.TrySetVisible(false, out string error))
            {
                LogService.Info("检测到桌面图标被外部恢复，已重新隐藏（explorer 重启或手动切换）");
            }
            else
            {
                LogService.Warn("重新隐藏桌面图标失败：" + error);
            }
        }
    }

    /// <summary>恢复桌面图标并清除标记。退出路径统一调用这里。</summary>
    public void RestoreOnExit()
    {
        if (_desiredVisible)
        {
            ClearFlag();
            return;
        }

        if (DesktopIconService.TrySetVisible(true, out string error))
        {
            _desiredVisible = true;
            ClearFlag();
            LogService.Info("退出前已恢复桌面图标");
        }
        else
        {
            // 恢复失败时保留标记，交给下次启动的兜底逻辑处理。
            LogService.Warn("退出前恢复桌面图标失败（保留标记以便下次启动修复）：" + error);
        }
    }

    /// <summary>
    /// 启动时兜底：上次若是崩溃/被强杀，桌面图标可能仍处于隐藏状态。
    /// </summary>
    public static void RecoverStaleState(string stateDirectory)
    {
        string flagPath = Path.Combine(stateDirectory, FlagFileName);

        if (!File.Exists(flagPath))
        {
            return;
        }

        LogService.Warn("检测到上次异常退出时桌面图标仍被隐藏，正在恢复");

        if (DesktopIconService.TrySetVisible(true, out string error))
        {
            TryDelete(flagPath);
            LogService.Info("桌面图标已恢复，残留标记已清除");
        }
        else
        {
            LogService.Warn("恢复桌面图标失败（标记保留）：" + error);
        }
    }

    private void WriteFlag()
    {
        try
        {
            string dir = Path.GetDirectoryName(_flagPath) ?? ".";
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                _flagPath,
                "pid=" + Process.GetCurrentProcess().Id + Environment.NewLine
                + "time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine);
        }
        catch (Exception ex)
        {
            LogService.Warn("写入图标状态标记失败：" + ex.Message);
        }
    }

    private void ClearFlag() => TryDelete(_flagPath);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("删除图标状态标记失败：" + ex.Message);
        }
    }
}
