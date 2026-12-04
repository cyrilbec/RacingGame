using System.Runtime.InteropServices;

namespace RacingGame.Controls.DirectInput;

/// <summary>Premier plan Windows (contrat-lien.md) : le processus qui tient le premier plan y met la fenêtre de l'autre.</summary>
public static partial class WindowFocus
{
    private const int RestoreCommand = 9;   // SW_RESTORE

    /// <summary>Restaure si iconifiée, puis premier plan ; poignée nulle : faux.</summary>
    public static bool BringToFront(nint window)
    {
        if (window == 0 || !OperatingSystem.IsWindows()) return false;
        if (IsIconic(window)) ShowWindowAsync(window, RestoreCommand);
        return SetForegroundWindow(window);
    }

    public static bool IsForeground(nint window) => window != 0 && OperatingSystem.IsWindows() && GetForegroundWindow() == window;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();
}
