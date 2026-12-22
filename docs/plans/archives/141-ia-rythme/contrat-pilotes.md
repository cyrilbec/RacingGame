# Contrat — pilotes : aléa, personnalité, niveau, style, grille, pluie, options

Lu par les prompts 04 (§ 1 à 4), 05 (§ 1 à 4), 06 (§ 5), 07 (§ 6), 08 (§ 7). Un prompt peut ajouter un membre, jamais en renommer un.

## 1. `AiRandom` (`src/RacingGame.AI/AiRandom.cs`)

- **Type.** `public struct AiRandom`, générateur SplitMix64 sans état partagé.
- **Graine.** `AiRandom.For(ulong seed, int slot, ulong stream)` démarre à l'état `seed ^ (slot × 0x9E3779B97F4A7C15) ^ (stream × 0xD1B54A32D192ED03)`. Les produits sont non signés et pris modulo 2^64.
- **Tirages.**
  - `NextULong()` : s += 0x9E3779B97F4A7C15 ; z = s ; z = (z ^ (z >> 30)) × 0xBF58476D1CE4E5B9 ; z = (z ^ (z >> 27)) × 0x94D049BB133111EB ; rendre z ^ (z >> 31).
  - `NextFloat01()` vaut `(NextULong() >> 40) × 2^-24`, dans [0, 1[.
  - `NextNormalClamped()` vaut (u1 + u2 + u3 + u4 − 2) × √3 avec quatre `NextFloat01`, borné à [−2, 2]. Son écart type est 1, et il n'utilise ni logarithme ni sinus.
- **Valeurs de référence.**

| Appel | Résultat |
|---|---|
| `For(1, 0, 0)` : 1er et 2e `NextULong` | `0x910A2DEC89025CC1`, `0xBEEB8DA1658EEC67` |
| `For(1, 1, 0)` : 1er `NextULong` | `0xE99FF867DBF682C9` |
| `For(2, 0, 0)` : 1er `NextULong` | `0x975835DE1C9756CE` |
| `For(1, 0, 0)` : 5 `NextFloat01` | 0,56656152 ; 0,74578172 ; 0,97100270 ; 0,44435918 ; 0,44426465 (à 1e-7 près) |

## 2. `DriverPersonality` (`src/RacingGame.AI/DriverPersonality.cs`)

- **Type.** `public readonly record struct DriverPersonality(float PaceOffset, float LapSigma, float MistakeRate, float WetOffset, float Aggression)`.
- **Tirage.** `DriverPersonality.Draw(ulong seed, int slot)` utilise `AiRandom.For(seed, slot, 0)` et fait 5 `NextFloat01`, dans cet ordre :
  - `PaceOffset` = 0,008 × u1 (écart de tour en plus, sans unité) ;
  - `LapSigma` = 0,001 + 0,003 × u2 ;
  - `MistakeRate` = 0,03 × u3 (probabilité par freinage) ;
  - `WetOffset` = 0,02 × u4 ;
  - `Aggression` = u5. Il n'est pas utilisé avant les plans 2 et 3.
- **Neutre.** `DriverPersonality.Neutral` vaut (0, 0, 0, 0, 0,5).
- **Référence**, à 1e-6 près :
  - `Draw(1, 0)` = (0,0045325 ; 0,0032373 ; 0,0291301 ; 0,0088872 ; 0,4442647) ;
  - `Draw(1, 1)` = (0,0073008 ; 0,0016584 ; 0,0127870 ; 0,0141114 ; 0,8246716).

## 3. `AiLevel` (`src/RacingGame.AI/AiLevel.cs`, statique)

- **Écart visé par niveau.** `MaxGap = 0.10f` ; `GapOf(int level)` = (100 − clamp(level, 0, 100)) / 100 × `MaxGap`. Le niveau 50 vise 0,05 et le niveau 80 vise 0,02.
- **Sensibilité.** `LapTimeSensitivity` (S) est la constante mesurée au prompt 01 (« Acquis », pente de r(f) = T(f)/T(1) ≈ 1 + S·(1 − f)). Prompt 04 : 1,0 provisoire ; prompt 05 : valeur mesurée.
- **Conversion en rythme.** `PaceFactorFor(float gap, float sensitivity = LapTimeSensitivity)` vaut clamp(1 − max(gap, 0) / sensitivity, 0,5, 1).
- **Référence avec S = 1** : `PaceFactorFor(0)` = 1, `PaceFactorFor(0.05)` = 0,95, `PaceFactorFor(0.8)` = 0,5.

## 4. `DriverStyle` et branchement dans `AiDriver`

- **Classe.** `public sealed class DriverStyle(DriverPersonality personality, int level, ulong seed, int slot, float sensitivity = AiLevel.LapTimeSensitivity)`, dans `src/RacingGame.AI/DriverStyle.cs`.
  - `Personality` et `Level` sont en lecture seule.
  - `Reset()` réinitialise le générateur à `AiRandom.For(seed, slot, 1)`.
  - `float NextLapFactor(bool wet)` :
    - bruit = `LapSigma` × `NextNormalClamped()` ;
    - écart = max(0, `GapOf(level)` + `PaceOffset` + (`wet` ? `WetOffset` : 0) + bruit) ;
    - rendre `AiLevel.PaceFactorFor(écart, sensitivity)`.
  - `bool NextMistake()` rend `NextFloat01() < MistakeRate`.
  - `public const float MistakeOvershoot = 0.03f`.
  - Aucune allocation après la construction.
- **`AiDriver.Style`** (`DriverStyle?`, `init`, valeur par défaut `null`). À `null`, `AiDriver` reste identique au bit près : aucun chemin de calcul ne change.
- **Avec un style** :
  - **Construction.** Repérer les zones de freinage sur le profil de base :
    - un début i est un nœud tel que cible[i+1] < cible[i] − 0,5 m/s, sans que cible[i] < cible[i−1] − 0,5 m/s ;
    - la fin est le premier minimum local qui suit ;
    - le tout est rangé dans deux tableaux `int[]` alloués une fois.
  - **`Reset()`** : `Style.Reset()`, puis facteur f₀ = `Style.NextLapFactor(IsWet)`.
  - **À chaque incrément de `LoopsCompleted`** : nouveau facteur f = `Style.NextLapFactor(IsWet)`. Le profil est rempli de nouveau par `SpeedProfile.Fill` avec `Pace × f`, sans allocation, comme le fait `RefreshWetProfile`. Ce rafraîchissement utilise lui aussi `Pace × f` dès qu'un style est présent.
  - **À l'entrée dans une zone de freinage** : tirer `NextMistake()`. Si le tirage est vrai, la vitesse cible lue dans la zone est multipliée par 1 + `MistakeOvershoot` jusqu'à sa fin.
  - **`IsWet`** vaut `_wetGrip is not null && _wetGrip.MeanGrip < 0.97f`. `WetGripField.MeanGrip` est ajouté : moyenne de `_grip`, mise à jour à chaque rafraîchissement.
  - **Diagnostic.** `public float LapFactor { get; }` donne le facteur du tour en cours (1 sans style).

## 5. `AiRoster` (`src/RacingGame.Race.Server/AiRoster.cs`)

- **Classe.** `public sealed class AiRoster(AiLineSource lines, int level = AiRoster.DefaultLevel, ulong seed = AiRoster.DefaultSeed)`, avec `DefaultLevel = 80` et `DefaultSeed = 1`.
- **Méthode.** `Func<int, IDriverCommandSource> Factory(StageSetup stage, string stageId, IReadOnlyList<AiRosterCar> cars)`, où `public readonly record struct AiRosterCar(string VehicleId, VehicleSpecs Specs, VehicleConfiguration Configuration)`.
- **Pour l'indice i** :
  1. `line = lines.Resolve(stage, stageId, cars[i].VehicleId, …)` ;
  2. `new AiDriver(specs, line.LineOn(stage, specs), line.Capability, line.Pace, line.SpeedScale) { Style = new DriverStyle(DriverPersonality.Draw(seed, i), level, seed, i), BindsWetGrip = true }`. `BindsWetGrip` reste sans effet avant le prompt 07.
- **Câblage de l'hôte**, dans `GameHost.AiOpponentFactory` :
  - si `HostOptions.OpponentCapability` est renseignée (cas du harnais), le comportement actuel est gardé au bit près ;
  - sinon, `AiRoster(new AiLineSource(rel => _options.Content.TryGetDiskPath(rel, out string p) ? p : null, _options.AiLineCacheDirectory ?? AiLineSource.DefaultCacheDirectory, warn), _options.AiLevel)` ;
  - `warn` écrit dans le journal de l'hôte, comme les autres avertissements de composition ;
  - nouvelles options de `HostOptions` : `AiLevel` (`int`, 80) et `AiLineCacheDirectory` (`string?`).
- **Câblage du serveur dédié.** `DedicatedServer.Create` remplace sa fabrique par `AiRoster`, avec un cache `AiLineSource.DefaultCacheDirectory`, le niveau 80 et la graine 1 (options au prompt 08).

## 6. Pluie (prompt 07)

- **Interface.** `IDriverCommandSource` reçoit une méthode par défaut : `void BindTrackState(TrackWaterState? water) { }`.
  - `StartGateDriver` et les enveloppes de `src/` qui délèguent `ReadsSharedTrackState` la transmettent.
  - `CarWorld.ConfigureTrack` l'appelle sur chaque source déjà ajoutée. Une source ajoutée après la configuration la reçoit à l'ajout.
- **`AiDriver.BindsWetGrip`** (`bool`, `init`, `false`). À `true` et avec une eau non nulle, `BindTrackState` crée `new WetGripField(Line, water, specs)` s'il n'en a pas déjà un. `ReadsSharedTrackState` devient alors vrai.
- **Prérequis à vérifier.** `CarWorld` doit relire `ReadsSharedTrackState` après la configuration (groupement de `CarWorld.Clusters`). Sinon, recalculer le groupement dans `ConfigureTrack`.
- **Non-régression.** Sans `BindsWetGrip`, tout reste identique au bit près.

## 7. Options (prompt 08)

- **Launcher.** `session.aiLevel` dans `OptionCatalog.Session` : `OptionKind.Integer`, `OptionApply.NextStart`, de 0 à 100, pas de 1, valeur par défaut 80, libellé « Niveau des IA ».
  - Visible dans les mêmes conditions que `session.opponentVehicle`.
  - Il passe dans la requête, puis jusqu'à `HostOptions.AiLevel`, par le même chemin que `session.aiPipeline` (`SessionRequest`, `HostOptionsMapping`). Le mode Héberger l'utilise aussi.
  - Aide dans `OptionHelp.cs` : « Rythme des IA : 100 roule à environ 1 % du meilleur tour calculé pour la voiture et le circuit, 0 environ 10 % plus lentement. Chaque IA garde sa personnalité autour de ce niveau. »
- **Serveur dédié.** Nouvelles clés de `server.json`, ajoutées à `ServerConfig.Known`, et documentées dans `src/RacingGame.Race.Dedicated/README.md` :
  - `aiLevel` (de 0 à 100, 80 par défaut) ;
  - `aiSeed` (entier ≥ 0, 1 par défaut) ;
  - `aiCache` (chemin, `AiLineSource.DefaultCacheDirectory` par défaut).
