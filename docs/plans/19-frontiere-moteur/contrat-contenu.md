# Contrat — contenu, catalogues et réglages

Lu par les prompts 05, 06. Dossier : `src/RacingGame.Frontend/Content/` et `src/RacingGame.Frontend/Settings/`.

## Accès au contenu (prompt 05)

```csharp
namespace RacingGame.Frontend.Content;
public interface IContentStore
{
    bool FileExists(string path);                       // chemin relatif, séparateur '/', sans "res://"
    Stream OpenRead(string path);                       // FileNotFoundException si absent
    IReadOnlyList<string> ListDirectories(string path); // noms seuls, triés ordinalement
}
public sealed class DirectoryContentStore(string root) : IContentStore;  // System.IO, racine absolue
```

- Client : `GodotContentStore : IContentStore` (dans `src/RacingGame.Client/Assembly/`) préfixe `res://` et utilise `Godot.FileAccess`/`DirAccess`. C'est le seul endroit du client qui construit un chemin `res://` de contenu ; les shaders (`GD.Load`) et les scènes `.tscn` gardent leurs chemins.
- `VehicleCatalog` et `StageCatalog` : la logique (énumération, lecture du manifeste, tri, filtrage, validation des fichiers déclarés) passe dans `RacingGame.Frontend.Content.VehicleCatalog` et `StageCatalog`, construits sur un `IContentStore`. Les entrées exposent les chemins relatifs (manifeste, `visual.scene`) ; le client charge la scène. Conserver les noms et l'ordre des entrées : les menus ne changent pas.
- `ResourceLoader.Exists` (validation d'une scène de piste) reste dans le client, appelé après le catalogue.
- Headless : scénario « frontend : catalogues » avec `DirectoryContentStore(<src>/RacingGame.Client)` : liste des véhicules et des spéciales identique (identifiants et ordre) à `vehicles/*/vehicle.json` et `stages/*/stage.json` trouvés par `Directory.GetDirectories` triés.

## Réglages JSON (prompt 06)

| Ancien (`ConfigFile`) | Nouveau type (Frontend.Settings) | Fichier JSON dans le dossier utilisateur |
|---|---|---|
| `SimulationConfiguration` (`user://…cfg` lu dans le fichier) | `SimulationSettings` | `simulation-settings.json` |
| `WeatherMenuSettings` (`user://weather.cfg`) | `WeatherSettings` | `weather-settings.json` |
| `RubberLevelSettings` (`user://rubber-levels.cfg`) | `RubberLevelSettingsStore` | `rubber-levels.json` |

- Types `sealed record` aux mêmes champs, mêmes valeurs par défaut (constantes `Default*` déplacées, jamais recopiées), mêmes bornes et validations.
- Persistance : `Load(string directory)` / `Save(string directory)`, écriture atomique par `AtomicJsonFile` (`src/RacingGame.Controls/AtomicJsonFile.cs`), passé de `internal` à `public` (pas d'`InternalsVisibleTo` : la règle le réserve au headless).
- JSON par `FrontendJsonContext` (génération de code), options `JsonSerializerDefaults.Web`.
- Migration : la classe client `LegacySettingsImporter` (Client, seul à garder `ConfigFile`) est appelée au démarrage. Pour chaque ligne du tableau, si le JSON est absent et le `.cfg` présent, elle lit le `.cfg` avec l'ancien code, écrit le JSON et laisse le `.cfg` en place. Lecture ensuite par le JSON seul.
- Headless : scénario « frontend : réglages » : aller-retour `Save`/`Load` égal à l'original pour chaque type ; fichier absent → valeurs par défaut ; JSON corrompu → valeurs par défaut sans exception.
