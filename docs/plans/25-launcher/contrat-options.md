# Contrat — catalogue d'options

Lu par les prompts 01, 02, 04, 06, 08, 11. Fichiers : `src/RacingGame.Host/Options/*.cs`, `GameHost.Options.cs`. Un prompt peut ajouter, pas renommer. `⟨…⟩` : nom à reprendre du plan 22 au prompt 01.

## Règles

- Toute règle (bornes, défaut, visibilité, activation, conversion d'unité, persistance) est dans `OptionCatalog`. Un lecteur (Godot, launcher, Unreal) ne fait qu'afficher `Descriptors` et `GetState`, et appeler `Set`.
- Bornes et défauts : référence aux constantes existantes (`Default*`, `Min*`, `Max*`, `Normalized`), jamais une copie de valeur.
- Persistance : par les magasins existants, au travers de `⟨HostSettings⟩` (plan 22, prompt 14) quand il couvre le réglage. Seul fichier nouveau : `session-request.json` (contrat-session.md) pour véhicule, spéciale, carburant, masse du pilote.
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

Groupes, dans l'ordre : `session` « Partie », `weather` « Météo », `car` « Voiture », `view` « Vue », `simulation` « Simulation ». Source : membre de `⟨HostSettings⟩` ou magasin ; bornes : constante citée ; `R` = relevé au prompt 01.

| Id | Type | Application | Bornes, choix, défaut | Visible / actif |
|---|---|---|---|---|
| `session.vehicle` | Choice | NextStart | catalogue des véhicules (id, nom) ; défaut : premier | toujours |
| `session.stage` | Choice | NextStart | catalogue des spéciales ; défaut : premier (comme `GameHost.Create`) | toujours |
| `session.compound` | Choice | NextStart | composés du véhicule choisi ; défaut `WeatherSettings` (`slick`) | toujours |
| `session.fuel` | Real, `L` | NextStart | 1 à capacité (kg ÷ densité), pas 1 ; défaut R | actif si le carburant est simulé |
| `session.driverMass` | Real, `kg` | NextStart | bornes R ; défaut 80 (constante R) | toujours |
| `session.rubber` | Choice | NextStart | `new` 0, `practice` 0,5, `race` 1 ; par spéciale | actif si la spéciale a une carte de gomme |
| `weather.preset` | Choice | NextStart | 6 préréglages (`PresetNames`) ; défaut 0 | toujours |
| `weather.intensity` | Integer, `%` | NextStart | 1 à 100 ; défaut 40 | préréglage constant (ids R) |
| `weather.seed` | Integer | NextStart | 0 à 999 999 ; défaut 1 | préréglage aléatoire (ids R) |
| `weather.scale` | Choice | NextStart | échelles du menu ; défaut index 0 | toujours |
| `weather.water` | Choice | NextStart | 5 niveaux d'eau initiale ; défaut R | toujours |
| `car.abs`, `car.tc` | Integer | Immediate | 0 à niveaux du véhicule (≤ 32) | si le véhicule a l'aide |
| `car.brakeBias` | Real, `%` | Immediate | ± 30 autour de la valeur du véhicule, affiché en % avant | toujours |
| `car.engineMap` | Choice | Immediate | `EngineMapNames` | si plus d'une carte |
| `car.damage` | Choice | R | Complets, Visuels seulement, Désactivés | toujours |
| `view.motion` | Integer, `%` | Immediate | 0 à 200 ; défaut 100 | toujours |
| `view.fov` | Integer, `°` | Immediate | 10 à 100 ; défaut 49 (intérieur) | toujours |
| `simulation.rate` | Choice | NextLaunch | 400, 800, 1000, 2000 Hz ; défaut 1000 (`SimulationRate`) | toujours |

Les options `car.*` et `view.*` portent sur `session.vehicle` (réglages par véhicule).

## Lecteurs

| Type | Godot (`Client/Options/OptionsView.cs`) | Avalonia (`Launcher`) |
|---|---|---|
| Toggle | `CheckButton` | `ToggleSwitch` |
| Integer, Real | `HSlider` + étiquette valeur et unité | `Slider` + `NumericUpDown` |
| Choice | `OptionButton` | `ComboBox` |

- Ligne cachée si `!Visible`, grisée si `!Enabled` ou `IsReadOnly`. Résultat `Pending` : mention « au prochain départ », « au prochain essai » ou « au prochain lancement » selon `Apply`.
- Rafraîchissement : quand `Revision` change, et toutes les 0,25 s tant que le panneau est visible (touches cockpit).
