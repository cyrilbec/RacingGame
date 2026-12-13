# Contrat — modules de fonctionnalité de l'hôte

Lu par les prompts 02 à 09. Interne à `RacingGame.Host`, dossier `src/RacingGame.Host/Features/`, espace `RacingGame.Host.Features`.

```csharp
internal interface IHostFeature                       // remplace IFramePublisher
{
    string Name { get; }                              // identifiant stable, minuscules, ex. "opponents"
    void Publish(in FrameContext context, ref FrameView view);
}
internal interface IResettableFeature { void Reset(); }            // changement d'essai, facultatif
internal interface IFeatureBlocks { ReadOnlySpan<string> Writes { get; } } // champs de premier niveau de FrameView écrits (nameof)

internal sealed record HostFeatureEntry(
    string Name,
    Func<HostFeatureContext, IHostFeature?> Create,   // null = fonctionnalité éteinte : rien composé
    string[] Writes,                                  // nameof(FrameView.X), disjoints entre entrées
    FeatureRegistry Registry);

internal sealed record FeatureRegistry(string Data, string GodotRead, string Scenario, string Doc);
// Data : chemin sous content/ ou "aucune" ; GodotRead : fichier du client qui lit le bloc, ou "dérogation : <raison>" ;
// Scenario : nom exact d'un scénario headless ; Doc : "<fichier.md>#<ancre>".

internal static class HostFeatures { internal static readonly HostFeatureEntry[] All; } // ordre d'exécution = ordre actuel du Tick
```

- `HostFeatureContext` : ce dont les modules ont besoin à la composition (options, `Composed`, `HostBuffers`, coordonnées, spécifications, conditions, réglages utilisateur) et un accès typé aux autres modules déjà créés (`T? Get<T>()`) pour les sources croisées (`WeatherPublisher.Sources`, `FogScaleSource`, `SunHazeSource`, `DayNumberSource`). Construit une fois dans `GameHost.Compose`.
- `GameHost` garde `IHostFeature[] _features` et `IResettableFeature[] _resettable`, construits depuis `HostFeatures.All` ; `Tick` : une boucle `foreach (IHostFeature f in _features) f.Publish(in context, ref view);` à l'endroit de l'actuelle boucle `_framePublishers`. Libération : `IDisposable` des modules, dans `DisposeCore`, ordre inverse.
- Aucune méthode vide obligatoire : un module sans réinitialisation n'implémente pas `IResettableFeature`.
- Pseudo-écrivains (pas d'entrée dans `All`) : `"constructeur"` = champs écrits par `FrameViewBuilder.Fill` ; `"hôte"` = `BodyAnchors`, `PauseState`, `ResumeCountdown`, `SteeringLockRad`, `Replay`, `TracksideObjectCount`, et ce que `FillControlsPresentation` écrit. Déclarés dans `HostFeatures.CoreWriters`.
- 0 allocation par `Tick` ; aucun délégué créé dans `Tick`.
- Interdit dans ce plan : changement de `FrameView`, de `Host.Contract` ou de l'API C.
