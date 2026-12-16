using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TuckDock.Services;

// Shell 可能在 256px 画布的左上角只画一枚小图标。只有这种布局才需要重新居中。
internal static class IconNormalizer
{
    // 同一线程反复提取图标时复用像素缓冲区，不为每张 256px 图分配 256 KiB。
    [ThreadStatic] private static byte[]? _buffer;

    internal static BitmapSource? Choose(params Func<BitmapSource?>[] sources) => Choose(null, sources);

    internal static BitmapSource? Choose(Func<BitmapSource?, bool>? isGeneric, params Func<BitmapSource?>[] sources)
    {
        BitmapSource? best = null;
        int bestSize = 0;
        foreach (var read in sources)
        {
            try
            {
                var source = read();
                if (source == null) continue;
                if (isGeneric != null && isGeneric(source)) continue;
                var candidate = Inspect(source);
                if (candidate.Size == 0) continue;
                if (candidate.Size >= bestSize)
                {
                    best = candidate.Image;
                    bestSize = candidate.Size;
                }
                // 正常的高清图标只提取一次，保留原始留白。
                if (!candidate.Padded) break;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // 某一级系统图像列表不可用时，允许下一种提取方式继续工作。
            }
        }
        return best;
    }

    private static (BitmapSource? Image, int Size, bool Padded) Inspect(BitmapSource source)
    {
        int width = source.PixelWidth, height = source.PixelHeight;
        var bitmap = source.Format == PixelFormats.Bgra32 || source.Format == PixelFormats.Pbgra32
            ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = width * 4;
        int length = checked(stride * height);
        if (_buffer == null || _buffer.Length < length) _buffer = new byte[length];
        var pixels = _buffer;
        bitmap.CopyPixels(pixels, stride, 0);

        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0, i = y * stride + 3; x < width; x++, i += 4)
            {
                if (pixels[i] < 16) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                bottom = y;
            }
        }
        if (right < 0) return (null, 0, false);

        int w = right - left + 1, h = bottom - top + 1;
        int size = Math.Max(w, h);
        if (width != height || left > width / 8 || top > height / 8 ||
            w > width * .4 || h > height * .4 || right >= width / 2 || bottom >= height / 2)
            return (source, size, false);

        // 复制到对称留边的正方形。贴着左、上边缘时单纯裁剪无法补齐另外两边。
        int side = size + 2 * Math.Max(1, size / 20);
        var centered = new byte[side * side * 4];
        int offset = ((side - h) / 2 * side + (side - w) / 2) * 4;
        for (int row = 0; row < h; row++)
            Buffer.BlockCopy(pixels, (top + row) * stride + left * 4, centered, offset + row * side * 4, w * 4);
        return (BitmapSource.Create(side, side, 96, 96, bitmap.Format, null, centered, side * 4), size, true);
    }
}
