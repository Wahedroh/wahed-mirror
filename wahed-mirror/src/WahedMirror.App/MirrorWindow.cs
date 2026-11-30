using System.Runtime.InteropServices;
using System.Text;

namespace WahedMirror.App;

/// <summary>
/// Makes uxplay's video window borderless-fullscreen on the monitor it is on, and restores it.
/// The window belongs to another process (uxplay.exe), so this works through Win32 window handles.
/// </summary>
sealed class MirrorWindow
{
    IntPtr _hwnd;
    long _savedStyle;
    RECT _savedRect;

    public bool IsFullscreen { get; private set; }

    /// <summary>Visible top-level window owned by the process, or IntPtr.Zero (no iPad connected yet).</summary>
    public static IntPtr Find(int processId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid != processId || !IsWindowVisible(h)) return true;
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            if (sb.Length == 0) return true;   // skip hidden helper windows
            found = h;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>Toggles fullscreen. Returns false when there is no video window yet.</summary>
    public bool Toggle(int processId)
    {
        if (IsFullscreen && IsWindow(_hwnd)) { Restore(); return true; }
        IsFullscreen = false;

        IntPtr h = Find(processId);
        if (h == IntPtr.Zero) return false;
        _hwnd = h;
        _savedStyle = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
        GetWindowRect(h, out _savedRect);

        var screen = Screen.FromHandle(h).Bounds;
        long style = (_savedStyle & ~WS_OVERLAPPEDWINDOW) | WS_POPUP;
        SetWindowLongPtr(h, GWL_STYLE, new IntPtr(style));
        SetWindowPos(h, HWND_TOP, screen.X, screen.Y, screen.Width, screen.Height, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        SetForegroundWindow(h);
        IsFullscreen = true;
        return true;
    }

    public void Restore()
    {
        if (IsFullscreen && IsWindow(_hwnd))
        {
            SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(_savedStyle));
            SetWindowPos(_hwnd, HWND_TOP, _savedRect.Left, _savedRect.Top,
                _savedRect.Right - _savedRect.Left, _savedRect.Bottom - _savedRect.Top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        }
        IsFullscreen = false;
    }

    /// <summary>Call when uxplay exits: the window is gone, nothing to restore.</summary>
    public void Forget() { IsFullscreen = false; _hwnd = IntPtr.Zero; }

    /// <summary>True when the fullscreen window was closed or replaced (e.g. iPad reconnected).</summary>
    public bool IsStale => IsFullscreen && !IsWindow(_hwnd);

    const int GWL_STYLE = -16;
    const long WS_POPUP = 0x80000000L;
    const long WS_OVERLAPPEDWINDOW = 0x00CF0000L;
    const uint SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
    static readonly IntPtr HWND_TOP = IntPtr.Zero;

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
}
