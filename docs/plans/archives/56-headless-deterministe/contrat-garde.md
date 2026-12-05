# Contrat — garde « architecture : déterminisme »

Lu par le prompt 07.

## Contrôle

- Nouveau contrôle bloquant `architecture : déterminisme (horloge, attente, aléa, culture hors bancs et adaptateurs déclarés)` dans `ArchitectureScenarios.cs`, méthode `VerifyDeterminism()`, enregistré par `Run(...)` à côté de `architecture` dans `Program.cs`.
- Analyse de l'IL, comme `VerifyNativeCalls` : réutiliser `Bodies(type)`, la table `OneByte`/`TwoByte` et `Resolve` (l. ~293-350) ; ajouter un parcours qui rend les **membres** appelés (`MethodBase`) et pas seulement leurs types. Méthodes générées par le compilateur (lambdas, fonctions locales, machines à états) : rattachées à leur type englobant d'origine par le nom du type (`<>c`, `<Nom>d__`), donc au fichier déclarant.
- Assemblées analysées : toutes celles que charge déjà `Verify()` (production + `RacingGame.Physics.Headless`).

## Membres refusés

| Famille | Membres |
|---|---|
| Horloge | `Stopwatch.GetTimestamp`, `Stopwatch.StartNew`, `Stopwatch.GetElapsedTime`, `Stopwatch..ctor`, `DateTime.get_Now`, `DateTime.get_UtcNow`, `DateTimeOffset.get_Now`, `DateTimeOffset.get_UtcNow`, `Environment.get_TickCount`, `Environment.get_TickCount64`, `TimeProvider.get_System` |
| Attente | `Thread.Sleep`, `Task.Delay`, `SpinWait.SpinUntil` (hors `HeadlessEnvironment`) |
| Aléa | `Random..ctor()` sans graine, `Random.get_Shared`, `Guid.NewGuid` (contrôles : `HeadlessEnvironment.UniqueName`) |
| Culture | `CultureInfo.get_CurrentCulture`, `CultureInfo.get_CurrentUICulture`, `double/float/decimal.Parse(string)` et `TryParse(string, out …)` sans `IFormatProvider`, `Convert.ToDouble(string)`, `Convert.ToSingle(string)`, `string.ToLower()`, `string.ToUpper()` |

`Stopwatch.Frequency` (constante) reste permis partout.

## Déclarés (liste dans le code, chaque entrée avec sa raison)

`private static readonly Dictionary<string, string> DeterminismAdapters` : nom d'assemblée ou nom complet de type (un type imbriqué ou généré hérite de son type englobant) → raison. Point de départ, à compléter **uniquement** par des adaptateurs de production réels, des outils hors suite ou des bancs :

- banc : types `SuiteRunner`, `HeadlessEnvironment`, `VirtualClock`, `SteppingClock`, types de banc listés un par un (aucune règle sur les noms), `InfoTimingBench` compris, outil hors suite `DrainageMapTool` ;
- production : assemblées `RacingGame.Audio`, `RacingGame.Audio.Fmod`, `RacingGame.Launcher` ; dans `Controls`, `Controls.DirectInput`, `Host` et `Host.Native`, les seuls types adaptateurs listés dans le code ; types `MonotonicDeadlineWaiter`, `CadenceTimer`, `RealtimePhysicsLoop`, travailleurs adversaires, `PhysicsSession`, `ConfiguredDriver` (défaut `TimeProvider.System`), `OptimalLapSearch` ;
- `Guid.NewGuid` : aux contrôles, seulement par `HeadlessEnvironment.UniqueName` (nom de dossier ou de fichier temporaire) ; en production, dans les types déclarés.

Un type de contrôle bloquant n'est jamais déclaré : le code d'un banc va dans un type de banc déclaré. Un appel refusé hors liste fait échouer le contrôle avec `Type.Méthode → membre`, toutes les violations listées.

## Essai

Le contrôle doit échouer sur un appel ajouté pour l'essai (par exemple `Thread.Sleep(1)` dans un scénario bloquant), puis réussir une fois l'appel retiré ; noter l'essai dans le compte rendu, ne pas le commiter.
