# Contrat — catalogue d'options

Lu par les prompts 02, 03, 06, 10, 11, 16, 18, 19. Fichiers : `src/RacingGame.Host/Options/*.cs`, `GameHost.Options.cs`. Un prompt peut ajouter, pas renommer. Noms de l'hôte recalés le 2026-12-03 : façade `HostSettings` (`HostSettings.cs` ~81, `HostSettings.Catalogs.cs`), catalogues `HostSettings.Vehicles(content)` ~29 → `VehicleOption` ~14 et `HostSettings.Stages(content)` ~38 → `StageOption` ~19, vues `WeatherSettingsView` ~44, `RubberSettingsView` ~47, `SimulationSettingsView` ~53, `UserSettingsView` ~56. Le catalogue est ouvert sur le dossier de réglages d'un moteur (`HostContent.UserDataDirectory`, contrat-session.md) : un catalogue par moteur, aucun fichier partagé.

## Règles

- Toute règle (bornes, défaut, visibilité, activation, conversion d'unité, persistance) est dans `OptionCatalog`. Le seul lecteur est le launcher : il affiche `Descriptors` et `GetState`, et appelle `Set`. Aucun moteur ne lit le catalogue pour l'afficher (Godot : `SessionSetup` des scripts de vérification seulement).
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
{   public static OptionCatalog Open(HostContent content, bool owner);   // owner : prend session.lock (contrat-session.md)
    public bool IsOwner { get; }
    public bool TryTakeOwnership();       // prend le verrou s'il est libre, puis Reload ; vrai si propriétaire
    public void ReleaseOwnership();       // Flush, puis libère le verrou ; sans effet si non propriétaire
    public IReadOnlyList<string> Groups { get; }                         // ordre d'affichage
    public IReadOnlyList<OptionDescriptor> Descriptors { get; }          // ordre d'affichage
    public OptionState GetState(string id);
    public OptionSetResult Set(string id, OptionValue value);
    public bool IsReadOnly { get; }        // non propriétaire et UserDataLock.IsHeld
    public long Revision { get; }          // +1 à chaque Set accepté et à chaque Reload
    public void Reload();                  // relit les magasins
    public SessionRequest BuildRequest();
    public void Flush();
    public void ApplyImmediate(); }       // catalogue de GameHost.Options seulement : applique les options Immediate à la session
```

- `Set` : identifiant inconnu ou choix absent de `Choices` → `Rejected`, rien n'est écrit. Valeur hors bornes → bornée, écrite, `Clamped`. `Integer` arrondi au `Step`. Option non visible ou non active → `Rejected`. `IsReadOnly` → `ReadOnly`. Toujours `Applied` quand la valeur est écrite. Application en jeu : à la reprise après une pause (contrat-lien.md), l'hôte appelle `GameHost.Options.Reload()` puis `ApplyImmediate()` (options `Immediate` appliquées à la session) ; `NextAttempt`, `NextStart`, `NextLaunch` attendent leur moment. Le launcher affiche « à la reprise », « au prochain essai », « au prochain départ », « au prochain lancement » selon `Apply` quand une partie du moteur est en pause.
- `GameHost.Options` rend le catalogue de la session (propriétaire du verrou tant que le jeu a la main) ; `ApplyImmediate()` passe par le même chemin que les touches cockpit et les réglages FFB de `HostControls`.

## Groupes et options

Groupes, dans l'ordre : `session` « Partie », `weather` « Météo », `car` « Voiture », `ffb` « Retour de force », `view` « Vue », `render` « Rendu », `simulation` « Simulation ». Bornes : constante citée ; `R` = relevé au prompt 01 ; « à créer » = membre absent de `HostSettings`, ajouté au prompt 04 sur le magasin d'origine. `requête` = `session-request.json`. `Météo` = `HostSettings.Weather`/`SetWeather` ; `Défaut` = `HostSettings.DefaultWeather` ; `Vue` = `HostSettings.Vehicle` (`UserSettingsView`).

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
| `ffb.gain` | Integer, `%` | Immediate | bornes R (`ControlsService.SetGain` ~325) | toujours | profil de commandes actif (R) |
| `ffb.processor` | Choice | Immediate | `ControlsService.FeedbackProcessors` (~336 : `Id`, `DisplayName`) | toujours | profil actif (`SetFeedbackProcessor` ~340) |
| `ffb.<champ>` | R | Immediate | un descripteur par champ de `ForceFeedbackSettings` réglé aujourd'hui par `ControlsScreen.Feedback.cs` ou `ForceFeedbackPanel` (liste, bornes et libellés : R) | visible si `UsesMixSettings` du processeur quand le champ en dépend (R) | profil actif (`SetFeedbackSettings` ~353) |
| `ffb.rate` | Choice | NextLaunch | fréquences supportées R ; défaut : fréquence FFB par défaut du moteur temps réel (360 Hz, impérative) | toujours | `SetForceFeedbackRate` ~137 (magasin R) |
| `view.motion` | Integer, `%` | Immediate | 0 à 200 ; défaut 100 (constantes R) | toujours | `Vue.ViewMotionPercent`/`SetViewMotion` |
| `view.fov` | Integer, `°` | Immediate | 10 à 100 ; défaut 49 (intérieur, constantes R) | toujours | `Vue.InteriorFovDegrees`/`SetInteriorFov` |
| `render.quality` | Choice | NextStart | `HostRenderQuality` : `Low` « Bas », `Medium` « Moyen », `High` « Haut », `Ultra` « Ultra » ; défaut `HostSettings.DefaultRenderQuality` (`High`) | toujours | à créer : `HostSettings.RenderQuality` / `SetRenderQuality(HostRenderQuality)`, fichier `render-settings.json`, `HostSettings.ImportRenderQuality(HostRenderQuality)` pour l'import de `user://render_quality.cfg` (`LegacySettingsImporter` ~16, ~53-65) |
| `render.display` | Choice | NextStart | `HostDisplayMode` : `Windowed` « Fenêtré », `Fullscreen` « Plein écran » (sans bordure, jamais exclusif) ; défaut `Fullscreen` | toujours | à créer : `HostSettings.DisplayMode` / `SetDisplayMode(HostDisplayMode)`, même fichier `render-settings.json` |
| `simulation.rate` | Choice | NextLaunch | `SimulationRate.SupportedFrequenciesHz` ; défaut `HostSettings.DefaultSimulation.FrequencyHz` | toujours | `SimulationSettingsView.FrequencyHz` ; lecture et écriture à créer (seul `ImportSimulation` existe) |

Les options `car.*` et `view.*` portent sur `session.vehicle` (réglages par véhicule). `--opponents` sur la ligne de commande reste prioritaire sur `session.opponents` (contrat-session.md). `--quality` reste prioritaire sur `render.quality` dans Godot (`RenderQualitySettings`), sans écrire le réglage.

`HostDisplayMode` (`namespace RacingGame.Host`) : `enum HostDisplayMode : byte { Windowed = 0, Fullscreen = 1 }`. Godot : `DisplayServer.WindowSetMode(Windowed | Fullscreen)` ; Unreal : `EWindowMode::Windowed | WindowedFullscreen` (contrat-natif.md).

`HostRenderQuality` (`namespace RacingGame.Host`) : `enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }`. Godot : `Low`→Bas, `Medium`→Moyen, `High`→Haut, `Ultra`→Ultra de `RenderQualitySettings`. Unreal : niveau de `Scalability` égal à la valeur (0 à 3), contrat-natif.md.

## Lecteur (launcher)

| Type | Avalonia |
|---|---|
| Toggle | `ToggleSwitch` |
| Integer, Real | `Slider` + `NumericUpDown`, unité affichée |
| Choice | `ComboBox` |

- Ligne cachée si `!Visible`, grisée si `!Enabled` ou `IsReadOnly`. Mentions d'application : section « Règles ».
- Rafraîchissement quand `Revision` change (après `Set`, `Reload` ou un changement de profil de commandes).
- Les options `ffb.*` portent sur le profil de commandes actif de `HostControls` (contrat-controles.md) : changer de profil recalcule leurs valeurs.
