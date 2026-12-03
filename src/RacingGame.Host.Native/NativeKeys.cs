using RacingGame.Controls;

namespace RacingGame.Host.Native;

/// <summary>Codes <c>Godot.Key</c> (Godot 4) des touches clavier, communs à tous les clients natifs.</summary>
internal static class NativeKeys
{
    internal const int Space = 32, Escape = 4194305, Tab = 4194306, Backspace = 4194308, Enter = 4194309,
        Left = 4194319, Up = 4194320, Right = 4194321, Down = 4194322, Shift = 4194325, Ctrl = 4194326, Alt = 4194328,
        F1 = 4194332, F7 = 4194338, F8 = 4194339, F9 = 4194340, F10 = 4194341, KpSubtract = 4194435, KpAdd = 4194437;

    internal static readonly InputElement[] Elements = Build();

    internal static readonly KeyboardBindings DefaultKeyboard = new(Left, Right, Up, Down, Space, 'R', 'C', F7, F8, 'I', 'V',
        KpAdd, KpSubtract, F9, F10);

    private static InputElement[] Build()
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
