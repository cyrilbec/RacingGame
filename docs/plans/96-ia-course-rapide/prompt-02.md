# Prompt 02 — Pilote humain : traits, aléa, bruit par tour

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md).

- Objectif : `DriverRandom`, `DriverPersona`, `SpeedProfile.ComputeInto` et le nouveau constructeur d'`AiDriver` avec bruit par tour et erreurs rares, sans allocation dans `GetCommand`. Sans persona (constructeurs existants), `AiDriver` reste identique au bit près.
- Fichiers de départ : `src/RacingGame.AI/AiDriver.cs` (constructeur ~33, `GetCommand` ~98, `LoopsCompleted` ~78, lecture interpolée ~291), `src/RacingGame.AI/SpeedProfile.cs` (`Compute`). `AiDriver.cs` reste sous 500 lignes : le bruit va dans `src/RacingGame.AI/DriverNoise.cs`.
- Scénarios (nouveau `src/RacingGame.Physics.Headless/AiPersonaScenarios.cs`, enregistrés près d'`AiDriverScenarios`) :
  - « IA pilote : aléa de référence » : valeur du contrat pour la graine 0 ; deux `DriverPersona` de même graine = mêmes traits.
  - « IA pilote : traits selon la force » : à 0,80 et 1,00, chaque trait respecte la formule du contrat (tirages compris).
  - « IA pilote : sans persona identique » : les tours de `AiDriverScenarios.VerifyLaps` (ovale) donnent le même temps au bit près qu'avant (relever la valeur avec `git stash`).
  - « IA pilote : dispersion » : ovale, 3 tours, force 0,80 puis 1,00, même graine : écart-type des temps au tour plus grand à 0,80 ; deux exécutions identiques au bit près.
  - « IA pilote : 0 allocation » : `GC.GetAllocatedBytesForCurrentThread` sur 5 000 appels `GetCommand` après échauffement (passage du nœud 0 compris) = 0.
- Scénarios d'itération : `RG_ONLY=IA pilote|AiDriver|chrono optimal`.
- Critère de sortie : ces scénarios passent, scénarios IA existants inchangés.
