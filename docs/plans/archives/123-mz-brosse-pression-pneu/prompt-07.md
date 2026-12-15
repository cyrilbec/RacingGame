# Prompt 07 — Bascule de la Porsche 992 GT3 R et de l'IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-variante.md](contrat-variante.md), [contrat-pression.md](contrat-pression.md), [contrat-reference.md](contrat-reference.md).

- Objectif : faire passer `2024_porsche_992_gt3_r` et `indycar_2026_road` à `discreteBrush`, conformément à la section « Bascule d'une voiture » de contrat-variante.
- Fichiers de départ :
  - `content/vehicles/2024_porsche_992_gt3_r/vehicle.json` et `content/vehicles/indycar_2026_road/vehicle.json` (`physicsModel`, `tires.compounds.*.pneumaticTrail`) ;
  - `src/RacingGame.Physics/Contracts/PhysicsModelRevision.cs` (`PhysicsModelRevision.Current`) ;
  - `src/RacingGame.Physics.Headless/FfbPhysicalScenarios.cs` (`AlignmentTorqueAB` : retirer le contrôle `DecayExponent: 3f`, réajuster les bornes `RefMz*` à la nouvelle physique et consigner l'écart).
- Validation :
  - `RG_ONLY=texture FFB|alignement Mz|composantes|Empreinte|pression :|brosse discrétisée`. Avec `RG_LIST=1`, retrouver le libellé de `FfbDirectDriveScenarios.ComponentsAcrossRates`.
  - Puis `./tools/rg-only-from-diff.ps1` pour les autres contrôles touchés, et `--update-fingerprints` une seule fois.
  - Bandes R98, MzRatio et `HF_sous` du contrat pour les deux voitures, comparées au tableau de contrat-reference.
  - Banc obligatoire (le coût du pas change) : `--bench` à 1 000 et 2 000 Hz, au repos et avec la grille (`AdversairesScenarios.Load`) ; tout `AVERT` absent de la référence se signale.
- Ne pas modifier `src/RacingGame.Physics.Headless/BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Critère de sortie : bandes tenues, empreinte régénérée et révision incrémentée (signalées), banc sans `AVERT` nouveau, puis commit. Les lignes « Acquis » proposées donnent `R98`, `MzRatio` et `HF_sous` par voiture.
