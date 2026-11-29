namespace WahedMirror.Core;

/// <summary>Thread-safe ring of the most recent log lines (uxplay stdout/stderr arrive on worker threads).</summary>
public sealed class LogBuffer(int capacity = 200)
{
    readonly Queue<string> _lines = new();
    readonly object _gate = new();

    public void Add(string line)
    {
        lock (_gate)
        {
            _lines.Enqueue(line);
            while (_lines.Count > capacity) _lines.Dequeue();
        }
    }

    public IReadOnlyList<string> Lines
    {
        get { lock (_gate) return _lines.ToArray(); }
    }

    public string Tail(int n)
    {
        lock (_gate) return string.Join("\r\n", _lines.Skip(Math.Max(0, _lines.Count - n)));
    }
}
