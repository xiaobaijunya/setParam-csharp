using SetParam.Core.Imaging;

namespace SetParam.Core.Tests;

public class BmpAndDiffTests
{
    [Fact]
    public void Bmp_RoundTripsPixels()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-bmp-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "test.bmp");
        try
        {
            var width = 7;
            var height = 5;
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = (byte)(i * 7);
            }

            BmpImage.WriteBgra32(path, width, height, pixels);
            var (readWidth, readHeight, readPixels) = BmpImage.ReadBgra32(path);

            Assert.Equal(width, readWidth);
            Assert.Equal(height, readHeight);
            Assert.Equal(pixels, readPixels);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Diff_ReportsZeroForIdenticalImages()
    {
        var width = 4;
        var height = 3;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)0x80);

        var result = PixelDiff.Compare(width, height, pixels, pixels, out var diff);

        Assert.True(result.IsIdentical);
        Assert.Equal(0, result.DifferentPixels);
        Assert.Equal(pixels.Length, diff.Length);
    }

    [Fact]
    public void Diff_ReportsChangedPixelsAndBoundingBox()
    {
        var width = 10;
        var height = 10;
        var left = new byte[width * height * 4];
        var right = new byte[width * height * 4];
        left.AsSpan().Fill(0xFF);
        right.AsSpan().Fill(0xFF);

        var offset = ((3 * width) + 7) * 4;
        right[offset] = 0;
        right[offset + 1] = 0;
        right[offset + 2] = 0;

        var result = PixelDiff.Compare(width, height, left, right, out _);

        Assert.Equal(1, result.DifferentPixels);
        Assert.Equal(7, result.MinX);
        Assert.Equal(3, result.MinY);
        Assert.Equal(7, result.MaxX);
        Assert.Equal(3, result.MaxY);
    }
}
