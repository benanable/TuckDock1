using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TuckDock.Services
{
    /// <summary>
    /// 从任意文件提取真实图标（c6：256px + 缓存）。
    ///
    /// 优先取系统的超大图标（SHIL_JUMBO，256×256），高 DPI 下不糊；
    /// 识别左上角小图，比较系统大图和裁剪后的有效分辨率，最后回退到 SHGetFileInfo。
    /// 结果按路径缓存，Render 重建控件时不再重复提取（网络路径尤其慢）。
    /// </summary>
    public static class IconService
    {
        private static readonly Dictionary<string, (ImageSource? Image, DateTime Stamp, DateTime Refresh)> Cache =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly object Gate = new();

        public static ImageSource? GetIcon(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            // 本地快捷方式变更后，下次取图立即刷新。避免为 UNC 路径额外访问文件系统。
            bool shortcut = ShortcutStore.IsShortcut(path);
            var stamp = default(DateTime);
            if (shortcut && path.Length > 2 && path[1] == ':')
            {
                try { stamp = File.GetLastWriteTimeUtc(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            }

            lock (Gate)
            {
                if (Cache.TryGetValue(path, out var cached) && cached.Stamp == stamp && DateTime.UtcNow < cached.Refresh)
                {
                    return cached.Image;
                }
            }

            ImageSource? icon = Load(path);

            lock (Gate)
            {
                // 关联的图标资源可能独立更新。仅在下一次请求时检查，不启动轮询计时器。
                var refresh = icon == null ? DateTime.UtcNow.AddSeconds(5) :
                    shortcut ? DateTime.UtcNow.AddMinutes(5) : DateTime.MaxValue;
                Cache[path] = (icon, stamp, refresh);
            }

            return icon;
        }

        /// <summary>路径内容变化后（例如换了图标）清掉缓存。</summary>
        public static void Invalidate(string path)
        {
            lock (Gate)
            {
                Cache.Remove(path);
            }
        }

        private static BitmapSource? Load(string path)
        {
            var icon = IconNormalizer.Choose(
                () => LoadFromList(path, SHIL_JUMBO),
                () => ShortcutExport.IconTarget(path) is { } target ? LoadFromList(target, SHIL_JUMBO) : null,
                () => LoadFromList(path, SHIL_EXTRALARGE),
                () => LoadLarge(path));
            if (icon?.CanFreeze == true) icon.Freeze();
            return icon;
        }

        private static BitmapSource? LoadFromList(string path, int listSize)
        {
            SHFILEINFO info = new();
            IntPtr result = SHGetFileInfo(
                path, 0, ref info, (uint)Marshal.SizeOf(info),
                SHGFI_SYSICONINDEX);

            if (result == IntPtr.Zero)
            {
                return null;
            }

            Guid iid = IID_IImageList;
            if (SHGetImageList(listSize, ref iid, out IImageList? imageList) != 0 || imageList is null)
            {
                return null;
            }

            IntPtr hIcon = IntPtr.Zero;
            try
            {
                if (imageList.GetIcon(info.iIcon, ILD_TRANSPARENT, out hIcon) != 0 || hIcon == IntPtr.Zero)
                {
                    return null;
                }

                return Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
            }
            finally
            {
                if (hIcon != IntPtr.Zero)
                {
                    DestroyIcon(hIcon);
                }
                Marshal.ReleaseComObject(imageList);
            }
        }

        /// <summary>回退：SHGetFileInfo 的大图标（32px）。</summary>
        private static BitmapSource? LoadLarge(string path)
        {
            SHFILEINFO info = new();
            IntPtr result = SHGetFileInfo(
                path, 0, ref info, (uint)Marshal.SizeOf(info),
                SHGFI_ICON | SHGFI_LARGEICON);

            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return Imaging.CreateBitmapSourceFromHIcon(
                    info.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [ComImport]
        [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            [PreserveSig]
            int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);

            [PreserveSig]
            int ReplaceIcon(int i, IntPtr hicon, ref int pi);

            [PreserveSig]
            int SetOverlayImage(int iImage, int iOverlay);

            [PreserveSig]
            int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);

            [PreserveSig]
            int AddMasked(IntPtr hbmImage, int crMask, ref int pi);

            [PreserveSig]
            int Draw(IntPtr pimldp);

            [PreserveSig]
            int Remove(int i);

            [PreserveSig]
            int GetIcon(int i, int flags, out IntPtr picon);
        }

        private static readonly Guid IID_IImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");

        private const int SHIL_EXTRALARGE = 0x2;
        private const int SHIL_JUMBO = 0x4;
        private const int ILD_TRANSPARENT = 0x1;

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_SYSICONINDEX = 0x000004000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList? ppv);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);
    }
}
