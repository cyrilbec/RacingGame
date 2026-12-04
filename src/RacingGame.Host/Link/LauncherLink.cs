namespace RacingGame.Host;

/// <summary>Serveur du tube (côté launcher) : un tube par partie, créé avant le démarrage du processus du jeu.</summary>
internal sealed class LauncherLink : IDisposable
{
    private LauncherLink() { }

    /// <param name="name">Nom du tube (<c>RacingGame.Link.&lt;pid&gt;.&lt;compteur&gt;</c>).</param>
    /// <param name="window">Poignée de la fenêtre du launcher, envoyée dans <c>welcome</c> (0 sans fenêtre).</param>
    public static LauncherLink Create(string name, nint window) => throw new NotImplementedException();

    public string Name => throw new NotImplementedException();
    public bool IsConnected => throw new NotImplementedException();
    public int GamePid => throw new NotImplementedException();
    public nint GameWindow => throw new NotImplementedException();

    /// <summary>Remet au thread appelant les lignes lues ; répond <c>welcome</c> à <c>hello</c>, ferme le lien si la version diffère.</summary>
    public void Update() => throw new NotImplementedException();

    /// <summary>Prochain message hors poignée de main ; faux si la file est vide.</summary>
    public bool TryRead(out ILinkMessage message) => throw new NotImplementedException();

    public void Send(ILinkMessage message) => throw new NotImplementedException();

    public void Dispose() { }
}