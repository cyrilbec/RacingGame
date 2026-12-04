using System.IO.Pipes;

namespace RacingGame.Host;

/// <summary>Serveur du tube (côté launcher) : un tube par partie, créé avant le démarrage du processus du jeu.</summary>
internal sealed class LauncherLink : LinkEndpoint
{
    private readonly nint _window;
    private readonly NamedPipeServerStream _server;
    private volatile bool _handshaken;
    private volatile int _gamePid;
    private long _gameWindow;

    private LauncherLink(NamedPipeServerStream server, string name, nint window, Action<HostLogLevel, string>? log) : base(server, log)
    {
        _server = server;
        Name = name;
        _window = window;
    }

    /// <param name="name">Nom du tube (<c>RacingGame.Link.&lt;pid&gt;.&lt;compteur&gt;</c>).</param>
    /// <param name="window">Poignée de la fenêtre du launcher, envoyée dans <c>welcome</c> (0 sans fenêtre).</param>
    public static LauncherLink Create(string name, nint window, Action<HostLogLevel, string>? log = null)
    {
        NamedPipeServerStream server = new(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        LauncherLink link = new(server, name, window, log);
        link.StartReading(false, token => server.WaitForConnectionAsync(token));
        return link;
    }

    public string Name { get; }
    public int GamePid => _gamePid;
    public nint GameWindow => (nint)Interlocked.Read(ref _gameWindow);

    protected override bool Handshaken => _handshaken;

    protected override bool Handle(ILinkMessage message)
    {
        if (message is not HelloMessage hello) return false;
        if (hello.Version != LinkProtocol.Version)
        {
            Warn($"Lien du jeu refusé : version {hello.Version}, attendue {LinkProtocol.Version}.");
            Close();
            return true;
        }
        _gamePid = hello.Pid;
        Interlocked.Exchange(ref _gameWindow, hello.Window);
        _handshaken = true;
        Send(new WelcomeMessage(LinkProtocol.Version, Environment.ProcessId, _window));
        return true;
    }
}
