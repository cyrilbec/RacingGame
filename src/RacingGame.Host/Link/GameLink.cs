using System.IO.Pipes;

namespace RacingGame.Host;

/// <summary>Client du tube (côté jeu) : connexion dans <see cref="GameHost.Start"/>.</summary>
internal sealed class GameLink : LinkEndpoint
{
    private volatile bool _welcomed;
    private long _launcherWindow;

    private GameLink(NamedPipeClientStream client, Action<HostLogLevel, string>? log) : base(client, log) { }

    /// <summary>Se connecte et envoie <c>hello</c> ; null si la connexion échoue dans le délai.</summary>
    public static GameLink? TryConnect(string name, string engine, nint window, int timeoutMilliseconds, Action<HostLogLevel, string>? log = null)
    {
        NamedPipeClientStream client = new(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { client.Connect(timeoutMilliseconds); }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            client.Dispose();
            return null;
        }
        GameLink link = new(client, log);
        link.StartReading(true);
        link.Send(new HelloMessage(LinkProtocol.Version, engine, Environment.ProcessId, window));
        return link;
    }

    public nint LauncherWindow => (nint)Interlocked.Read(ref _launcherWindow);

    /// <summary>Vrai une fois <c>welcome</c> reçu (version acceptée).</summary>
    public bool Welcomed => _welcomed;

    protected override bool Handshaken => _welcomed;

    protected override bool Handle(ILinkMessage message)
    {
        if (message is not WelcomeMessage welcome) return false;
        if (welcome.Version != LinkProtocol.Version)
        {
            Warn($"Lien du launcher refusé : version {welcome.Version}, attendue {LinkProtocol.Version}.");
            Close();
            return true;
        }
        Interlocked.Exchange(ref _launcherWindow, welcome.Window);
        _welcomed = true;
        return true;
    }
}
