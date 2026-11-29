# Contrat — projets, références et compatibilité AOT

Lu par les prompts 02, 03, 13. Un prompt peut ajouter une référence justifiée dans son compte rendu, pas en renommer.

## Nouveaux projets (`Microsoft.NET.Sdk`, `net10.0` hérité de `src/Directory.Build.props`)

| Projet | Rôle | Dépend de |
|---|---|---|
| `RacingGame.Frontend` | Logique de présentation sans moteur : repères (`EngineCoordinates`), contenu (`IContentStore`), catalogues, réglages JSON, caméra (`CameraRig`), météo et gomme. Espace de noms racine `RacingGame.Frontend`. | Controls, Physics, Session |
| `RacingGame.Host` | Façade `GameHost` : composition, cycle de vie, `FrameView`. Espace de noms `RacingGame.Host`. Ne référence ni `Audio.Fmod` ni `Controls.DirectInput` (backends injectés). | Audio, Controls, ForceFeedback, Frontend, Physics, Session |

Modifications des projets existants :
- `RacingGame.Client` : ajouter `RacingGame.Frontend` et `RacingGame.Host`.
- `RacingGame.Physics.Headless` : ajouter `RacingGame.Frontend` et `RacingGame.Host`.
- `src/RacingGame.sln` (ou la solution présente à la racine de `src/`) : y ajouter les deux projets.

Mettre à jour dans le même commit : `ArchitectureScenarios.Graph` (`src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` ~15-29), le tableau « Modules » de `docs/ARCHITECTURE.md`, et la liste d'assemblages chargés par `Verify` (~49 : Frontend et Host y entrent, ils sont sans Godot).

## Compatibilité AOT

Dans chaque `.csproj` sauf `RacingGame.Client` et `RacingGame.Physics.Headless` :

```xml
<IsAotCompatible>true</IsAotCompatible>
```

Prompt 02 : propriété seule, avertissements relevés (code, fichier, nombre) dans le compte rendu. Prompt 03, une fois les avertissements corrigés, ajoute dans le même `PropertyGroup` :

```xml
<WarningsAsErrors>$(WarningsAsErrors);IL2026;IL2046;IL2057;IL2067;IL2070;IL2072;IL2075;IL2087;IL2090;IL2091;IL3050;IL3051</WarningsAsErrors>
```

Prompt 13 : `ArchitectureScenarios` vérifie que chaque `.csproj` concerné porte `<IsAotCompatible>true</IsAotCompatible>` et cette ligne `WarningsAsErrors` (comparaison de texte, message `"<projet> : IsAotCompatible ou WarningsAsErrors AOT manquant"`).

## Génération JSON (prompt 03)

- Un `JsonSerializerContext` `internal` par assemblage, nommé `<Assemblage>JsonContext` (ex. `PhysicsJsonContext`, `SessionJsonContext`, `ControlsJsonContext`, `FrontendJsonContext`). Il porte les options actuelles via `[JsonSourceGenerationOptions(...)]` ; si une option n'y est pas exprimable (convertisseur personnalisé, `JsonSerializerDefaults.Web`), construire `new XJsonContext(new JsonSerializerOptions(<options actuelles>))`.
- Chaque appel `JsonSerializer.Serialize/Deserialize<T>(…, options)` devient la surcharge `JsonTypeInfo<T>` (`XJsonContext.Default.T` ou l'instance construite).
- Le générateur est fourni par le SDK (`System.Text.Json` du framework partagé) : aucun paquet.
