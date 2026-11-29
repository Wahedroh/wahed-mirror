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

    /// <summary>Longest name UxPlay's mDNS can advertise safely (DNS label limit 63 bytes minus the "MAC@" prefix).</summary>
    public const int MaxNameBytes = 50;

    /// <summary>Clean name (see <see cref="CleanName"/>), fps limited to 30/60, unknown resolution → 1080p.</summary>
    public MirrorSettings Normalize() => this with
    {
        ServerName = CleanName(ServerName),
        Fps = Fps == 60 ? 60 : 30,
        Resolution = Enum.IsDefined(Resolution) ? Resolution : MirrorResolution.R1080,
    };

    /// <summary>
    /// '.' would split the mDNS name into labels → replaced by space; a leading '-' would be read by uxplay as an option → removed;
    /// capped at <see cref="MaxNameBytes"/> UTF-8 bytes without splitting a Thai character and its marks; blank → default.
    /// </summary>
    public static string CleanName(string? name)
    {
        string n = (name ?? "").Replace('.', ' ').TrimEnd();
        int start = 0;
        while (start < n.Length && (n[start] == '-' || char.IsWhiteSpace(n[start]))) start++;
        n = n[start..];
        var sb = new System.Text.StringBuilder();
        int bytes = 0;
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(n);
        while (e.MoveNext())
        {
            string el = e.GetTextElement();
            int b = System.Text.Encoding.UTF8.GetByteCount(el);
            if (bytes + b > MaxNameBytes) break;
            sb.Append(el);
            bytes += b;
        }
        n = sb.ToString().Trim();
        return n.Length == 0 ? DefaultName : n;
    }
}
