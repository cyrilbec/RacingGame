# Prompt 02 — Rugosité échantillonnée sur l'empreinte

Modèle : Sonnet, thinking high (égalité au bit du chemin historique, zéro allocation dans le pas)

Contrats à lire : [contrat-relief.md](contrat-relief.md).

- Objectif : option `physicsModel.roadProfile.sampling` selon le contrat. N'activer l'option sur aucun véhicule dans ce prompt.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Soil.cs` (`RoadProfileHeight`, `RoadProfileAt`), `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`TrySampleTireContact`), `src/RacingGame.Physics/VehicleSimulator.Suspension.cs` (`SampleWheel`), `src/RacingGame.Physics/Configuration/PhysicsModelParser.cs` (`Suspension`, modèle à suivre), `content/vehicles/vehicle.schema.json` (`physicsModel`).
- Tests d'abord : `tests/RacingGame.Physics.Tests/Pneus/RoadProfilePatchScenarios.cs` avec les cas du contrat, plus un test du lecteur (absent, `hub`, `patch`, valeur inconnue). Ils échouent avant le code.
- Ne pas modifier `IndyGripRouteTests.cs`, `TireContactSlopeScenarios.cs`, `KerbTeethReviewScenarios.cs` ni leurs seuils ; un seuil faux donne `Bloqué (échec : …)`.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only RoadProfilePatch`, puis `-Only TireContactSlope` et `-Only KerbTeeth`, puis `-Palier reference -Only IndyGripRoute` (inchangé au bit, l'option étant absente). Banc exigé par `AGENTS.md` : la cadence et le coût du pas sont touchés.
- Critère de sortie : tests verts, sorties de `IndyGripRoute` identiques à celles du prompt 01, banc sans `AVERT`. Le compte rendu donne les RMS de la convergence et le coût du pas avant et après.
