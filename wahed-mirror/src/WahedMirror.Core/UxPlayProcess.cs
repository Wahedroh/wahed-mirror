using System.Diagnostics;

namespace WahedMirror.Core;

/// <summary>Runs uxplay.exe as a hidden child process, captures its output, and reports when it exits.</summary>
public sealed class UxPlayProcess(string exePath, LogBuffer log) : IDisposable
{
    Process? _process;
    readonly object _gate = new();
    readonly KillOnCloseJob _job = new(); // Windows kills uxplay if Wahed Mirror dies without cleanup

    /// <summary>Raised (on a worker thread) with the exit code whenever uxplay ends.</summary>
    public event Action<int>? Exited;

    /// <summary>True when the last exit was caused by <see cref="Stop"/>.</summary>
    public bool StopRequested { get; private set; }

    public bool IsRunning
    {
        get { lock (_gate) return _process is { HasExited: false }; }
    }

    public int? ProcessId
    {
        get { lock (_gate) return _process?.Id; }
    }

    /// <summary>Environment so the bundled GStreamer is used: exe at &lt;root&gt;/bin, plugins at &lt;root&gt;/lib/gstreamer-1.0.</summary>
    public static Dictionary<string, string> BuildEnvironment(string exePath, string? currentPath)
    {
        string bin = Path.GetDirectoryName(exePath)!;
        string root = Path.GetDirectoryName(bin)!;
        string plugins = Path.Combine(root, "lib", "gstreamer-1.0");
        return new()
        {
            ["GST_PLUGIN_PATH"] = plugins,
            ["GST_PLUGIN_SYSTEM_PATH"] = plugins,
            ["GST_PLUGIN_SCANNER"] = Path.Combine(root, "libexec", "gstreamer-1.0", "gst-plugin-scanner.exe"),
            ["PATH"] = string.IsNullOrEmpty(currentPath) ? bin : bin + Path.PathSeparator + currentPath,
        };
    }

    public void Start(MirrorSettings settings)
    {
        lock (_gate)
        {
            if (_process is { HasExited: false }) throw new InvalidOperationException("uxplay is already running");
            _process?.Dispose();
            StopRequested = false;

            var psi = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(exePath)!,
            };
            foreach (var a in UxPlayArgs.Build(settings)) psi.ArgumentList.Add(a);
            foreach (var (k, v) in BuildEnvironment(exePath, Environment.GetEnvironmentVariable("PATH"))) psi.Environment[k] = v;

            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            // e.Data == null marks EOF of that stream. Exited can fire before BeginOutputReadLine runs (very fast exits),
            // so WaitForExit() alone does not guarantee the last line was read; wait for both EOFs explicitly.
            var stdoutDone = new ManualResetEventSlim();
            var stderrDone = new ManualResetEventSlim();
            p.OutputDataReceived += (_, e) => { if (e.Data is null) stdoutDone.Set(); else log.Add(e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data is null) stderrDone.Set(); else log.Add(e.Data); };
            p.Exited += (_, _) =>
            {
                int code;
                try
                {
                    p.WaitForExit();
                    code = p.ExitCode;
                }
                catch (InvalidOperationException) { code = -1; }
                WaitHandle.WaitAll([stdoutDone.WaitHandle, stderrDone.WaitHandle], TimeSpan.FromSeconds(5));
                Exited?.Invoke(code);
            };
            log.Add($"> uxplay {string.Join(' ', psi.ArgumentList)}");
            p.Start();
            _job.Assign(p);
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _process = p;
        }
    }

    public void Stop()
    {
        Process? p;
        lock (_gate)
        {
            p = _process;
            if (p is null || p.HasExited) return;
            StopRequested = true;
        }
        try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { /* already exited */ }
        p.WaitForExit(3000);
    }

    public void Dispose()
    {
        Stop();
        lock (_gate)
        {
            _process?.Dispose();
            _process = null;
        }
        _job.Dispose();
    }

    /// <summary>Kills uxplay processes left running from this same folder (e.g. after a crash). Returns how many were killed.</summary>
    public static int KillStale(string exePath)
    {
        int killed = 0;
        string name = Path.GetFileNameWithoutExtension(exePath);
        foreach (var p in Process.GetProcessesByName(name))
        {
            using (p)
            {
                try
                {
                    if (!string.Equals(p.MainModule?.FileName, Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase)) continue;
                    p.Kill(entireProcessTree: true);
                    p.WaitForExit(3000);
                    killed++;
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        return killed;
    }
}
