namespace RacingGame.Host.Features;

/// <summary>Une fonctionnalité de l'hôte : sa fabrique (null = éteinte, rien n'est composé), les champs de <see cref="FrameView"/> qu'elle écrit et son registre.</summary>
internal sealed record HostFeatureEntry(
    string Name,
    Func<HostFeatureContext, IHostFeature?> Create,
    string[] Writes,
    FeatureRegistry Registry,
    double BudgetMicroseconds = 5,
    double BudgetShare = 0.01);

/// <summary>Écrivain hors modules (« constructeur », « hôte ») et champs de premier niveau de <see cref="FrameView"/> qu'il écrit.</summary>
internal sealed record CoreWriter(string Name, string[] Writes);

/// <summary>
/// Data : chemin sous <c>content/</c> ou « aucune » ; GodotRead : fichier du client qui lit le bloc, ou « dérogation : raison » ;
/// Scenario : nom exact d'un scénario headless ; Doc : « fichier.md#ancre ».
/// </summary>
internal sealed record FeatureRegistry(string Data, string GodotRead, string Scenario, string Doc);
