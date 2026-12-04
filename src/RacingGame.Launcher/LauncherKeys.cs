using Avalonia.Input;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Seule table du launcher : position physique d'Avalonia vers code de <see cref="HostKeys"/>.</summary>
internal static class LauncherKeys
{
    private static readonly Dictionary<PhysicalKey, int> Codes = Build();

    public static bool TryGet(PhysicalKey key, out int code) => Codes.TryGetValue(key, out code);

    private static Dictionary<PhysicalKey, int> Build()
    {
        Dictionary<PhysicalKey, int> map = new()
        {
            [PhysicalKey.Space] = HostKeys.Space,
            [PhysicalKey.Escape] = HostKeys.Escape,
            [PhysicalKey.Tab] = HostKeys.Tab,
            [PhysicalKey.Backspace] = HostKeys.Backspace,
            [PhysicalKey.Enter] = HostKeys.Enter,
            [PhysicalKey.Home] = HostKeys.Home,
            [PhysicalKey.End] = HostKeys.End,
            [PhysicalKey.ArrowLeft] = HostKeys.Left,
            [PhysicalKey.ArrowUp] = HostKeys.Up,
            [PhysicalKey.ArrowRight] = HostKeys.Right,
            [PhysicalKey.ArrowDown] = HostKeys.Down,
            [PhysicalKey.PageUp] = HostKeys.PageUp,
            [PhysicalKey.PageDown] = HostKeys.PageDown,
            [PhysicalKey.ShiftLeft] = HostKeys.Shift,
            [PhysicalKey.ShiftRight] = HostKeys.Shift,
            [PhysicalKey.ControlLeft] = HostKeys.Ctrl,
            [PhysicalKey.ControlRight] = HostKeys.Ctrl,
            [PhysicalKey.AltLeft] = HostKeys.Alt,
            [PhysicalKey.AltRight] = HostKeys.Alt,
            [PhysicalKey.NumPadAdd] = HostKeys.KpAdd,
            [PhysicalKey.NumPadSubtract] = HostKeys.KpSubtract,
        };
        for (int i = 0; i < 26; i++) map[Enum.Parse<PhysicalKey>(((char)('A' + i)).ToString())] = HostKeys.A + i;
        for (int i = 0; i < 10; i++) map[Enum.Parse<PhysicalKey>("Digit" + i)] = HostKeys.Digit0 + i;
        for (int i = 0; i < 12; i++) map[Enum.Parse<PhysicalKey>("F" + (i + 1))] = HostKeys.F1 + i;
        return map;
    }
}
