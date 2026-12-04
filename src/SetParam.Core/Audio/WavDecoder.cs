using System.Buffers.Binary;

namespace SetParam.Core.Audio;

/// <summary>
/// 最小 WAV 解码器：PCM 8/16/24/32 位、IEEE float 32/64 位、WAVE_FORMAT_EXTENSIBLE。
/// 不依赖 NAudio，避免启动时加载音频输出栈；播放链路后续再单独接。
/// </summary>
public static class WavDecoder
{
    private const ushort FormatPcm = 1;
    private const ushort FormatFloat = 3;
    private const ushort FormatExtensible = 0xFFFE;

    public static WavData Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Parse(File.ReadAllBytes(path));
    }

    public static WavData Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 ||
            !bytes[..4].SequenceEqual("RIFF"u8) ||
            !bytes[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("不是 RIFF/WAVE 文件。");
        }

        var offset = 12;
        ushort format = 0;
        ushort channels = 0;
        var sampleRate = 0;
        ushort bitsPerSample = 0;
        var dataOffset = -1;
        var dataLength = 0;

        while (offset + 8 <= bytes.Length)
        {
            var chunkId = bytes.Slice(offset, 4);
            var chunkSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes[(offset + 4)..]);

            var chunkData = offset + 8;
            if (chunkSize < 0 || chunkData > bytes.Length)
            {
                break;
            }

            var available = Math.Min(chunkSize, bytes.Length - chunkData);
            if (chunkId.SequenceEqual("fmt "u8))
            {
                if (available < 16)
                {
                    throw new InvalidDataException("fmt 块过短。");
                }

                format = BinaryPrimitives.ReadUInt16LittleEndian(bytes[chunkData..]);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(chunkData + 2)..]);
                sampleRate = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes[(chunkData + 4)..]);
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(chunkData + 14)..]);

                if (format == FormatExtensible && available >= 40)
                {
                    // SubFormat GUID 的前两个字节就是实际格式标签。
                    format = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(chunkData + 24)..]);
                }
            }
            else if (chunkId.SequenceEqual("data"u8))
            {
                dataOffset = chunkData;
                dataLength = available;
            }

            // 块按 2 字节对齐。
            offset = chunkData + chunkSize + (chunkSize & 1);
        }

        if (channels <= 0 || sampleRate <= 0 || dataOffset < 0)
        {
            throw new InvalidDataException("WAV 缺少 fmt/data 块，或参数非法。");
        }

        var bytesPerSample = bitsPerSample / 8;
        if (bytesPerSample <= 0)
        {
            throw new InvalidDataException($"不支持的位深：{bitsPerSample} bit。");
        }

        var blockAlign = channels * bytesPerSample;
        var frameCount = dataLength / blockAlign;
        var samples = new float[frameCount * channels];

        var encoding = (format, bitsPerSample) switch
        {
            (FormatPcm, 8) => WavEncoding.Lin8Offset,
            (FormatPcm, 16) => WavEncoding.Lin16,
            (FormatPcm, 24) => WavEncoding.Lin24,
            (FormatPcm, 32) => WavEncoding.Lin32,
            (FormatFloat, 32) or (FormatFloat, 64) => WavEncoding.Float,
            _ => throw new InvalidDataException($"不支持的 WAV 格式：format={format}, {bitsPerSample} bit。"),
        };

        var data = bytes.Slice(dataOffset, frameCount * blockAlign);
        var pos = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = encoding switch
            {
                WavEncoding.Lin8Offset => data[pos] - 128f,
                WavEncoding.Lin16 => BinaryPrimitives.ReadInt16LittleEndian(data[pos..]),
                WavEncoding.Lin24 => ReadInt24LittleEndian(data[pos..]),
                WavEncoding.Lin32 => BinaryPrimitives.ReadInt32LittleEndian(data[pos..]),
                WavEncoding.Float => bitsPerSample == 32
                    ? BinaryPrimitives.ReadSingleLittleEndian(data[pos..])
                    : (float)BinaryPrimitives.ReadDoubleLittleEndian(data[pos..]),
                _ => 0f,
            };
            pos += bytesPerSample;
        }

        return new WavData(sampleRate, channels, frameCount, samples, encoding, bitsPerSample);
    }

    private static int ReadInt24LittleEndian(ReadOnlySpan<byte> bytes)
    {
        var value = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
        if ((value & 0x800000) != 0)
        {
            value |= ~0xFFFFFF;
        }

        return value;
    }
}
