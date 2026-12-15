using System;
using System.Runtime.InteropServices;

namespace TuckDock.Services;

internal static class LogonSession
{
    // WTSSessionInfo 返回的 WTSINFOW 尾部依次为 LogonTime 和 CurrentTime。
    // 只读取本次登录时间，不读取用户名。解锁、休眠或重启 Explorer 都不是新登录。
    internal static DateTime? StartUtc()
    {
        const int currentSession = -1, sessionInfo = 24;
        if (!WTSQuerySessionInformationW(IntPtr.Zero, currentSession, sessionInfo, out var info, out int size))
            return null;
        try
        {
            if (info == IntPtr.Zero || size != 216) return null;
            long stamp = Marshal.ReadInt64(info, size - 16);
            if (stamp <= 0 || stamp > DateTime.UtcNow.ToFileTimeUtc()) return null;
            return DateTime.FromFileTimeUtc(stamp);
        }
        finally { WTSFreeMemory(info); }
    }

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    private static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int type, out IntPtr data, out int size);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
