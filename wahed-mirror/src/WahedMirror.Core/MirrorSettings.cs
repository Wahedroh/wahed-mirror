namespace WahedMirror.Core;

public enum MirrorResolution { R720, R1080, IPadNative }

public sealed record MirrorSettings(
    string ServerName = MirrorSettings.DefaultName,
    MirrorResolution Resolution = MirrorResolution.R1080,
    int Fps = 30,
    bool LowLatency = true,
    bool Audio = true)
{
    public const string DefaultName = "Wahed Mirror";

    /// <summary>Trimmed name (blank → default), fps limited to 30/60, unknown resolution → 1080p.</summary>
    public MirrorSettings Normalize() => this with
    {
        ServerName = string.IsNullOrWhiteSpace(ServerName) ? DefaultName : ServerName.Trim(),
        Fps = Fps == 60 ? 60 : 30,
        Resolution = Enum.IsDefined(Resolution) ? Resolution : MirrorResolution.R1080,
    };
}
