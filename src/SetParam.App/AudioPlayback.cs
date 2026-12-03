using System.Runtime.InteropServices;
using SetParam.Core.Audio;

namespace SetParam.App;

/// <summary>
/// 最小播放实现（whole-wav / 区间）：winmm PlaySound 异步播放。
/// 区间播放把选段写成临时 16-bit WAV 再播，后续换 NAudio 推流。
/// </summary>
internal static class AudioPlayback
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndFilename = 0x00020000;
    private const uint SndPurge = 0x0040;

    private static string? _currentPath;
    private static string? _tempPath;

    public static bool IsPlaying { get; private set; }

    public static void Toggle(string? path)
    {
        if (IsPlaying)
        {
            Stop();
            return;
        }

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        if (PlaySound(path, IntPtr.Zero, SndFilename | SndAsync | SndNoDefault))
        {
            _currentPath = path;
            IsPlaying = true;
        }
    }

    /// <summary>播放 wav 的 [startFrame, endFrame) 区间（写临时 wav）。</summary>
    public static void PlayRange(WavData wav, int startFrame, int endFrame)
    {
        Stop();
        var temp = Path.Combine(Path.GetTempPath(), $"setParam-play-{Guid.NewGuid():N}.wav");
        WavWriter.WritePcm16(wav, startFrame, endFrame, temp);
        _tempPath = temp;
        _currentPath = temp;

        if (PlaySound(temp, IntPtr.Zero, SndFilename | SndAsync | SndNoDefault))
        {
            IsPlaying = true;
        }
    }

    /// <summary>播放一段内存中的 wav（F8 混音结果）。</summary>
    public static void Play(WavData wav)
    {
        Stop();
        var temp = Path.Combine(Path.GetTempPath(), $"setParam-play-{Guid.NewGuid():N}.wav");
        WavWriter.Write(wav, temp);
        _tempPath = temp;
        _currentPath = temp;
        if (PlaySound(temp, IntPtr.Zero, SndFilename | SndAsync | SndNoDefault))
        {
            IsPlaying = true;
        }
    }

    public static void Stop()
    {
        PlaySound(null, IntPtr.Zero, SndPurge);
        IsPlaying = false;
        _currentPath = null;

        if (_tempPath is not null)
        {
            try
            {
                File.Delete(_tempPath);
            }
            catch (IOException)
            {
            }

            _tempPath = null;
        }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(string? sound, IntPtr module, uint flags);
}
