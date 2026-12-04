namespace RacingGame.Controls.DirectInput;

/// <summary>Premier plan Windows (contrat-lien.md) : le processus qui tient le premier plan y met la fenêtre de l'autre.</summary>
public static class WindowFocus
{
    /// <summary>Restaure si iconifiée, puis premier plan ; poignée nulle : faux.</summary>
    public static bool BringToFront(nint window) => throw new NotImplementedException();

    public static bool IsForeground(nint window) => throw new NotImplementedException();
}