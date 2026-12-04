namespace RacingGame.Host;

/// <summary>Réglages d'un moteur côté launcher (contrat-session.md).</summary>
public sealed class HostUserData : IDisposable
{
    public static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown = null) => throw new NotImplementedException();
    /// <summary>Variante de vérification : backends de commandes fournis (périphériques simulés), sans matériel.</summary>
    internal static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown, IReadOnlyList<RacingGame.Controls.IControlBackend> backends) => throw new NotImplementedException();
    public OptionCatalog Options => throw new NotImplementedException();
    public HostControls Controls => throw new NotImplementedException();
    public bool IsReadOnly => throw new NotImplementedException();
    public void Update(double deltaSeconds) => throw new NotImplementedException();
    public void Reload() => throw new NotImplementedException();
    public void Flush() => throw new NotImplementedException();
    public void Dispose() => throw new NotImplementedException();
}
