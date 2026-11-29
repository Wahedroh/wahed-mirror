using WahedMirror.Core;

namespace WahedMirror.Core.Tests;

public static class SettingsStoreTests
{
    static string TempFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "wm-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "settings.json");
    }

    [Test]
    public static void MissingFile_ReturnsDefaults() =>
        Check.Equal(new MirrorSettings(), SettingsStore.Load(TempFile()));

    [Test]
    public static void CorruptFile_ReturnsDefaults()
    {
        foreach (var content in new[] { "", "{not json", "null", "[1,2]", "{\"Resolution\":\"Banana\"}" })
        {
            string p = TempFile();
            File.WriteAllText(p, content);
            Check.Equal(new MirrorSettings(), SettingsStore.Load(p));
        }
    }

    [Test]
    public static void SaveThenLoad_RoundTrips()
    {
        string p = TempFile();
        var s = new MirrorSettings("ห้อง Change", MirrorResolution.IPadNative, 60, false, false);
        SettingsStore.Save(p, s);
        Check.Equal(s, SettingsStore.Load(p));
    }

    [Test]
    public static void Load_NormalizesBadValues()
    {
        string p = TempFile();
        File.WriteAllText(p, "{\"ServerName\":\"  \",\"Fps\":45}");
        Check.Equal(new MirrorSettings(), SettingsStore.Load(p));
    }
}

public static class LogBufferTests
{
    [Test]
    public static void KeepsOnlyLastCapacity()
    {
        var b = new LogBuffer(3);
        foreach (var i in Enumerable.Range(1, 5)) b.Add($"l{i}");
        Check.Equal(new[] { "l3", "l4", "l5" }, b.Lines.ToArray());
    }

    [Test]
    public static void Tail_JoinsLastN()
    {
        var b = new LogBuffer();
        b.Add("a"); b.Add("b"); b.Add("c");
        Check.Equal("b\r\nc", b.Tail(2));
    }

    [Test]
    public static void Tail_MoreThanAvailable_ReturnsAll()
    {
        var b = new LogBuffer();
        b.Add("only");
        Check.Equal("only", b.Tail(10));
    }
}

public static class FirewallCommandTests
{
    [Test]
    public static void PathWithSpacesAndThai_IsQuoted() => Check.Equal(
        "advfirewall firewall add rule name=\"Wahed Mirror\" dir=in action=allow program=\"C:\\Users\\ครู\\My Apps\\WahedMirror\\uxplay\\bin\\uxplay.exe\" enable=yes profile=private",
        FirewallCommand.NetshArgs(@"C:\Users\ครู\My Apps\WahedMirror\uxplay\bin\uxplay.exe"));
}
