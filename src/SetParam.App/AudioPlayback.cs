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

    private static readonly object Gate = new();
    private static string? _currentPath;
    private static string? _tempPath;

    /// <summary>当前这次播放的“代”号：Stop / 新播放 / 到期回调都会推进它，用来丢弃过期回调。</summary>
    private static int _playToken;

    private static Timer? _endTimer;

    public static bool IsPlaying { get; private set; }

    /// <summary>
    /// 播放自然结束（旧版 <c>snd play -command</c> 回调清 v(playStatus)）。
    /// 在后台线程触发；UI 订阅者必须自己 Dispatcher.Post。
    /// </summary>
    public static event Action? PlaybackEnded;

    public static void Toggle(string? path, double durationSeconds = 0)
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
            ScheduleEnd(durationSeconds);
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
            ScheduleEnd((endFrame - startFrame) / (double)Math.Max(wav.SampleRate, 1));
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
            ScheduleEnd(wav.DurationSeconds);
        }
    }

    public static void Stop()
    {
        CancelEndTimer();
        PlaySound(null, IntPtr.Zero, SndPurge);
        IsPlaying = false;
        _currentPath = null;
        DeleteTempFile();
    }

    /// <summary>开始一次播放后按实际时长安排“自然结束”回调；duration&lt;=0 表示不安排。</summary>
    private static void ScheduleEnd(double durationSeconds)
    {
        CancelEndTimer();
        if (!double.IsFinite(durationSeconds) || durationSeconds <= 0)
        {
            return;
        }

        // 略加一点余量，避免定时器比 winmm 先到导致刚播完就被当成“停止”。
        var due = TimeSpan.FromSeconds(durationSeconds + 0.05);
        var token = _playToken;
        _endTimer = new Timer(_ => CompletePlayback(token), null, due, Timeout.InfiniteTimeSpan);
    }

    private static void CancelEndTimer()
    {
        _playToken++;
        var timer = Interlocked.Exchange(ref _endTimer, null);
        timer?.Dispose();
    }

    private static void CompletePlayback(int token)
    {
        lock (Gate)
        {
            if (token != _playToken || !IsPlaying)
            {
                return;
            }

            _playToken++;
            Interlocked.Exchange(ref _endTimer, null)?.Dispose();

            IsPlaying = false;
            _currentPath = null;
            DeleteTempFile();
        }

        PlaybackEnded?.Invoke();
    }

    private static void DeleteTempFile()
    {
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
