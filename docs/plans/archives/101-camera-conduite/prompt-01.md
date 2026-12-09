# Prompt 01 — Scénarios et squelette

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mouvement.md](contrat-mouvement.md).

- Objectif : créer `src/RacingGame.Frontend/Camera/CameraMotion.cs` avec les signatures et un `Step` vide ; écrire les cas de référence dans `src/RacingGame.Physics.Headless/CameraMotionScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/DriverBodyScenarios.cs` (modèle), `src/RacingGame.Physics.Headless/CameraRigScenarios.cs` (contrôle d'allocation ~l.160), `src/RacingGame.Physics.Headless/Program.cs` (appels `Run` ~l.786).
- Un contrôle dans `Program.cs`, libellé commençant par « mouvement caméra : calcul ».
- Scénarios d'itération : `RG_ONLY=mouvement caméra`.
- Critère de sortie : la solution compile, le contrôle échoue sur ses assertions.
