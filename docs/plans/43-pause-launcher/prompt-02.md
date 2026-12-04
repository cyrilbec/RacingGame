# Prompt 02 — Scénarios « lien : » et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : tests d'abord. Aucune fonctionnalité : les scénarios échouent tant que le code manque.
  - Déclarer les surfaces du contrat, corps `throw new NotImplementedException()` : `HostPauseState.PausedInLauncher = 3`, `EngineSessionState.Paused = 2`, `HostOptions.LinkName`, surcharge `EngineLaunch.Build(s, sessionPath, linkName)`, membres nouveaux d'`EngineSession` (`IsLinked`, `Options`, `PausedPage`, `Resume`, `Restart`, `Quit`, `NewSession`), `LauncherLink`, `GameLink`, `RemoteOptionCatalog` (internes, `src/RacingGame.Host/Link/`), `WindowFocus` (`Controls.DirectInput`). `InternalsVisibleTo` de `Host` vers `RacingGame.Physics.Headless` s'il manque.
  - Messages : un type par ligne du tableau « Tube », déclarés avec leurs champs (records internes) ; sérialisation au prompt 03.
  - Écrire `src/RacingGame.Physics.Headless/LinkScenarios.cs` : les huit scénarios du tableau « Scénarios », enregistrés dans `Program.cs`.
  - Mécanique : les deux bouts du tube dans le même processus ; nom de tube unique par scénario (`RacingGame.Link.Test.<pid>.<n>`) ; attente d'un message par boucle bornée (2 s, `Tick` ou `Update` appelés à chaque tour), jamais par `Thread.Sleep` seul ; hôte headless et volant simulé du plan 25 (modèle : `PauseScenarios.cs`, `OptionsScenarios.cs`) ; `session liée` : démarreur de processus simulé du scénario « options : partie lancée », qui ouvre un `GameLink` sur le nom reçu dans `{link}`.
  - `WindowFocus` n'est pas appelé avec une vraie fenêtre : poignée nulle dans les scénarios, les appels rendent `false` sans lever.
  - `pause` : « 0 octet par `Tick` sans message » mesuré par `GC.GetAllocatedBytesForCurrentThread` sur 1 000 `Tick` après échauffement, lien connecté et silencieux.
  - `tools/rg-only-map.txt` : `src/RacingGame.Host/Link/**` et `Session/EngineSession*.cs` → `lien :|pause :|options :|frontière|architecture`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs`, `PauseScenarios.cs`, `OptionsScenarios.cs` (« options : partie lancée »), `src/RacingGame.Host/HostOptions.cs`, `Session/EngineSession.cs`, `Session/EngineLaunch.cs`, `PauseArbiter.cs`, `tools/rg-only-map.txt`.
- Scénarios d'itération : `RG_ONLY=lien :|pause :|options :|architecture`.
- Critère de sortie : build vert ; scénarios « lien : » rouges seulement par `NotImplementedException` ; « pause : », « options : » et empreinte inchangés.
