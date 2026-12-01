# Contrat — processeur et catalogue

Lu par les prompts 01, 03, 04. Un prompt peut ajouter un membre, pas en renommer.

## `RacingGame.ForceFeedback` (nouveau fichier `IForceFeedbackProcessor.cs`)

```csharp
public interface IForceFeedbackProcessor
{
    int GlobalGainPercent { get; set; }
    ForceFeedbackTelemetry Update(SteeringTorqueSample? candidate, long attempt, bool running, long now,
        IForceFeedbackOutput output, bool focused = true, Func<long, bool>? permitSend = null);
    ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output);
}

public delegate IForceFeedbackProcessor ForceFeedbackProcessorFactory(
    ForceFeedbackSettings settings, int globalGainPercent, SimulationRate rate, SteeringSystemSpecs? system);

public sealed record ForceFeedbackProcessorDescriptor(
    string Id, string DisplayName, bool UsesMixSettings, ForceFeedbackProcessorFactory Create);
```

- `ForceFeedbackProcessor` devient `public sealed class ForceFeedbackProcessor : IForceFeedbackProcessor`. Rien d'autre ne change dans cette classe (signatures, ordre des opérations, valeurs).
- Les types `SimulationRate` et `SteeringSystemSpecs` sont ceux du constructeur actuel de `ForceFeedbackProcessor`.

## `ForceFeedbackProcessorCatalog` (nouveau fichier `ForceFeedbackProcessorCatalog.cs`)

| Membre | Comportement |
|---|---|
| `public const string DefaultId = "physique";` | identifiant du traitement par défaut |
| `public static ForceFeedbackProcessorDescriptor Physical { get; }` | `("physique", "Physique", UsesMixSettings: true, (s, g, r, sys) => new ForceFeedbackProcessor(s, g, r, sys))`, instance unique |
| `public static ForceFeedbackProcessorCatalog CreateDefault()` | nouvelle instance contenant `Physical` seul |
| `public IReadOnlyList<ForceFeedbackProcessorDescriptor> Entries { get; }` | ordre d'enregistrement, `Physical` en premier |
| `public void Register(ForceFeedbackProcessorDescriptor descriptor)` | `ArgumentException` si `Id` vide, blanc, ou déjà présent (comparaison ordinale) |
| `public ForceFeedbackProcessorDescriptor Resolve(string? id)` | entrée d'`Id` égal ; `null`, vide ou inconnu → `Physical` |

- Pas de verrou : `Register` se fait à la composition, avant la création du runtime ; ensuite lecture seule. Le dire dans le commentaire de classe.
- Cas de référence : `CreateDefault().Resolve("inconnu") == Physical` ; `Register` de `"physique"` → `ArgumentException` ; `Physical.Create(s, 100, rate, null)` rejoue une trace avec une télémétrie identique au bit à `new ForceFeedbackProcessor(s, 100, rate, null)`.

## Profil (`RacingGame.Controls/ControlProfile.cs`, `ProfileFfb`)

- Nouvelle propriété `public string Processor { get; init; } = ForceFeedbackProcessorCatalog.DefaultId;`, clé JSON `processor` (convention de nommage existante du contexte JSON).
- Profil sans clé → `"physique"`. Identifiant inconnu : conservé dans le profil, résolu en `Physical` par le runtime (`Resolve`). Pas de changement de `directDriveRevision`.

## Runtime et hôte (prompts 03, 04)

- `ForceFeedbackRuntime` reçoit `ForceFeedbackProcessorCatalog? processors = null` en dernier paramètre du constructeur (`null` → `CreateDefault()`), propriété `public ForceFeedbackProcessorCatalog Processors { get; }`.
- Création du processeur : `Processors.Resolve(profile.Processor).Create(settings, profile.Gain, _rate, current.Loop?.SteeringSystem)`, et recréation aussi quand le descripteur résolu change (comparaison de référence), en plus des conditions actuelles.
- `ControlsService` : paramètre optionnel `ForceFeedbackProcessorCatalog? processors = null` transmis au runtime ; `HostOptions.ForceFeedbackProcessors` (même type, `null` par défaut) transmis quand `GameHost` crée lui-même le service.
- `ControlsService.SetFeedbackProcessor(string id)` : même schéma que `SetFeedbackSettings` (clone, `Configure`, sauvegarde différée). `ControlsService.FeedbackProcessors` : `IReadOnlyList<(string Id, string DisplayName, bool UsesMixSettings)>`, dans l'ordre du catalogue.
