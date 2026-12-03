# Contrat — catalogue d'options

Lu par les prompts 01, 02, 04, 06, 08, 11. Fichiers : `src/RacingGame.Host/Options/*.cs`, `GameHost.Options.cs`. Un prompt peut ajouter, pas renommer. Noms de l'hôte recalés le 2026-12-03 : façade `HostSettings` (`HostSettings.cs` ~81, `HostSettings.Catalogs.cs`), catalogues `HostSettings.Vehicles(content)` ~29 → `VehicleOption` ~14 et `HostSettings.Stages(content)` ~38 → `StageOption` ~19, vues `WeatherSettingsView` ~44, `RubberSettingsView` ~47, `SimulationSettingsView` ~53, `UserSettingsView` ~56. Le catalogue est ouvert sur le dossier de réglages d'un moteur (`HostContent.UserDataDirectory`, contrat-session.md) : un catalogue par moteur, aucun fichier partagé.

## Règles

- Toute règle (bornes, défaut, visibilité, activation, conversion d'unité, persistance) est dans `OptionCatalog`. Un lecteur (Godot, launcher, Unreal) ne fait qu'afficher `Descriptors` et `GetState`, et appeler `Set`.
- Bornes et défauts : référence aux constantes existantes (`Default*`, `Min*`, `Max*`, `Normalized`), jamais une copie de valeur.
- Persistance : par les magasins existants, au travers de `HostSettings` quand il couvre le réglage ; sinon membre ajouté à `HostSettings` (« à créer » dans la colonne « Source »). Fichiers nouveaux : `session-request.json` (contrat-session.md) pour véhicule, spéciale, carburant, masse du pilote, adversaires ; `render-settings.json` pour la qualité de rendu.
- Thread du moteur ou de l'interface seulement ; aucun verrou ; aucune allocation par image (`GetState` rend un struct, listes de choix mises en cache).

## Types (`namespace RacingGame.Host`)

```csharp
public enum OptionKind : byte { Toggle = 0, Integer = 1, Real = 2, Choice = 3 }
public enum OptionApply : byte { Immediate = 0, NextAttempt = 1, NextStart = 2, NextLaunch = 3 }
public enum OptionSetStatus : byte { Applied = 0, Pending = 1, Clamped = 2, Rejected = 3, ReadOnly = 4 }
public readonly record struct OptionValue(double Number, string? Choice)
{   public static OptionValue Of(double n); public static OptionValue Of(bool b); // 1 ou 0
    public static OptionValue Of(string choiceId); public bool AsBool => Number != 0; }
public sealed record OptionChoice(string Id, string Label);
public sealed record OptionDescriptor(string Id, string Group, string Label, OptionKind Kind,
    OptionApply Apply, double Min, double Max, double Step, string Unit);
public readonly record struct OptionState(OptionValue Value, bool Visible, bool Enabled,
    IReadOnlyList<OptionChoice> Choices);   // Choices vide hors Choice
public readonly record struct OptionSetResult(OptionSetStatus Status, OptionValue Value);

public sealed class OptionCatalog
{   public static OptionCatalog Open(HostContent content, bool owner);   // owner : prend session.lock
    public IReadOnlyList<string> Groups { get; }                         // ordre d'affichage
    public IReadOnlyList<OptionDescriptor> Descriptors { get; }          // ordre d'affichage
    public OptionState GetState(string id);
    public OptionSetResult Set(string id, OptionValue value);
    public bool IsReadOnly { get; }        // non propriétaire et UserDataLock.IsHeld
    public long Revision { get; }          // +1 à chaque Set accepté et à chaque Reload
    public void Reload();                  // relit les magasins
    public SessionRequest BuildRequest();
    public void Flush(); }
```

- `Set` : identifiant inconnu ou choix absent de `Choices` → `Rejected`, rien n'est écrit. Valeur hors bornes → bornée, écrite, `Clamped`. `Integer` arrondi au `Step`. Option non visible ou non active → `Rejected`. `IsReadOnly` → `ReadOnly`. En partie (`GameHost.Options`) : `Immediate` appliquée → `Applied` ; `NextAttempt`, `NextStart`, `NextLaunch` écrites → `Pending`. Hors partie : `Applied`.
- `GameHost.Options` rend le catalogue de la session, lié à la session pour les options `Immediate` (même chemin que les touches cockpit).

## Groupes et options

Groupes, dans l'ordre : `session` « Partie », `weather` « Météo », `car` « Voiture », `view` « Vue », `render` « Rendu », `simulation` « Simulation ». Bornes : constante citée ; `R` = relevé au prompt 01 ; « à créer » = membre absent de `HostSettings`, ajouté au prompt 04 sur le magasin d'origine. `requête` = `session-request.json`. `Météo` = `HostSettings.Weather`/`SetWeather` ; `Défaut` = `HostSettings.DefaultWeather` ; `Vue` = `HostSettings.Vehicle` (`UserSettingsView`).

| Id | Type | Application | Bornes, choix, défaut | Visible / actif | Source |
|---|---|---|---|---|---|
| `session.vehicle` | Choice | NextStart | `HostSettings.Vehicles` : id = dossier de `ManifestPath` (comme `RacingGameRoot.Prepare` ~77), libellé `DisplayName` ; défaut : premier | toujours | requête |
| `session.stage` | Choice | NextStart | `HostSettings.Stages` (`Id`, `DisplayName`) ; défaut : premier | toujours | requête |
| `session.compound` | Choice | NextStart | `VehicleOption.TireCompounds` (`Name`, `Label`) ; défaut `Défaut.Compound` | toujours | `Météo` (`Compound`) |
| `session.fuel` | Real, `L` | NextStart | 1 à `FuelCapacityKg ÷ FuelDensityKgPerLiter`, pas 1 ; défaut `DefaultFuelKg ÷ densité` | actif si `FuelSimulated` | requête (`FuelLoadKg`) |
| `session.driverMass` | Real, `kg` | NextStart | 40 à 150 (bornes du `.tscn`, constantes à créer dans Host) ; défaut `VehicleOption.DefaultDriverKg` | toujours | requête |
| `session.rubber` | Choice | NextStart | `new` 0, `practice` 0,5, `race` 1 ; par spéciale | actif si `StageOption.HasRubberMap` | `RubberLevel`/`SetRubberLevel` |
| `session.opponents` | Integer | NextStart | 0 à `FrameView.MaxOpponents` ; défaut 0 | toujours | requête (`Opponents`) |
| `session.opponentVehicle` | Choice | NextStart | catalogue des véhicules ; défaut : `session.vehicle` | visible si `session.opponents` > 0 | requête : `Opponents` = N fois cet id |
| `weather.preset` | Choice | NextStart | `HostWeatherPreset` (6) ; défaut `Défaut.Preset` | toujours | `Météo` |
| `weather.intensity` | Integer, `%` | NextStart | 1 à 100 ; défaut `Défaut.Intensity` | visible si `Constant` | `Météo` |
| `weather.seed` | Integer | NextStart | 0 à 999 999 ; défaut `Défaut.Seed` | visible si `Random` | `Météo` |
| `weather.scale` | Choice | NextStart | `HostSettings.WeatherScales` ; défaut `Défaut.ScaleIndex` | toujours | `Météo` |
| `weather.water` | Choice | NextStart | `HostInitialWater` (`InitialWaterCount`) ; défaut `Défaut.InitialIndex` | toujours | `Météo` |
| `car.abs`, `car.tc` | Integer | Immediate | 0 à niveaux du véhicule (≤ 32, R) | si le véhicule a l'aide | `Vue.AbsLevel`/`TcLevel` ; écriture à créer (R) |
| `car.brakeBias` | Real, `%` | Immediate | ± 30 autour de la valeur du véhicule, affiché en % avant | toujours | `Vue.BrakeBiasOffsetPercent` ; écriture à créer (R) |
| `car.engineMap` | Choice | Immediate | cartes du véhicule (`SessionInfo.EngineMapNames` en partie ; hors partie R) | si plus d'une carte | `Vue.EngineMap` ; écriture à créer (R) |
| `car.damage` | Choice | R | `HostDamageMode` : `Full` « Complets », `VisualOnly` « Visuels seulement », `Off` « Désactivés » | toujours | `Vue.DamageMode`/`SetDamageMode` |
| `view.motion` | Integer, `%` | Immediate | 0 à 200 ; défaut 100 (constantes R) | toujours | `Vue.ViewMotionPercent`/`SetViewMotion` |
| `view.fov` | Integer, `°` | Immediate | 10 à 100 ; défaut 49 (intérieur, constantes R) | toujours | `Vue.InteriorFovDegrees`/`SetInteriorFov` |
| `render.quality` | Choice | NextStart | `HostRenderQuality` : `Low` « Bas », `Medium` « Moyen », `High` « Haut », `Ultra` « Ultra » ; défaut `HostSettings.DefaultRenderQuality` (`High`) | toujours | à créer : `HostSettings.RenderQuality` / `SetRenderQuality(HostRenderQuality)`, fichier `render-settings.json`, `HostSettings.ImportRenderQuality(HostRenderQuality)` pour l'import de `user://render_quality.cfg` (`LegacySettingsImporter` ~16, ~53-65) |
| `simulation.rate` | Choice | NextLaunch | `SimulationRate.SupportedFrequenciesHz` ; défaut `HostSettings.DefaultSimulation.FrequencyHz` | toujours | `SimulationSettingsView.FrequencyHz` ; lecture et écriture à créer (seul `ImportSimulation` existe) |

Les options `car.*` et `view.*` portent sur `session.vehicle` (réglages par véhicule). `--opponents` sur la ligne de commande reste prioritaire sur `session.opponents` (contrat-session.md). `--quality` reste prioritaire sur `render.quality` dans Godot (`RenderQualitySettings`), sans écrire le réglage.

`HostRenderQuality` (`namespace RacingGame.Host`) : `enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }`. Godot : `Low`→Bas, `Medium`→Moyen, `High`→Haut, `Ultra`→Ultra de `RenderQualitySettings`. Unreal : niveau de `Scalability` égal à la valeur (0 à 3), contrat-natif.md.

## Lecteurs

| Type | Godot (`Client/Options/OptionsView.cs`) | Avalonia (`Launcher`) |
|---|---|---|
| Toggle | `CheckButton` | `ToggleSwitch` |
| Integer, Real | `HSlider` + étiquette valeur et unité | `Slider` + `NumericUpDown` |
| Choice | `OptionButton` | `ComboBox` |

- Ligne cachée si `!Visible`, grisée si `!Enabled` ou `IsReadOnly`. Résultat `Pending` : mention « au prochain départ », « au prochain essai » ou « au prochain lancement » selon `Apply`.
- Rafraîchissement : quand `Revision` change, et toutes les 0,25 s tant que le panneau est visible (touches cockpit).
