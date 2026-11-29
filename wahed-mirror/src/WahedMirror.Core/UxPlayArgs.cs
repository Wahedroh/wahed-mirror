namespace WahedMirror.Core;

/// <summary>Builds the uxplay.exe argument list. Pass it via ProcessStartInfo.ArgumentList, never as a joined string.</summary>
public static class UxPlayArgs
{
    public static string ResolutionText(MirrorResolution r) => r switch
    {
        MirrorResolution.R720 => "1280x720",
        MirrorResolution.IPadNative => "2160x1620",
        _ => "1920x1080",
    };

    public static IReadOnlyList<string> Build(MirrorSettings s)
    {
        s = s.Normalize();
        var args = new List<string>
        {
            "-n", s.ServerName, "-nh",
            "-s", ResolutionText(s.Resolution),
            "-fps", s.Fps.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "-vs", "d3d11videosink",
        };
        if (s.LowLatency) args.AddRange(["-vsync", "no"]);
        if (!s.Audio) args.AddRange(["-as", "0"]);
        return args;
    }
}
