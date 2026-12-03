namespace SetParam.Core.Imaging;

public sealed record PixelDiffResult(
    int Width,
    int Height,
    long DifferentPixels,
    long TotalPixels,
    int MinX,
    int MinY,
    int MaxX,
    int MaxY)
{
    public double DifferenceRatio => TotalPixels == 0 ? 0 : (double)DifferentPixels / TotalPixels;

    public bool IsIdentical => DifferentPixels == 0;
}

/// <summary>两张同尺寸 BGRA 图的逐像素比较（RGB 通道，忽略 alpha）。</summary>
public static class PixelDiff
{
    public static PixelDiffResult Compare(
        int width,
        int height,
        ReadOnlySpan<byte> left,
        ReadOnlySpan<byte> right,
        out byte[] diffImage)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "图像尺寸必须为正。");
        }

        var length = width * height * 4;
        if (left.Length != length || right.Length != length)
        {
            throw new ArgumentException("像素缓冲长度与尺寸不匹配。");
        }

        diffImage = new byte[length];
        long different = 0;
        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;

        for (var i = 0; i < length; i += 4)
        {
            var same = left[i] == right[i] && left[i + 1] == right[i + 1] && left[i + 2] == right[i + 2];
            if (same)
            {
                // 差异图保留原图并调暗，便于肉眼定位。
                diffImage[i] = (byte)(left[i] / 3);
                diffImage[i + 1] = (byte)(left[i + 1] / 3);
                diffImage[i + 2] = (byte)(left[i + 2] / 3);
                diffImage[i + 3] = 255;
                continue;
            }

            different++;
            diffImage[i] = 0;
            diffImage[i + 1] = 0;
            diffImage[i + 2] = 255; // 红色
            diffImage[i + 3] = 255;

            var pixelIndex = i / 4;
            var x = pixelIndex % width;
            var y = pixelIndex / width;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }

        return new PixelDiffResult(width, height, different, (long)width * height, minX, minY, maxX, maxY);
    }

    public static PixelDiffResult CompareFiles(string leftPath, string rightPath, string? diffOutputPath = null)
    {
        var left = BmpImage.ReadBgra32(leftPath);
        var right = BmpImage.ReadBgra32(rightPath);
        if (left.Width != right.Width || left.Height != right.Height)
        {
            throw new InvalidDataException($"尺寸不一致：{left.Width}x{left.Height} vs {right.Width}x{right.Height}");
        }

        var result = Compare(left.Width, left.Height, left.Pixels, right.Pixels, out var diffImage);
        if (!string.IsNullOrEmpty(diffOutputPath))
        {
            BmpImage.WriteBgra32(diffOutputPath, left.Width, left.Height, diffImage);
        }

        return result;
    }
}
