# Prompt 01 — Scénarios et squelettes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-postes.md](contrat-postes.md), [contrat-plans.md](contrat-plans.md).

- Objectif : créer les types des deux contrats dans `src/RacingGame.Frontend/Camera/Replay/` avec des corps vides (tableaux vides, valeurs `default`), et écrire les scénarios de tous les cas de référence dans `src/RacingGame.Physics.Headless/ReplayTvScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/CameraRigScenarios.cs` (modèle de scénario, `Require`, contrôle d'allocation ~l.160), `src/RacingGame.Physics.Headless/Program.cs` (appels `Run(...)` ~l.370), `src/RacingGame.Frontend/Camera/CameraRig.cs` (`CameraPose` l.8).
- Trois contrôles dans `Program.cs`, libellés commençant par « replay tv : postes », « replay tv : poses », « replay tv : montage ».
- Les routes de test se construisent en échantillonnant la géométrie tous les 2 m.
- Scénarios d'itération : `RG_ONLY=replay tv`.
- Critère de sortie : la solution compile, les trois contrôles échouent sur leurs assertions (pas sur une exception d'index).
