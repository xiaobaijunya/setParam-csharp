using System.Buffers.Binary;

namespace SetParam.Core.Audio;

/// <summary>把 WavData 的一段写成标准 16-bit PCM WAV（用于区间试听）。</summary>
public static class WavWriter
{
    /// <summary>
    /// 按原始编码写回整个 wav（DC 去除、单声道化、裁剪用）。
    /// 支持 PCM 8/16/24/32 与 float（旧版 Snack 写回同类格式）。
    /// </summary>
    public static void Write(WavData wav, string path)
    {
        ArgumentNullException.ThrowIfNull(wav);
        ArgumentException.ThrowIfNullOrEmpty(path);

        var channels = wav.Channels;
        var bits = wav.Encoding switch
        {
            WavEncoding.Lin8Offset or WavEncoding.Lin8 => 8,
            WavEncoding.Lin16 => 16,
            WavEncoding.Lin24 => 24,
            WavEncoding.Lin32 or WavEncoding.Float => 32,
            _ => 16,
        };
        var isFloat = wav.Encoding == WavEncoding.Float;
        var bytesPerSample = bits / 8;
        var frameCount = wav.FrameCount;
        var dataLength = frameCount * channels * bytesPerSample;
        var bytes = new byte[44 + dataLength];

        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 36 + dataLength);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), (short)(isFloat ? 3 : 1));
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), (short)channels);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), wav.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), wav.SampleRate * channels * bytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), (short)(channels * bytesPerSample));
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), (short)bits);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), dataLength);

        var pos = 44;
        foreach (var sample in wav.Samples)
        {
            switch (wav.Encoding)
            {
                case WavEncoding.Lin8Offset:
                    bytes[pos] = (byte)Math.Clamp((int)MathF.Round(sample) + 128, 0, 255);
                    pos += 1;
                    break;
                case WavEncoding.Lin8:
                    bytes[pos] = (byte)Math.Clamp((int)MathF.Round(sample), 0, 255);
                    pos += 1;
                    break;
                case WavEncoding.Lin16:
                    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(pos),
                        (short)Math.Clamp((int)MathF.Round(sample), short.MinValue, short.MaxValue));
                    pos += 2;
                    break;
                case WavEncoding.Lin24:
                    var value = Math.Clamp((int)MathF.Round(sample), -8388608, 8388607);
                    bytes[pos] = (byte)(value & 0xFF);
                    bytes[pos + 1] = (byte)((value >> 8) & 0xFF);
                    bytes[pos + 2] = (byte)((value >> 16) & 0xFF);
                    pos += 3;
                    break;
                case WavEncoding.Lin32:
                    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(pos),
                        (int)Math.Clamp(MathF.Round(sample), int.MinValue, int.MaxValue));
                    pos += 4;
                    break;
                case WavEncoding.Float:
                    BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(pos), sample);
                    pos += 4;
                    break;
            }
        }

        File.WriteAllBytes(path, bytes);
    }

    public static void WritePcm16(WavData wav, int startFrame, int endFrame, string path)
    {
        ArgumentNullException.ThrowIfNull(wav);
        ArgumentException.ThrowIfNullOrEmpty(path);

        startFrame = Math.Clamp(startFrame, 0, Math.Max(wav.FrameCount - 1, 0));
        endFrame = Math.Clamp(endFrame, startFrame, wav.FrameCount);
        var frames = endFrame - startFrame;
        var channels = wav.Channels;
        var dataLength = frames * channels * 2;
        var bytes = new byte[44 + dataLength];

        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 36 + dataLength);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), (short)channels);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), wav.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), wav.SampleRate * channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), (short)(channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 16);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), dataLength);

        var pos = 44;
        var sourceStart = startFrame * channels;
        var sourceEnd = endFrame * channels;
        for (var i = sourceStart; i < sourceEnd; i++)
        {
            var value = (short)Math.Clamp(wav.Samples[i], short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(pos), value);
            pos += 2;
        }

        File.WriteAllBytes(path, bytes);
    }
}
