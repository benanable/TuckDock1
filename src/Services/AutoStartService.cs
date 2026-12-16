using System;
using Microsoft.Win32;

namespace TuckDock.Services;

internal enum StartupState { Off, Current, Different, Unavailable }

/// <summary>
/// 开机自启（c9）。
/// **只在用户于设置里主动勾选时才写入注册表**；默认不写、不启动时写。
/// 位置：HKCU\Software\Microsoft\Windows\CurrentVersion\Run，用户级、无需管理员。
/// </summary>
public static class AutoStartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TuckDock";

    internal static string Executable => System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
        ?? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TuckDock.exe");

    internal static StartupState Compare(string? command, string executable)
    {
        if (string.IsNullOrWhiteSpace(command)) return StartupState.Off;
        var text = command!.Trim();
        return string.Equals(text, "\"" + executable + "\"", StringComparison.OrdinalIgnoreCase) ||
            (!executable.Contains(" ") && string.Equals(text, executable, StringComparison.OrdinalIgnoreCase))
            ? StartupState.Current : StartupState.Different;
    }

    /// <summary>当前用户是否已配置开机自启，包括指向旧路径的启动项。</summary>
    public static bool IsEnabled() => Inspect() is StartupState.Current or StartupState.Different;

    internal static StartupState Inspect()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
            object? value = key?.GetValue(ValueName);
            if (value != null && value is not string) return StartupState.Unavailable;
            return Compare((string?)value, Executable);
        }
        catch (Exception ex)
        {
            LogService.Warn("读取自启项失败：" + ex.Message);
            return StartupState.Unavailable;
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
                string exe = Executable;
                key.SetValue(ValueName, "\"" + exe + "\"", RegistryValueKind.String);
                LogService.Info("已开启开机自启：" + exe);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                LogService.Info("已关闭开机自启");
            }

            return Inspect() == (enabled ? StartupState.Current : StartupState.Off);
        }
        catch (Exception ex)
        {
            LogService.Error("修改自启项失败", ex);
            return false;
        }
    }
}
