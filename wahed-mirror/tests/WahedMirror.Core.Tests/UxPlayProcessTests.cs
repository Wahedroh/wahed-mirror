using WahedMirror.Core;

namespace WahedMirror.Core.Tests;

// Uses small shell scripts as a stand-in for uxplay.exe (runs where /bin/sh exists; skipped on Windows CI).
public static class UxPlayProcessTests
{
    static string FakeExe(string body)
    {
        string root = Path.Combine(Path.GetTempPath(), "wm-proc-" + Guid.NewGuid().ToString("N"), "uxplay");
        string bin = Path.Combine(root, "bin");
        Directory.CreateDirectory(bin);
        string exe = Path.Combine(bin, "uxplay.exe");
        File.WriteAllText(exe, "#!/bin/sh\n" + body + "\n");
        File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return exe;
    }

    static bool Skip => OperatingSystem.IsWindows();

    [Test]
    public static void Environment_PointsGStreamerAtBundle()
    {
        string exe = Path.Combine("C:", "Apps", "Wahed Mirror", "uxplay", "bin", "uxplay.exe");
        var env = UxPlayProcess.BuildEnvironment(exe, "OLDPATH");
        string root = Path.Combine("C:", "Apps", "Wahed Mirror", "uxplay");
        string plugins = Path.Combine(root, "lib", "gstreamer-1.0");
        Check.Equal(plugins, env["GST_PLUGIN_PATH"]);
        Check.Equal(plugins, env["GST_PLUGIN_SYSTEM_PATH"]);
        Check.Equal(Path.Combine(root, "libexec", "gstreamer-1.0", "gst-plugin-scanner.exe"), env["GST_PLUGIN_SCANNER"]);
        Check.Equal(Path.Combine(root, "bin") + Path.PathSeparator + "OLDPATH", env["PATH"]);
    }

    [Test]
    public static void Start_PassesArgsAndCapturesOutput()
    {
        if (Skip) return;
        var log = new LogBuffer();
        using var p = new UxPlayProcess(FakeExe("for a in \"$@\"; do echo \"arg:$a\"; done; echo err >&2"), log);
        var exited = new ManualResetEventSlim();
        p.Exited += _ => exited.Set();
        p.Start(new MirrorSettings(ServerName: "ครู วาเฮด"));
        Check.True(exited.Wait(5000), "process should exit");
        Thread.Sleep(200); // let async output drain
        Check.True(log.Lines.Contains("arg:ครู วาเฮด"), "name passed as one argument: " + log.Tail(20));
        Check.True(log.Lines.Contains("err"), "stderr captured");
    }

    [Test]
    public static void UnexpectedExit_ReportsCodeAndNotRequested()
    {
        if (Skip) return;
        using var p = new UxPlayProcess(FakeExe("exit 3"), new LogBuffer());
        int code = -1; var exited = new ManualResetEventSlim();
        p.Exited += c => { code = c; exited.Set(); };
        p.Start(new MirrorSettings());
        Check.True(exited.Wait(5000), "process should exit");
        Check.Equal(3, code);
        Check.True(!p.StopRequested, "exit was not requested");
        Check.True(!p.IsRunning, "not running after exit");
    }

    [Test]
    public static void Stop_KillsAndMarksRequested()
    {
        if (Skip) return;
        using var p = new UxPlayProcess(FakeExe("sleep 30"), new LogBuffer());
        var exited = new ManualResetEventSlim();
        p.Exited += _ => exited.Set();
        p.Start(new MirrorSettings());
        Check.True(p.IsRunning, "running after start");
        p.Stop();
        Check.True(exited.Wait(5000), "exited after stop");
        Check.True(p.StopRequested, "stop was requested");
        Check.True(!p.IsRunning, "not running after stop");
    }

    [Test]
    public static void Dispose_WhileRunning_KillsProcess()
    {
        if (Skip) return;
        var p = new UxPlayProcess(FakeExe("sleep 30"), new LogBuffer());
        p.Start(new MirrorSettings());
        int pid = p.ProcessId!.Value;
        p.Dispose();
        bool alive;
        try { alive = !System.Diagnostics.Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { alive = false; }
        Check.True(!alive, "no orphan process after dispose");
    }

    [Test]
    public static void Start_WhenAlreadyRunning_Throws()
    {
        if (Skip) return;
        using var p = new UxPlayProcess(FakeExe("sleep 30"), new LogBuffer());
        p.Start(new MirrorSettings());
        bool threw = false;
        try { p.Start(new MirrorSettings()); } catch (InvalidOperationException) { threw = true; }
        Check.True(threw, "second Start must throw");
    }
}
