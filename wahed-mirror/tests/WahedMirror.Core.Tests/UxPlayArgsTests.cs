using WahedMirror.Core;
namespace WahedMirror.Core.Tests;

public static class UxPlayArgsTests
{
    [Test]
    public static void Defaults_ProduceExpectedArgs() => Check.Equal(
        new[] { "-n", "Wahed Mirror", "-nh", "-s", "1920x1080", "-fps", "30", "-vs", "d3d11videosink", "-vsync", "no" },
        UxPlayArgs.Build(new MirrorSettings()).ToArray());

    [Test]
    public static void AudioOff_AddsAs0() =>
        Check.Equal(new[] { "-as", "0" }, UxPlayArgs.Build(new MirrorSettings(Audio: false)).TakeLast(2).ToArray());

    [Test]
    public static void LowLatencyOff_OmitsVsync() =>
        Check.True(!UxPlayArgs.Build(new MirrorSettings(LowLatency: false)).Contains("-vsync"), "-vsync must be absent");

    [Test]
    public static void Resolution_720() =>
        Check.Equal("1280x720", UxPlayArgs.Build(new MirrorSettings(Resolution: MirrorResolution.R720))[4]);

    [Test]
    public static void Resolution_IPadNative() =>
        Check.Equal("2160x1620", UxPlayArgs.Build(new MirrorSettings(Resolution: MirrorResolution.IPadNative))[4]);

    [Test]
    public static void Fps60_Passed() =>
        Check.Equal("60", UxPlayArgs.Build(new MirrorSettings(Fps: 60))[6]);

    [Test]
    public static void BlankName_FallsBack()
    {
        Check.Equal("Wahed Mirror", UxPlayArgs.Build(new MirrorSettings(ServerName: ""))[1]);
        Check.Equal("Wahed Mirror", UxPlayArgs.Build(new MirrorSettings(ServerName: "   "))[1]);
    }

    [Test]
    public static void ThaiNameWithSpacesAndQuotes_Intact() =>
        Check.Equal("ครู \"วาเฮด\" iPad", UxPlayArgs.Build(new MirrorSettings(ServerName: "  ครู \"วาเฮด\" iPad "))[1]);

    [Test]
    public static void InvalidFps_Becomes30()
    {
        Check.Equal("30", UxPlayArgs.Build(new MirrorSettings(Fps: 0))[6]);
        Check.Equal("30", UxPlayArgs.Build(new MirrorSettings(Fps: 45))[6]);
    }
}
