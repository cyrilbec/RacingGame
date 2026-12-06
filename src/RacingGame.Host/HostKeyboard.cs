using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>Clavier composé par l'hôte à partir des codes de <see cref="HostKeys"/> : éléments et profil clavier par défaut.</summary>
public static class HostKeyboard
{
    /// <summary>Éléments du clavier composés par l'hôte (62 touches).</summary>
    public static IReadOnlyList<InputElement> Elements { get; } = BuildElements();

    /// <summary>Touches du profil clavier créé au premier lancement.</summary>
    public static KeyboardBindings Default { get; } = new(HostKeys.Left, HostKeys.Right, HostKeys.Up, HostKeys.Down, HostKeys.Space, HostKeys.R, HostKeys.C, HostKeys.F7, HostKeys.F8, HostKeys.I, HostKeys.V, HostKeys.KpAdd, HostKeys.KpSubtract, HostKeys.F9, HostKeys.F10);

    private static InputElement[] BuildElements()
    {
        List<InputElement> list = [];
        for (char c = 'A'; c <= 'Z'; c++) Add(list, c, c.ToString());
        for (char c = '0'; c <= '9'; c++) Add(list, c, c.ToString());
        for (int i = 0; i < 12; i++) Add(list, HostKeys.F1 + i, "F" + (i + 1));
        Add(list, HostKeys.Space, "Space");
        Add(list, HostKeys.Escape, "Escape");
        Add(list, HostKeys.Tab, "Tab");
        Add(list, HostKeys.Backspace, "Backspace");
        Add(list, HostKeys.Enter, "Enter");
        Add(list, HostKeys.Left, "Left");
        Add(list, HostKeys.Right, "Right");
        Add(list, HostKeys.Up, "Up");
        Add(list, HostKeys.Down, "Down");
        Add(list, HostKeys.Shift, "Shift");
        Add(list, HostKeys.Ctrl, "Ctrl");
        Add(list, HostKeys.Alt, "Alt");
        Add(list, HostKeys.KpAdd, "KpAdd");
        Add(list, HostKeys.KpSubtract, "KpSubtract");
        return [.. list];
    }

    private static void Add(List<InputElement> list, int code, string name) => list.Add(new InputElement(InputKind.Key, code, name, 0, 1));
}
