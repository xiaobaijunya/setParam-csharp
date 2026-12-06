using SetParam.Core.Audio;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class UttTimingMixerTests
{
    private static WavData ConstantSource(int rate, double seconds, float value = 1f)
    {
        var samples = new float[(int)(rate * seconds)];
        Array.Fill(samples, value);
        return new WavData(rate, 1, samples.Length, samples, WavEncoding.Lin16);
    }

    [Fact]
    public void Build_ProducesClicksAndVoice()
    {
        const int rate = 44100;
        var samples = new float[rate];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)(5000 * Math.Sin(2 * Math.PI * 440 * i / rate));
        }

        var source = new WavData(rate, 1, samples.Length, samples, WavEncoding.Lin16);
        var mixed = UttTimingMixer.Build(source, 0.2, 0.8, 0.3, 3, 120, 0.5);

        Assert.Equal(1, mixed.Channels);
        Assert.True(mixed.FrameCount > rate * 2);
        Assert.True(mixed.Samples[10] != 0);
    }

    [Fact]
    public void Build_EqualsBuildMultiWithOneRow()
    {
        var source = ConstantSource(1000, 1.0);

        var single = UttTimingMixer.Build(source, 0.1, 0.2, 0.1, 2, 60, 0.7);
        var multi = UttTimingMixer.BuildMulti(source, [(0.1, 0.2, 0.1)], 2, 60, 0.7);

        Assert.Equal(multi.FrameCount, single.FrameCount);
        Assert.Equal(multi.Samples, single.Samples);
    }

    [Fact]
    public void BuildMulti_MixesEachRowAtItsOwnAlignedOffset()
    {
        // rate=1000，tempo=60 -> 一拍 1000 帧；pre=2；click 长 30 帧；mix=1（无 click）。
        // 行1：S=P -> mixStart = 2*1000 + 30 = 2030。
        // 行2：P-S=500 帧（不超过半拍） -> mixStart = 2*1000 - 500 + 30 = 1530。
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        (double S, double E, double P)[] rows = [(0.1, 0.2, 0.1), (0.1, 0.2, 0.6)];

        var mixed = UttTimingMixer.BuildMulti(source, rows, preCount: 2, tempo: 60, mix: 1.0, sampleRate: rate);

        Assert.Equal(1, mixed.Channels);
        Assert.Equal(3016, mixed.FrameCount);
        Assert.Equal(1f, mixed.Samples[2030], 5);
        Assert.Equal(1f, mixed.Samples[1530], 5);
    }

    [Fact]
    public void BuildMulti_TruncatesToTwentyRows()
    {
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        var rows = new List<(double S, double E, double P)>();
        for (var i = 0; i < 20; i++)
        {
            rows.Add((0.1, 0.2, 0.1));
        }

        // 第 21 行如果参与混音，会在 1530 帧处多出一份声音。
        rows.Add((0.4, 0.5, 0.9));

        var with21 = UttTimingMixer.BuildMulti(source, rows, preCount: 2, tempo: 60, mix: 1.0, sampleRate: rate);
        var with20 = UttTimingMixer.BuildMulti(source, rows.Take(20).ToList(), preCount: 2, tempo: 60, mix: 1.0, sampleRate: rate);

        Assert.Equal(UttTimingMixer.MaxRows, 20);
        Assert.Equal(with20.FrameCount, with21.FrameCount);
        Assert.Equal(with20.Samples, with21.Samples);
        Assert.Equal(0f, with21.Samples[1530], 5);
    }

    [Fact]
    public void BuildMulti_EmptyRows_StillProducesClickTrack()
    {
        var source = ConstantSource(1000, 1.0);

        var mixed = UttTimingMixer.BuildMulti(source, [], preCount: 1, tempo: 60, mix: 0.5, sampleRate: 1000);

        Assert.Equal((2 * 1000) + 16, mixed.FrameCount);
        Assert.NotEqual(0f, mixed.Samples[10]); // click 混入
    }

    /// <summary>50ms 正弦假 click（rate 1000 → 50 帧）。</summary>
    private static float[] FakeClick(int rate = 1000, double seconds = 0.05)
    {
        var length = (int)(rate * seconds);
        var click = new float[length];
        for (var i = 0; i < length; i++)
        {
            click[i] = (float)(500 * Math.Sin(2 * Math.PI * 1000 * i / rate));
        }

        return click;
    }

    [Fact]
    public void BuildMulti_UsesProvidedClickSamples_VerbatimAtEveryBeat()
    {
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        var click = FakeClick(rate);
        Assert.Equal(50, click.Length);

        // mix=0：click 增益 1，voice 增益 0。pre=0 → 只有 offset 0 一拍 click。
        var mixed = UttTimingMixer.BuildMulti(source, [], preCount: 0, tempo: 60, mix: 0.0, sampleRate: rate, clickSamples: click);

        Assert.Equal(1000 + 16, mixed.FrameCount);
        for (var i = 0; i < click.Length; i++)
        {
            Assert.Equal(click[i], mixed.Samples[i], 6);
        }

        Assert.Equal(0f, mixed.Samples[click.Length], 6); // click 之后没有残留
    }

    [Fact]
    public void Build_WithClickSamples_PlacesClickAtEachBeatAndOffsetsVoiceByClickLength()
    {
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        var click = FakeClick(rate);

        // pre=1、S=P → voice 的 mixStart = 1*1000 - 0 + clickLength。click 出现在 0 与 1000。
        // mix=0.5 → click 增益 0.5、voice 增益 0.5。
        var mixed = UttTimingMixer.Build(
            source, 0.1, 0.2, 0.1, preCount: 1, tempo: 60, mix: 0.5, sampleRate: rate, clickSamples: click);

        for (var i = 0; i < click.Length; i++)
        {
            Assert.Equal(click[i] * 0.5f, mixed.Samples[i], 5);
            Assert.Equal(click[i] * 0.5f, mixed.Samples[rate + i], 5);
        }

        Assert.Equal(0.5f, mixed.Samples[rate + click.Length], 5); // voice 从 click 末尾开始
    }

    [Fact]
    public void Build_NullClickSamples_FallsBackToSynthesizedClick()
    {
        var source = ConstantSource(1000, 1.0);

        var withNull = UttTimingMixer.Build(source, 0.1, 0.2, 0.1, 2, 60, 0.5, 1000, null);
        var withoutArg = UttTimingMixer.BuildMulti(source, [(0.1, 0.2, 0.1)], 2, 60, 0.5, 1000);

        Assert.Equal(withoutArg.FrameCount, withNull.FrameCount);
        Assert.Equal(withoutArg.Samples, withNull.Samples);
        Assert.NotEqual(0f, withNull.Samples[10]); // 合成短音仍在
    }

    [Fact]
    public void LoadClickSamples_SameRate_ReturnsDecodedMonoSamples()
    {
        var dir = NewTempDir();
        var path = Path.Combine(dir, "click.wav");
        try
        {
            File.WriteAllBytes(path, WavTestData.Pcm16([100, -200, 300], sampleRate: 1000));

            var samples = UttTimingMixer.LoadClickSamples(path, 1000);

            Assert.NotNull(samples);
            Assert.Equal(new[] { 100f, -200f, 300f }, samples);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadClickSamples_Stereo_IsDownmixedToMono()
    {
        var dir = NewTempDir();
        var path = Path.Combine(dir, "click.wav");
        try
        {
            // 帧：[100,300]、[-200,-400] → 平均 200、-300。
            File.WriteAllBytes(path, WavTestData.Pcm16([100, 300, -200, -400], sampleRate: 1000, channels: 2));

            var samples = UttTimingMixer.LoadClickSamples(path, 1000);

            Assert.Equal(new[] { 200f, -300f }, samples);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadClickSamples_ResamplesLinearlyToRequestedRate()
    {
        var dir = NewTempDir();
        var path = Path.Combine(dir, "click.wav");
        try
        {
            File.WriteAllBytes(path, WavTestData.Pcm16([0, 100], sampleRate: 1000));

            var samples = UttTimingMixer.LoadClickSamples(path, 2000);

            Assert.NotNull(samples);
            Assert.Equal(4, samples!.Length);
            Assert.Equal(0f, samples[0], 6);
            Assert.Equal(50f, samples[1], 6);
            Assert.Equal(100f, samples[2], 6);
            Assert.Equal(100f, samples[3], 6);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadClickSamples_MissingOrBrokenFile_ReturnsNull()
    {
        var dir = NewTempDir();
        try
        {
            Assert.Null(UttTimingMixer.LoadClickSamples(Path.Combine(dir, "nope.wav"), 44100));
            Assert.Null(UttTimingMixer.LoadClickSamples(null, 44100));
            Assert.Null(UttTimingMixer.LoadClickSamples(string.Empty, 44100));

            var broken = Path.Combine(dir, "broken.wav");
            File.WriteAllBytes(broken, [1, 2, 3, 4]);
            Assert.Null(UttTimingMixer.LoadClickSamples(broken, 44100));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BuildMulti_CropsClickToBeatSeconds_LikeTclCrop()
    {
        // 旧版 doUttTimingSettings（proc-setParam.tcl:2896-2906）：
        // beatLength = int(sampleRate*60/tempo)；click 先 crop 0 [beatLength-1]（一拍），
        // 再拼 preCount 次 → 预卷长度 (preCount+1)*beat。
        // click 2.0s、beat 0.6s：裁成 0.6s；pre=1 → 预卷 1.2s，总长 +16 帧填充。
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        var click = new float[rate * 2]; // 2.0s
        Array.Fill(click, 0.25f);

        var mixed = UttTimingMixer.BuildMulti(
            source, [], preCount: 1, tempo: 100, mix: 0.0,
            sampleRate: rate, clickSamples: click, beatSeconds: 0.6);

        Assert.Equal(600, (int)(rate * 0.6)); // beat 帧数（文档化的期望）
        Assert.Equal(1216, mixed.FrameCount); // (1+1)*600 + 16
        Assert.Equal(0.25f, mixed.Samples[0], 5);
        Assert.Equal(0.25f, mixed.Samples[599], 5);
        Assert.Equal(0.25f, mixed.Samples[600], 5); // 第二拍从 beat 处开始
        Assert.Equal(0f, mixed.Samples[1200], 5);    // 一拍之后没有残留（2s click 已被裁掉）
    }

    [Fact]
    public void BuildMulti_ClickCrop_ShiftsVoiceByCroppedLength()
    {
        // 同一 click（2.0s）裁成 0.6s 后，voice 的 mixStart = pre*beat + clickLength = 600+600。
        const int rate = 1000;
        var source = ConstantSource(rate, 1.0);
        var click = new float[rate * 2];
        Array.Fill(click, 0.25f);

        var mixed = UttTimingMixer.BuildMulti(
            source, [(0.0, 0.1, 0.0)], preCount: 1, tempo: 100, mix: 1.0,
            sampleRate: rate, clickSamples: click, beatSeconds: 0.6);

        Assert.Equal(1f, mixed.Samples[1200], 5); // voice 从裁剪后的预卷末尾开始
    }

    [Fact]
    public void LoadClickSamples_WithBeatSeconds_CropsToOneBeat()
    {
        var dir = NewTempDir();
        var path = Path.Combine(dir, "click.wav");
        try
        {
            File.WriteAllBytes(path, WavTestData.Pcm16([100, -200, 300, -400, 500], sampleRate: 1000));

            var cropped = UttTimingMixer.LoadClickSamples(path, 1000, beatSeconds: 0.003);
            var full = UttTimingMixer.LoadClickSamples(path, 1000);

            Assert.Equal(3, cropped!.Length);
            Assert.Equal(5, full!.Length);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-click-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
