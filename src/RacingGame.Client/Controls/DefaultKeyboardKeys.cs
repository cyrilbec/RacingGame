using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.Controls;

/// <summary>Touches clavier par défaut du profil créé au premier lancement.</summary>
internal static class DefaultKeyboardKeys
{
    internal static readonly KeyboardBindings Keys = new((int)Key.Left, (int)Key.Right, (int)Key.Up,
        (int)Key.Down, (int)Key.Space, (int)Key.R, (int)Key.C, (int)Key.F7, (int)Key.F8, (int)Key.I, (int)Key.V,
        (int)Key.KpAdd, (int)Key.KpSubtract, (int)Key.F9, (int)Key.F10);
}
