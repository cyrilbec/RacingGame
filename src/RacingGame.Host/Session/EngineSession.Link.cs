namespace RacingGame.Host;

public sealed partial class EngineSession
{
    /// <summary>Le jeu lancé a ouvert le lien (sinon partie autonome).</summary>
    public bool IsLinked => throw new NotImplementedException();

    /// <summary>Prêt : options du dossier utilisateur ; lié : catalogue à distance ; partie hors lien : lecture seule.</summary>
    public IOptionCatalog Options => throw new NotImplementedException();

    /// <summary><c>session</c> ou <c>ffb</c> quand <see cref="State"/> vaut <see cref="EngineSessionState.Paused"/>.</summary>
    public string? PausedPage => throw new NotImplementedException();

    /// <summary>Poignée de la fenêtre du launcher, envoyée dans <c>welcome</c>.</summary>
    public nint WindowHandle { get; set; }

    public void Resume() => throw new NotImplementedException();
    public void Restart() => throw new NotImplementedException();
    public void Quit() => throw new NotImplementedException();
    public void NewSession() => throw new NotImplementedException();
}