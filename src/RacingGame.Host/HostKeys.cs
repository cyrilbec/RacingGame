using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>
/// Codes des touches de la frontière (contrat-frontiere.md) : ceux de <c>Godot.Key</c> (Godot 4), lus comme des positions physiques
/// (nom de la touche sur un clavier QWERTY américain). C'est l'espace des profils et de <c>rg_keys.h</c>.
/// </summary>
public static class HostKeys
{
    public const int Space = 32;
    public const int Digit0 = 48, Digit1 = 49, Digit2 = 50, Digit3 = 51, Digit4 = 52, Digit5 = 53, Digit6 = 54, Digit7 = 55, Digit8 = 56, Digit9 = 57;
    public const int A = 65, B = 66, C = 67, D = 68, E = 69, F = 70, G = 71, H = 72, I = 73, J = 74, K = 75, L = 76, M = 77,
        N = 78, O = 79, P = 80, Q = 81, R = 82, S = 83, T = 84, U = 85, V = 86, W = 87, X = 88, Y = 89, Z = 90;
    public const int Escape = 4194305, Tab = 4194306, Backspace = 4194308, Enter = 4194309;
    public const int Home = 4194317, End = 4194318;
    public const int Left = 4194319, Up = 4194320, Right = 4194321, Down = 4194322;
    public const int PageUp = 4194323, PageDown = 4194324;
    public const int Shift = 4194325, Ctrl = 4194326, Alt = 4194328;
    public const int F1 = 4194332, F2 = 4194333, F3 = 4194334, F4 = 4194335, F5 = 4194336, F6 = 4194337, F7 = 4194338, F8 = 4194339,
        F9 = 4194340, F10 = 4194341, F11 = 4194342, F12 = 4194343;
    public const int KpSubtract = 4194435, KpAdd = 4194437;

    /// <summary>Éléments du clavier composés par l'hôte (62 touches).</summary>
    public static IReadOnlyList<InputElement> Elements { get; } = BuildElements();

    /// <summary>Touches du profil clavier créé au premier lancement.</summary>
    public static KeyboardBindings DefaultKeyboard { get; } = new(Left, Right, Up, Down, Space, R, C, F7, F8, I, V, KpAdd, KpSubtract, F9, F10);

    private static InputElement[] BuildElements()
    {
        List<InputElement> list = [];
        for (char c = 'A'; c <= 'Z'; c++) Add(list, c, c.ToString());
        for (char c = '0'; c <= '9'; c++) Add(list, c, c.ToString());
        for (int i = 0; i < 12; i++) Add(list, F1 + i, "F" + (i + 1));
        Add(list, Space, "Space");
        Add(list, Escape, "Escape");
        Add(list, Tab, "Tab");
        Add(list, Backspace, "Backspace");
        Add(list, Enter, "Enter");
        Add(list, Left, "Left");
        Add(list, Right, "Right");
        Add(list, Up, "Up");
        Add(list, Down, "Down");
        Add(list, Shift, "Shift");
        Add(list, Ctrl, "Ctrl");
        Add(list, Alt, "Alt");
        Add(list, KpAdd, "KpAdd");
        Add(list, KpSubtract, "KpSubtract");
        return [.. list];
    }

    private static void Add(List<InputElement> list, int code, string name) => list.Add(new InputElement(InputKind.Key, code, name, 0, 1));
}
