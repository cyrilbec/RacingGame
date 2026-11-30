using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RacingGame.Controls.DirectInput;

internal static class WindowsWheelPlatform
{
    private const uint GetRoot = 2;

    public static nint GetOwnedTopLevelWindow(nint window)
    {
        // The editor's embedded child HWND is not a valid cooperative window for this process.
        if (window == 0) return 0;
        nint root = GetAncestor(window, GetRoot);
        return root != 0 && GetWindowThreadProcessId(root, out uint process) != 0 && process == (uint)Environment.ProcessId
            ? root : 0;
    }

    public static bool IsForeground(nint window) => window != 0 && GetForegroundWindow() == window;

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
