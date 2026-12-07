namespace RacingGame.Host;

/// <summary>Racine de composition : l'unique type que le client instancie par nom ; délègue à <see cref="HostFactory"/>.</summary>
public sealed class HostComposer : IHostFactory, ILauncherFactory
{
    private readonly HostFactory _factory = new();

    public IHostStartup Startup => _factory.Startup;
    public IHostReplays Replays => _factory.Replays;
    public IHostUserData UserData => _factory.UserData;
    public IHostCatalog Catalog => _factory.Catalog;
    public IHostSettings Settings(string userDataDirectory) => _factory.Settings(userDataDirectory);
    public IPresentationServices Presentation => _factory.Presentation;
    public IHostDescriptions Descriptions => _factory.Descriptions;
    public ILauncherServices Launcher => _factory.Launcher;

    public IHostServices Open(in HostLaunch launch) => _factory.Open(in launch);
}
