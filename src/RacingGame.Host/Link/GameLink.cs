namespace RacingGame.Host;

/// <summary>Client du tube (côté jeu) : connexion dans <see cref="GameHost.Start"/>.</summary>
internal sealed class GameLink : IDisposable
{
    private GameLink() { }

    /// <summary>Se connecte et envoie <c>hello</c> ; null si la connexion échoue dans le délai.</summary>
    public static GameLink? TryConnect(string name, string engine, nint window, int timeoutMilliseconds) => throw new NotImplementedException();

    public bool IsConnected => throw new NotImplementedException();
    public nint LauncherWindow => throw new NotImplementedException();

    /// <summary>Remet au thread appelant les lignes lues ; ferme le lien si <c>welcome</c> porte une autre version.</summary>
    public void Update() => throw new NotImplementedException();

    public bool TryRead(out ILinkMessage message) => throw new NotImplementedException();

    public void Send(ILinkMessage message) => throw new NotImplementedException();

    public void Dispose() { }
}