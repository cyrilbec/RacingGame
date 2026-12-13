# Contrat — données du pneu : radial, clés mortes, carrossage

Lu par les prompts 07, 08 et 09. Unités SI ; repère ISO 8855 (+Y à gauche) ; roues paires = gauche.

## Radial : une seule source (prompt 07, sans changement de bit)

- `StepTangent` lit la raideur radiale dans `_specs.GetUnsprungWheel(front)!.Value.TireRateNPerMeter` au lieu de `axle.RadialStiffnessNPerM` ; le reste de l'expression est inchangé (`fz / (double)rate`). Les valeurs sont égales au bit sur les quatre voitures.
- `PhysicsModelAxleSpecs` perd `RadialStiffnessNPerM`, `RadialDampingNsPerM` et `UnsprungMassKg`. `PhysicsModelParser.Axle` refuse ces trois clés avec `InvalidDataException("<chemin>.<clé> est retirée : la source unique est physics.suspension.<front|rear>.unsprungWheel.")`.
- Un véhicule avec `physicsModel` sans `unsprungWheel` à l'avant ou à l'arrière est refusé : `physicsModel : unsprungWheel obligatoire à l'avant et à l'arrière (source unique du radial)`.
- Scénarios qui utilisent ces membres (`ParcMontes`, `PhysiqueModeleScenarios.Chargement`, `PhysiqueModeleScenarios.Variante`, `SuspensionIntegrationScenarios`) : lire `UnsprungWheelSpecs.TireRateNPerMeter` à la place, mêmes valeurs attendues.
- 992 Cup : `tireDampingNsPerMeter` reste 600 (valeur lue par le solveur, fiche de cadrage) ; dans `content/vehicles/porsche_992_gt3_cup/SPECIFICATIONS.md`, la ligne du pneu dit « amortissement radial 600 N·s/m, estimation ; 1 300 / 1 400 N·s/m (GT3 R) n'étaient pas lus ».

## Clés de composé sans effet (prompt 07)

Clés examinées, dans `physics.tires` et `physics.tires.compounds[].compound` des quatre manifestes : `peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `staticGripMultiplier`, `longitudinalSlipStiffness`, `lateralRelaxationLengthMeters`, `tractionSlip.peakSlipRatio`.

Épreuve, une clé à la fois, sur les quatre voitures ensemble :
1. multiplier sa valeur par 1,1 dans les quatre `vehicle.json` (toutes ses occurrences) ;
2. lancer `RG_ONLY="Empreinte du mode nouveau|texture FFB|retour de force"` ;
3. restaurer les fichiers (`git checkout -- content/vehicles`).

Verdict : **morte** si aucune empreinte ni aucun contrôle ne change ; **vivante** sinon (noter le contrôle qui bouge). Une clé morte est retirée des quatre manifestes et de `content/vehicles/vehicle.schema.json`, puis refusée au chargement d'un véhicule : propriété C# supprimée si son type ne sert qu'aux véhicules, sinon erreur `ValidateCompounds` « `<chemin>` : clé sans effet avec physicsModel ». `surfaces.json` n'est pas touché. Une clé vivante reste ; le compte rendu dit quel calcul la lit.

## Carrossage : migration et activation (prompt 08, changement de comportement)

Correspondance (même forme quadratique ; l'ancien facteur valait `1 + L γ_opt²` à l'optimum, le nouveau vaut 1) :

| `tires.frontModel` / `rearModel` (retirée) | `physicsModel.front` / `rear` |
|---|---|
| `camberThrustPerRad` | `camberThrustPerRad` |
| `camberGripOptimumRadians` | `camberOptimumRad` |
| `camberGripLossPerRad2` | `camberCurvaturePerRad2` |

Valeurs, identiques à l'avant et à l'arrière :

| Voiture | poussée (1/rad) | optimum (rad) | courbure (1/rad²) | Source |
|---|---|---|---|---|
| `2024_porsche_992_gt3_r` | 0,3 | 0,05 | 5 | manifeste actuel |
| `porsche_992_gt3_cup` | 0,3 | 0,05 | 5 | manifeste actuel |
| `indycar_2026_road` | 0,3 | 0,04 | 5 | manifeste actuel |
| `mercedes_amg_gt3` | 0,3 | 0,05 | 5 | estimation : valeurs de la GT3 R (même catégorie) |

- Restent dans `tires.*Model` : `camberLoadShiftPerRad` (couches thermiques), `staticCamberRadians` (géométrie).
- `TireModelSettings` perd `CamberThrustPerRad`, `CamberGripOptimumRadians`, `CamberGripLossPerRad2` et `CamberGripFactor` (plus lus après le prompt 04). Le chargement refuse ces trois clés dans `tires.*Model` : « `<chemin>` : déplacée dans physicsModel.<front|rear> ».
- `PhysicsModelRevision.Current` 6 → 7, puis `--update-fingerprints` (seul prompt qui le fait).

Scénario « carrossage : poussée active en mode physicsModel » (prompt 08), pour chaque voiture, en ligne droite à 100 km/h sur sol sec, volant au centre, après 2 s de stabilisation :
- `ΔFy = Fy(avant gauche) − Fy(avant droite)` comparé au même calcul sur la variante sans clés de carrossage, en mémoire ;
- attendu : `ΔFy_avec − ΔFy_sans = −C_γ (γ_g F_z,g + γ_d F_z,d) μ̄` à 10 % près, `γ` le carrossage rentrant de chaque roue et `F_z` sa charge, lus dans l'état publié, `μ̄` le facteur d'adhérence publié (sinon 1, tolérance 20 %) ; si `γ` n'est pas publié, contrôle de signe et d'ordre de grandeur seulement : `|ΔFy_avec − ΔFy_sans| > 0,01 F_z` moyen ;
- signe : un carrossage négatif (haut de roue vers la caisse) donne une poussée vers l'intérieur de la voiture.
