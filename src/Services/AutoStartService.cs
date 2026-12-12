using System;
using Microsoft.Win32;

namespace TuckDock.Services;

/// <summary>
/// 开机自启（c9）。
/// **只在用户于设置里主动勾选时才写入注册表**；默认不写、不启动时写。
/// 位置：HKCU\Software\Microsoft\Windows\CurrentVersion\Run，用户级、无需管理员。
/// </summary>
public static class AutoStartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TuckDock";

    /// <summary>当前是否已配置开机自启。</summary>
    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
            object? value = key?.GetValue(ValueName);
            return value is string s && s.Length > 0;
        }
        catch (Exception ex)
        {
            LogService.Warn("读取自启项失败：" + ex.Message);
            return false;
        }
    }

    /// <summary>开启或关闭开机自启。返回是否成功。</summary>
    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);

            if (enabled)
            {
                string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
                             ?? AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') + "\\TuckDock.exe";
                key.SetValue(ValueName, "\"" + exe + "\"", RegistryValueKind.String);
                LogService.Info("已开启开机自启：" + exe);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                LogService.Info("已关闭开机自启");
            }

            return true;
        }
        catch (Exception ex)
        {
            LogService.Error("修改自启项失败", ex);
            return false;
        }
    }
}
