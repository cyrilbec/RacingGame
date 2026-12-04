# Contrat — catalogue d'options

Lu par les prompts 01, 04, 05, 12, 15, 18, 20. Fichiers : `src/RacingGame.Host/Options/*.cs`, `GameHost.Options.cs`. Un prompt peut ajouter, pas renommer. Sources relevées le 2026-12-04 (lignes `~n` approximatives).

## Règles

- Toute règle (bornes, défaut, visibilité, activation, conversion d'unité, persistance) est dans le catalogue. Le launcher affiche `Descriptors` et `GetState` et appelle `Set`. Aucun moteur ne lit le catalogue pour l'afficher (Godot : `SessionSetup` des scripts de vérification seulement).
- Bornes et défauts : référence aux constantes existantes, jamais une copie. Borne aujourd'hui littérale dans un écran : constante créée dans `Host` (`Options/OptionBounds.cs`), jamais plus large que la validation du magasin (`ForceFeedbackSettings.Validate` ~50-59, `VehicleUserSettings`).
- Persistance : par les magasins existants (colonne « Source »). Fichiers nouveaux : `session-request.json` (contrat-session.md) et `render-settings.json`.
- Thread du moteur ou de l'interface seulement ; aucune allocation par image (`GetState` rend un struct, listes de choix en cache).

## Types (`namespace RacingGame.Host`)

```csharp
public enum OptionKind : byte { Toggle = 0, Integer = 1, Real = 2, Choice = 3, Command = 4 }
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

public interface IOptionCatalog            // le lecteur du launcher ne connaît que cette interface
{   IReadOnlyList<string> Groups { get; }                    // ordre d'affichage
    string GroupLabel(string group);
    IReadOnlyList<OptionDescriptor> Descriptors { get; }     // ordre d'affichage
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    bool IsReadOnly { get; }
    long Revision { get; } }                                 // +1 à chaque Set accepté, Reload, changement de profil

public sealed class OptionCatalog : IOptionCatalog
{   public void Reload();                  // relit les magasins
    public SessionRequest BuildRequest();
    public void Flush(); }
```

- Création : jamais par le client. Hors partie : `HostUserData.Options` (contrat-session.md). En partie : `GameHost.Options`, branché sur le `ControlsService` et le `VehicleSettingsSession` de la session.
- `Set` : identifiant inconnu ou choix absent de `Choices` → `Rejected`. Hors bornes → borné, écrit, `Clamped`. `Integer` et `Real` arrondis au `Step`. Option non visible ou non active → `Rejected`. `IsReadOnly` → `ReadOnly`. `Command` : exécute, `Applied`. `Pending` : réservé au catalogue à distance du plan 43.
- **En partie**, `Set` d'une option `Immediate` agit aussitôt par le chemin existant (`VehicleSettingsSession` pour `car.*` et `view.*`, `ControlsService.SetGain`/`SetFeedbackSettings`/`SetFeedbackProcessor` pour `ffb.*`) et persiste ; les autres sont écrites et attendent leur moment. Hors partie, `Set` persiste seulement.
- `IsReadOnly` : catalogue hors partie quand `UserDataLock.IsHeld` (un jeu de ce moteur tourne). Le catalogue de la partie n'est jamais en lecture seule.

## Groupes et options

Groupes, dans l'ordre : `session` « Partie », `weather` « Météo », `car` « Voiture », `controls` « Commandes », `ffb` « Retour de force », `view` « Vue », `render` « Rendu », `simulation` « Simulation ». `requête` = `session-request.json`. `Météo` = `HostSettings.Weather`/`SetWeather` ; `Défaut` = `HostSettings.DefaultWeather`. `Réglages véhicule` = `VehicleSettingsSession` (`ControlsService.Cockpit` ~101, fichier `vehicle-settings.json`), lu par `UserSettingsView`. `Cockpit` = `CockpitSpecs` du manifeste (`src/RacingGame.Physics/Contracts/CockpitSpecs.cs`), lu par `Host` en interne. `Profil` = profil de commandes actif (`controls/controls-profiles.json`). `S` = `ForceFeedbackSettings` du profil (`ProfileFfb.Settings`), écrit par `SetFeedbackSettings` (~353).

| Id | Type | Application | Bornes, choix, défaut | Visible / actif | Source |
|---|---|---|---|---|---|
| `session.vehicle` | Choice | NextStart | `HostSettings.Vehicles` : id = dossier de `ManifestPath`, libellé `DisplayName` ; défaut : premier | toujours | requête |
| `session.stage` | Choice | NextStart | `HostSettings.Stages` (`Id`, `DisplayName`) ; défaut : premier | toujours | requête |
| `session.compound` | Choice | NextStart | `VehicleOption.TireCompounds` (`Name`, `Label`) ; défaut `DefaultTireCompound` | toujours | `Météo` (`Compound`) |
| `session.fuel` | Real, `L` | NextStart | 1 à `FuelCapacityKg ÷ FuelDensityKgPerLiter`, pas 1 ; défaut `DefaultFuelKg ÷ densité` | actif si `FuelSimulated` | requête (`FuelLoadKg`) |
| `session.driverMass` | Real, `kg` | NextStart | 40 à 150, pas 1 (bornes du `.tscn` ~228-232 : constantes à créer) ; défaut `VehicleOption.DefaultDriverKg` | toujours | requête |
| `session.rubber` | Choice | NextStart | `new` 0, `practice` 0,5, `race` 1 ; par spéciale | actif si `StageOption.HasRubberMap` | `RubberLevel`/`SetRubberLevel` (`rubber-levels.json`) |
| `session.opponents` | Integer | NextStart | 0 à `FrameView.MaxOpponents` ; défaut 0 | toujours | requête (`Opponents`) |
| `session.opponentVehicle` | Choice | NextStart | catalogue des véhicules ; défaut : `session.vehicle` | visible si `session.opponents` > 0 | requête : `Opponents` = N fois cet id |
| `weather.preset` | Choice | NextStart | `HostWeatherPreset` (6) ; défaut `Défaut.Preset` | toujours | `Météo` |
| `weather.intensity` | Integer, `%` | NextStart | 1 à 100 ; défaut `Défaut.Intensity` | visible si `Constant` | `Météo` |
| `weather.seed` | Integer | NextStart | 0 à 999 999 ; défaut `Défaut.Seed` | visible si `Random` | `Météo` |
| `weather.scale` | Choice | NextStart | `HostSettings.WeatherScales` ; défaut `Défaut.ScaleIndex` | toujours | `Météo` |
| `weather.water` | Choice | NextStart | `HostInitialWater` (`InitialWaterCount`) ; défaut `Défaut.InitialIndex` | toujours | `Météo` |
| `car.abs`, `car.tc` | Integer | Immediate | niveaux de `Cockpit.Abs` / `Cockpit.TractionControl` (`AidLevelSpecs.Levels`, défaut `DefaultLevel`) ; plage admise par `CockpitAdjustments.Adjust` (~34-38) | visible si le véhicule a l'aide | `Réglages véhicule` (`AbsLevel`, `TcLevel`) ; écriture à créer : `HostSettings.SetAbsLevel(int)`, `SetTcLevel(int)` |
| `car.brakeBias` | Real, `%` | Immediate | `BrakeBiasSpecs.MinimumOffsetPercent` à `MaximumOffsetPercent`, pas `StepPercent` ; défaut 0 | toujours | `BrakeBiasOffsetPercent` ; écriture à créer : `SetBrakeBiasOffset(float)` |
| `car.throttle` | Integer | Immediate | niveaux de la forme d'accélérateur du `Cockpit` (plage de `CockpitAdjustments`, actions `ThrottleShape*`) | visible si le véhicule en a | `ThrottleLevel` ; écriture à créer : `SetThrottleLevel(int)` |
| `car.engineMap` | Choice | Immediate | `Cockpit.EngineMaps[].Name` (id = indice) ; défaut `DefaultEngineMap` | visible si plus d'une carte | `EngineMap` ; écriture à créer : `SetEngineMap(int)` |
| `car.damage` | Choice | NextStart | `HostDamageMode` : `Full` « Complets », `VisualOnly` « Visuels seulement », `Off` « Désactivés » ; défaut `Full` | toujours | `DamageMode`/`SetDamageMode` (~194 ; lu à la composition, `GameHost.Compose.cs` ~54) |
| `controls.transmission` | Choice | NextStart | `TransmissionMode` : `Automatic` « Automatique », `Sequential` « Séquentielle », `HPattern` « Boîte en H » | toujours | `Profil.Transmission` |
| `controls.clutch` | Choice | NextStart | `ClutchMode` : `Assisted` « Assisté », `Manual` « Manuel » | toujours | `Profil.Clutch` |
| `controls.wheelRange` | Integer, `°` | NextStart | 180 à 2880, pas 10 (littéraux de `ControlsScreen.cs` ~246) ; défaut 900 | toujours | `Profil.WheelRotationRangeDegrees` |
| `controls.inputHud`, `controls.suspensionHub` | Toggle | Immediate | — | toujours | `Profil.InputHudEnabled`, `SuspensionHubEnabled` (chemins de `ToggleInputHud`, `ToggleSuspensionHub`) |
| `ffb.mode` | Choice | NextStart | valeurs de `ProfileFfb.Mode`, libellés de `ControlsScreen.Feedback.cs` ~29 (« Désactivé », « Simulé », « DirectInput ») | toujours | `Profil.Ffb.Mode` |
| `ffb.gain` | Integer, `%` | Immediate | 0 à 100, pas 1 (littéraux de `SetGain` ~325 : constantes à créer, référencées par `SetGain`) | toujours | `Profil.Ffb.Gain`, `SetGain` |
| `ffb.processor` | Choice | Immediate | `FeedbackProcessors` (~336 : `Id`, `DisplayName`) ; défaut `ForceFeedbackProcessorCatalog.DefaultId` | toujours | `SetFeedbackProcessor` (~340) |
| `ffb.outputLimit` | Integer, `%` | Immediate | 0 à 100 (valeur ÷ 100 → `OutputLimit`) ; défaut 100 | toujours | `S.OutputLimit` |
| `ffb.lowForceTest` | Toggle | Immediate | défaut vrai | toujours | `Profil.Ffb.LowForceTest` |
| `ffb.sign` | Choice | Immediate | `normal` (+1) « Normal », `inverse` (−1) « Inversé » | toujours | `S.Sign` |
| `ffb.referenceTorque` | Real, `N·m` | Immediate | 0,01 à 10 000, pas 0,01 ; défaut 12 | toujours | `S.ReferenceTorqueNm` |
| `ffb.nominalGain` | Real | Immediate | 0 à 1, pas 0,01 ; défaut 0,19 ; libellé « Poids de la direction » | toujours | `S.NominalGain` |
| `ffb.lateral` | Real | Immediate | 0 à 2, pas 0,05 ; « Efforts latéraux » | visible si `UsesMixSettings` | `S.LateralGain` |
| `ffb.vertical` | Real | Immediate | 0 à 3, pas 0,05 ; « Charge et route » | visible si `UsesMixSettings` | `S.VerticalGain` |
| `ffb.longitudinal` | Real | Immediate | 0 à 3, pas 0,05 ; « Freinage et motricité » | visible si `UsesMixSettings` | `S.LongitudinalGain` |
| `ffb.steeringSystem` | Real | Immediate | 0 à 2, pas 0,05 ; « Mécanique de direction » | visible si `UsesMixSettings` | `S.SteeringSystemGain` |
| `ffb.detail` | Real | Immediate | 0 à 3, pas 0,05 ; « Détails (bande haute) » | visible si `UsesMixSettings` | `S.DetailGain` |
| `ffb.filter` | Real, `Hz` | Immediate | 0 à 100, pas 0,1 ; « Lissage » | toujours | `S.FilterHertz` |
| `ffb.detailCutoff` | Real, `Hz` | Immediate | 1 à 500, pas 0,5 ; défaut 20 | toujours | `S.DetailCutoffHertz` |
| `ffb.maxSampleAge` | Integer, `ms` | Immediate | 5 à 100 (valeur ÷ 1000 → secondes) ; défaut 35 | toujours | `S.MaxSampleAgeSeconds` |
| `ffb.gainRamp` | Integer, `ms` | Immediate | 0 à 5 000 (÷ 1000) ; défaut 140 | toujours | `S.GainRampSeconds` |
| `ffb.rate` | Choice | NextLaunch | `ForceFeedbackRate` (`src/RacingGame.Session/ForceFeedbackRate.cs` ~10-11 : 360, 500, 1000 ; défaut 360, impératif) | toujours | `simulation-settings.json` (`ForceFeedbackHz`), `SetForceFeedbackRate` (~137) |
| `view.fov` | Integer, `°` | Immediate | `VehicleUserSettings.MinInteriorFovDegrees` à `MaxInteriorFovDegrees` ; défaut `DefaultInteriorFovDegrees` | toujours | `InteriorFovDegrees`/`SetInteriorFov` |
| `view.hoodFov` | Integer, `°` | Immediate | `MinHoodFovDegrees` à `MaxHoodFovDegrees` ; défaut `DefaultHoodFovDegrees` | toujours | `VehicleSettingsSession.SetHoodFov` (~126) ; membre de `HostSettings` à créer s'il manque |
| `view.motion` | Integer, `%` | Immediate | 0 à `MaxViewMotionPercent` ; défaut `DefaultViewMotionPercent` | toujours | `ViewMotionPercent`/`SetViewMotion` |
| `view.mirror.<left\|right\|center>.yaw`, `.pitch` | Real, `°` | Immediate | bornes de `VehicleSettingsSession.SetMirror` (constantes de `VehicleUserSettings`) | toujours | `MirrorLeft`/`MirrorRight`/`MirrorCenter`, `SetMirror` (~196) |
| `view.mirror.<left\|right>.custom` | Toggle | Immediate | « réglé » (`ControlsScreen.cs` ~298-325) | toujours | `MirrorLeftCustom`/`MirrorRightCustom`, `SetMirrorCustom` (~198) |
| `view.resetFov`, `view.resetSeat`, `view.resetMirrors` | Command | Immediate | — | toujours | `ResetFov` (~188), `ResetSeat` (~190), `ResetMirrors` (~200) |
| `render.quality` | Choice | NextStart | `HostRenderQuality` : `Low` « Bas », `Medium` « Moyen », `High` « Haut », `Ultra` « Ultra » ; défaut `HostSettings.DefaultRenderQuality` (`High`) | toujours | à créer : `HostSettings.RenderQuality` / `SetRenderQuality`, fichier `render-settings.json`, `ImportRenderQuality(HostRenderQuality)` pour l'import de `user://render_quality.cfg` (`LegacySettingsImporter` ~54-65) |
| `render.display` | Choice | NextStart | `HostDisplayMode` : `Windowed` « Fenêtré », `Fullscreen` « Plein écran » (sans bordure, jamais exclusif) ; défaut `Fullscreen` | toujours | à créer : `HostSettings.DisplayMode` / `SetDisplayMode`, même fichier |
| `simulation.rate` | Choice | NextLaunch | `SimulationRate.SupportedFrequenciesHz` (400, 800, 1000, 2000) ; défaut `HostSettings.DefaultSimulation.FrequencyHz` (1000, impératif) | toujours | `simulation-settings.json` (`FrequencyHz`), `SetSimulationRate` (~129) |

- Les options `car.*` et `view.*` portent sur `session.vehicle` : changer de véhicule recalcule leurs états. Les options `controls.*` et `ffb.*` portent sur le profil actif : changer de profil (`HostControls.SelectProfile`) recalcule leurs états et incrémente `Revision`.
- `--opponents` sur la ligne de commande reste prioritaire sur `session.opponents` (contrat-session.md). `--quality` reste prioritaire sur `render.quality` dans Godot, sans écrire le réglage.
- `enum HostDisplayMode : byte { Windowed = 0, Fullscreen = 1 }` ; Godot : `DisplayServer.WindowSetMode(Windowed | Fullscreen)`.
- `enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }` ; Godot : `Bas`, `Moyen`, `Haut`, `Ultra` de `RenderQualitySettings` (~6).

## Réglage au volant (`FfbTuner`, interne à `Host`, prompt 12)

- Quatre valeurs ajoutées **à la fin** de `ControlActionKind` (`ControlCatalog.cs`) : `FfbTuneNext` « Réglage FFB suivant », `FfbTunePrevious` « Réglage FFB précédent », `FfbTuneIncrease` « Réglage FFB + », `FfbTuneDecrease` « Réglage FFB − » ; mêmes modes et même groupe que `FfbSettings` (~68) ; aucune liaison par défaut.
- Liste parcourue, dans l'ordre, options non visibles sautées : `ffb.gain`, `ffb.nominalGain`, `ffb.lateral`, `ffb.vertical`, `ffb.longitudinal`, `ffb.steeringSystem`, `ffb.detail`, `ffb.filter`. Sélection initiale : `ffb.gain`. `Next`/`Previous` bouclent.
- `Increase`/`Decrease` : `GameHost.Options.Set(id, valeur ± Step)` ; une valeur bornée reste à la borne.
- Chaque action, et l'action `FfbSettings`, émet une notice (`GameHost.RaiseNotice` ~305) : `FFB · <Label> : <valeur> <Unit>` (valeur au format du `Step`). `FfbSettings` n'émet plus `HostAction.ToggleFfbPanel` (valeur conservée dans l'énumération).
- Distribution : `ControlsService.Driving.cs` (`RunSideAction` ~85-101), comme les réglages de cockpit.

## Lecteur (launcher)

| Type | Avalonia |
|---|---|
| Toggle | `ToggleSwitch` |
| Integer, Real | `Slider` + `NumericUpDown`, unité affichée |
| Choice | `ComboBox` |
| Command | `Button` |

- Ligne cachée si `!Visible`, grisée si `!Enabled` ou `IsReadOnly`. Mention selon `Apply` : aucune (`Immediate`), « au prochain essai », « au prochain départ », « au prochain lancement ».
- Rafraîchissement quand `Revision` change.

## Scénarios (préfixe « options : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `catalogue` | 05 | ids uniques dans l'ordre du contrat, groupes, cohérence `Kind`/bornes/`Choices`, défauts égaux aux constantes citées ; bornes `ffb.*` contenues dans `ForceFeedbackSettings.Validate` |
| `écriture` | 04 | dossier temporaire, groupes `session`, `weather`, `render`, `simulation` : `Set` puis réouverture = même valeur ; hors bornes → `Clamped` ; choix ou id inconnu, option cachée → `Rejected` ; visibilité de `weather.intensity` et `weather.seed` |
| `écriture du profil` | 05 | groupes `car`, `view`, `controls`, `ffb` : `Set` puis réouverture = même valeur ; `ffb.lateral` caché sans `UsesMixSettings` ; `Command` exécutée (`view.resetFov` → défaut) |
| `équivalence magasins` | 05 | valeur relue par le magasin source = valeur écrite, pour une option de chaque source |
| `application en partie` | 05 | hôte headless : `GameHost.Options.Set("car.abs", n)` → sélection du solveur changée comme par `AbsIncrease` ; `Set("ffb.gain", 40)` → gain du profil actif 40 |
| `réglage au volant` | 12 | `FfbTuneNext` puis `FfbTuneIncrease` → `ffb.nominalGain` + 0,01 et notice `FFB · Poids de la direction : 0,20` ; option cachée sautée ; borne tenue |
