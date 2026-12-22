# Prompt 07 — Pluie : eau liée aux pilotes des adversaires

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilotes.md](contrat-pilotes.md) (§ 6), [contrat-scenarios.md](contrat-scenarios.md) (S8).

- **Objectif.**
  - `IDriverCommandSource.BindTrackState`, son appel dans `CarWorld.ConfigureTrack` et à l'ajout d'une source, et sa transmission par `StartGateDriver`.
  - `AiDriver.BindsWetGrip`.
  - Écrire S8.
- **Fichiers de départ.**
  - `src/RacingGame.Session/IDriverCommandSource.cs`.
  - `src/RacingGame.Session/Race/CarWorld.cs` (`ConfigureTrack`, `Add`) et `CarWorld.Clusters.cs` (lecture de `ReadsSharedTrackState`).
  - `src/RacingGame.Race.Server/StartGateDriver.cs` et `src/RacingGame.AI/AiDriver.cs`.
  - Le scénario de pluie existant que l'on retrouve par `grep -rl TrackWaterState src/RacingGame.Harness`.
- **Règles.**
  - Sans `BindsWetGrip`, tout reste identique au bit près : `-Only Determinisme`, `-Only Pipeline`, `-Only Peloton` et `-Only AiOptimalReplay` passent sans changement.
  - Ne modifier ni les seuils de `contrat-scenarios.md`, ni S1 à S6.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier reference -Only IaRythme` ;
  - les fragments de non-régression ci-dessus ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - S8 passe, et S1 à S6 passent toujours.
  - Le compte rendu donne le meilleur tour sous la pluie, rapporté au tour sec.
