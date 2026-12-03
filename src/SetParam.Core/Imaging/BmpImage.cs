using System.Buffers.Binary;
using System.Text;

namespace SetParam.Core.Imaging;

/// <summary>
/// 无第三方依赖的 32 位 BMP 读写。用于 T4 的波形基准图与逐像素 diff。
/// 像素格式统一为 BGRA（内存顺序 B,G,R,A），diff 只比较 RGB。
/// </summary>
public static class BmpImage
{
    public static void WriteBgra32(string path, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "图像尺寸必须为正。");
        }

        if (pixels.Length != width * height * 4)
        {
            throw new ArgumentException("像素缓冲长度与尺寸不匹配。", nameof(pixels));
        }

        const int headerSize = 14 + 40;
        var stride = width * 4;
        var fileSize = headerSize + (stride * height);
        var bytes = new byte[fileSize];

        // BITMAPFILEHEADER
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), fileSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), headerSize);

        // BITMAPINFOHEADER（正高度 = 自下而上）
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28), 32);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34), stride * height);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(38), 2835);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(42), 2835);

        for (var y = 0; y < height; y++)
        {
            var srcY = height - 1 - y;
            pixels.Slice(srcY * stride, stride)
                .CopyTo(bytes.AsSpan(headerSize + (y * stride), stride));
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(path, bytes);
    }

    public static (int Width, int Height, byte[] Pixels) ReadBgra32(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 54 || bytes[0] != 'B' || bytes[1] != 'M')
        {
            throw new InvalidDataException("不是 BMP 文件。");
        }

        var pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(10));
        var headerSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14));
        if (headerSize < 40)
        {
            throw new InvalidDataException("不支持的 BMP 头。");
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(18));
        var rawHeight = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(22));
        var bpp = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(28));
        var compression = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(30));

        if (compression != 0 || (bpp != 24 && bpp != 32))
        {
            throw new InvalidDataException($"只支持无压缩 24/32 位 BMP（当前 {bpp}bpp, compression={compression}）。");
        }

        var topDown = rawHeight < 0;
        var height = Math.Abs(rawHeight);
        var sourceStride = ((width * bpp) + 31) / 32 * 4;
        var pixels = new byte[width * height * 4];

        for (var y = 0; y < height; y++)
        {
            var sourceY = topDown ? y : height - 1 - y;
            var srcOffset = pixelOffset + (sourceY * sourceStride);
            var dstOffset = y * width * 4;
            for (var x = 0; x < width; x++)
            {
                var p = srcOffset + (x * (bpp / 8));
                pixels[dstOffset + (x * 4)] = bytes[p];
                pixels[dstOffset + (x * 4) + 1] = bytes[p + 1];
                pixels[dstOffset + (x * 4) + 2] = bytes[p + 2];
                pixels[dstOffset + (x * 4) + 3] = bpp == 32 ? bytes[p + 3] : (byte)255;
            }
        }

        return (width, height, pixels);
    }
}
