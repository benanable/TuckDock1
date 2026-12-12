using System;
using System.Collections.Generic;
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
    /// 取不到时退回 SHGetFileInfo 的 32px 图标。
    /// 结果按路径缓存，Render 重建控件时不再重复提取（网络路径尤其慢）。
    /// </summary>
    public static class IconService
    {
        private static readonly Dictionary<string, ImageSource?> Cache =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly object Gate = new();

        public static ImageSource? GetIcon(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            lock (Gate)
            {
                if (Cache.TryGetValue(path, out ImageSource? cached))
                {
                    return cached;
                }
            }

            ImageSource? icon = Load(path);

            lock (Gate)
            {
                Cache[path] = icon;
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

        private static ImageSource? Load(string path)
        {
            try
            {
                return LoadJumbo(path) ?? LoadLarge(path);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>取 256px 超大图标（需要先拿到系统图标索引）。</summary>
        private static ImageSource? LoadJumbo(string path)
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
            if (SHGetImageList(SHIL_JUMBO, ref iid, out IImageList? imageList) != 0 || imageList is null)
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
        private static ImageSource? LoadLarge(string path)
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
