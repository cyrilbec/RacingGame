namespace RacingGame.Host;

/// <summary>Racine de composition : l'unique type que le client instancie par nom ; délègue à <see cref="HostFactory"/>.</summary>
public sealed class HostComposer : IHostFactory
{
    private readonly HostFactory _factory = new();

    public IHostReplays Replays => _factory.Replays;
    public IHostUserData UserData => _factory.UserData;
    public IPresentationServices Presentation => _factory.Presentation;
    public IHostDescriptions Descriptions => _factory.Descriptions;
    public ILauncherServices Launcher => _factory.Launcher;

    public IHostServices Open(in HostLaunch launch) => _factory.Open(in launch);
}
