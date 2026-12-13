using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TaskbarProbe
{
    /// <summary>
    /// c11 最小验证：切换主屏任务栏（Shell_TrayWnd）可见性 + 打印屏幕物理尺寸/DPI。
    /// 用法：TaskbarProbe.exe [outDir] [holdSeconds]
    ///   holdSeconds>0 时隐藏任务栏若干秒后自动恢复（安全，不会留下无任务栏的桌面）。
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : ".";
            int hold = args.Length > 1 && int.TryParse(args[1], out int h) ? h : 0;
            Directory.CreateDirectory(outDir);

            var sb = new StringBuilder();
            void Line(string s) { sb.AppendLine(s); Console.WriteLine(s); }

            Line("===== TuckDock c11 TaskbarProbe =====");
            Line("bitness=" + (Environment.Is64BitProcess ? "x64" : "x86"));
            Line("integrity=" + Integrity());

            int cx = GetSystemMetrics(0); // SM_CXSCREEN
            int cy = GetSystemMetrics(1); // SM_CYSCREEN
            int dpi = ScreenDpi();
            Line($"physicalScreen={cx}x{cy} dpi={dpi} scaleFactor={(dpi / 96.0):0.##}");
            Line($"screenDips≈{cx * 96.0 / dpi:0.#}x{cy * 96.0 / dpi:0.#}（物理底边定位用 DIP 口径）");

            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            Line("taskbarHwnd=" + tray);
            if (tray == IntPtr.Zero)
            {
                Line("RESULT=FAIL 找不到 Shell_TrayWnd（explorer 未运行？）");
                File.WriteAllText(Path.Combine(outDir, "report.txt"), sb.ToString());
                return 2;
            }

            bool before = IsWindowVisible(tray);
            Line("visibleBefore=" + before);

            if (hold > 0)
            {
                SetVisible(tray, false);
                bool during = IsWindowVisible(tray);
                Line("visibleDuringHide=" + during + "（期望 False）");
                Thread.Sleep(hold * 1000);
                SetVisible(tray, true);
                bool after = IsWindowVisible(tray);
                Line("visibleAfterRestore=" + after + "（期望 True）");
                bool ok = !during && after;
                Line("RESULT=" + (ok ? "OK 任务栏可隐藏并恢复" : "FAIL 切换未生效（可能被降权为 Low 完整性）"));
            }
            else
            {
                Line("RESULT=INFO 仅探测，未切换（传 holdSeconds 可测试隐藏/恢复）");
            }

            File.WriteAllText(Path.Combine(outDir, "report.txt"), sb.ToString());
            return 0;
        }

        private static void SetVisible(IntPtr hwnd, bool visible)
        {
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                (visible ? 0x0040u : 0x0080u) | 0x0001 | 0x0002 | 0x0004 | 0x0010);
            ShowWindow(hwnd, visible ? 5 : 0);
        }

        private static int ScreenDpi()
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            int dpi = GetDeviceCaps(dc, 88); // LOGPIXELSX
            ReleaseDC(IntPtr.Zero, dc);
            return dpi <= 0 ? 96 : dpi;
        }

        private static string Integrity()
        {
            IntPtr token = IntPtr.Zero, buffer = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), 0x0008, out token)) return "unknown";
                GetTokenInformation(token, 25, IntPtr.Zero, 0, out int needed);
                if (needed <= 0) return "unknown";
                buffer = Marshal.AllocHGlobal(needed);
                if (!GetTokenInformation(token, 25, buffer, needed, out _)) return "unknown";
                IntPtr sid = Marshal.ReadIntPtr(buffer);
                int n = Marshal.ReadByte(sid, 1);
                int rid = Marshal.ReadInt32(sid, 8 + (n - 1) * 4);
                return rid switch { 0x1000 => "Low", 0x2000 => "Medium", 0x3000 => "High", 0x4000 => "System", _ => "0x" + rid.ToString("X4") };
            }
            catch (Exception ex) { return "unknown(" + ex.GetType().Name + ")"; }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string c, string w);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(IntPtr dc, int i);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int cls, IntPtr info, int len, out int ret);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr h);
    }
}
