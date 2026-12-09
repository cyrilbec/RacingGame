# Prompt 01 — Scénarios et squelette de l'optique

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-optique.md](contrat-optique.md).

- Objectif : créer `src/RacingGame.Frontend/Camera/PhotoMode.cs` (signatures, corps vides) et les cas de référence dans `src/RacingGame.Physics.Headless/PhotoModeScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/CameraRigScenarios.cs` (modèle), `src/RacingGame.Physics.Headless/Program.cs` (appels `Run` ~l.370).
- Contrôle libellé « mode photo : optique et état ».
- Scénarios d'itération : `RG_ONLY=mode photo`.
- Critère de sortie : la solution compile, le contrôle échoue sur ses assertions.
