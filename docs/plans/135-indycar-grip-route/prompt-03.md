# Prompt 03 — Précocité de l'allègement (conditionnel)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Condition, à vérifier en premier dans les « Acquis » du prompt 01 : défaut de précocité si G1 donne `ratio98 > 0,97` (moins de 3 % d'allègement avant la saturation) ou `delay98_s = 0`. Sinon : aucune modification, statut `Fait` avec l'acquis « sans objet, ratio98 = <valeur> », et fin du prompt.
- Si le défaut est constaté : trouver la cause dans le pneu avant tout réglage. Faire varier isolément, dans les bornes de `PhysicsModelParser`, la raideur de carcasse latérale, puis la raideur de brosse latérale de l'avant IndyCar. Retenir au plus une famille, seulement si elle corrige le défaut sans faire sortir R98 de `FfbColumnTests` de plus d'un point et sans dégrader R1. Si deux réglages se compensent, garder les valeurs initiales et consigner le diagnostic.
- Fichiers de départ : `src/RacingGame.Physics/Components/Tires/DiscreteBrushModel.cs` (`Step`), `content/vehicles/indycar_2026_road/vehicle.json` (`physicsModel.front`), `tests/RacingGame.Physics.Tests/Pneus/TireBrushScenarios.cs` (`Curves`).
- Ne pas modifier `IndyGripRouteTests.cs`, `TireBrushScenarios.cs` ni leurs seuils.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only TireBrush`, `-Palier reference -Only IndyGripRoute` et `-Only FfbColumn`.
- Critère de sortie : soit sans objet, soit un paramètre changé, justifié dans `content/vehicles/indycar_2026_road/SPECIFICATIONS.md` (avant/après de `ratio98`, R98 et R1).
