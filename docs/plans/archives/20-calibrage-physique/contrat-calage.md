# Contrat — règles de calage

Lu par les prompts 06, 07, 13, 08, 09. Méthode générale : `docs/vehicle-calibration.md` (principes, un levier à la fois).

## Autorisé

- Données : `vehicle.json` du véhicule (schéma `vehicle.schema.json`, `tools/validate_vehicle_schema.py`). Aucun code de modèle, aucun effet synthétique (option C hors plan).
- Une seule constante de code, au prompt 08 : la valeur par défaut de `TrackWaterSettings.WetnessReferenceMeters` (`src/RacingGame.Physics/Track/TrackWaterSettings.cs` ~l.9). Elle est lue aussi par l'IA (`WetGripField`) et le shader de piste (`RubberOverlay`) : commit séparé, valeur dans [0,15 ; 2] mm, justification (balayage de `mesures-depart.md`, littérature) dans `docs/calibration-references.md`.
- Chaque valeur reste dans une plage physique ; source ou raisonnement consignés dans le `SPECIFICATIONS.md` du véhicule, section « Calibrage réel » (tableau : levier, avant → après, bandes touchées, mesure avant → après).

## Leviers par bande (dans cet ordre)

| Bandes | Levier | Champs |
|---|---|---|
| D1, D4, D5 | grip mécanique slick | `compounds[slick].surfaces.tarmacDry` `lateralGrip`, `longitudinalGrip`, `loadSensitivity` |
| D2, D3 | appui, balance | `aeroMap`, `rearDownforceScale` (les SCx/SCz affichés par `--calibrate` restent plausibles) |
| D3 à D5, Cup seulement | répartition de freinage | champ de répartition avant/arrière du manifeste (guide des véhicules) : sans ABS, le premier essieu qui bloque fixe le seuil |
| D6, D7 | équilibre | répartition de raideur anti-roulis (champs des barres et ressorts du guide des véhicules), `nominalLoadNewtons` par essieu, `peakSlipAngleDegrees` avant/arrière |
| D8 à D10 | transitoire | longueur de relaxation / amortissement de carcasse (`CarcassLateralDampingRatio` et champs voisins de `frontModel`/`rearModel`), inertie de lacet par les composants de `massComponents` (masse totale inchangée) |
| P1, P2, M1, C1, C2 | validation seulement | ne rien régler pour le chrono ; un écart renvoie à la bande D responsable |
| W1 à W7, W15 | adhérence mouillée | `compounds[*].surfaces.tarmacWet` (multiplicateurs) |
| W16 | progressivité avec la hauteur | `WetnessReferenceMeters` (valeur du balayage de `mesures-depart.md`), puis `evacuationMm` du pneu pluie |
| W8 à W11 | effet de la vitesse | `slidingVelocityScaleMps`, `evacuationMm` du pneu pluie |
| W12 à W14 | validation | comme P1 |

## Règles

- Classe de pneu GT3 (GT3 R, Mercedes) : mêmes valeurs `tarmacWet` et mêmes réglages d'eau du pneu pour les deux voitures, sauf source propre à un manufacturier.
- Cup : son pneu est celui de la GT3 R à l'échelle s (`SPECIFICATIONS.md` de la Cup, « Pneus et calage »). Sec : s s'applique à `lateralGrip` et `longitudinalGrip` du slick et du pluie, et se reporte dans `tools/tire_sheets/porsche_992_gt3_cup_dry.json` (`mu.lateral`, `mu.longitudinal`). Mouillé : mêmes rapports `tarmacWet` ÷ `tarmacDry` que la GT3 R ; un rapport propre à la Cup seulement si une bande W de la Cup reste hors, raison consignée.
- Cup : ne jamais ajouter `driverAids`, `cockpit.abs` ni `cockpit.tractionControl`.
- Mesurer avant et après chaque levier avec `--calibrate-real <véhicule> --group <groupe>` ; ne garder un changement que s'il rapproche au moins une bande sans en faire sortir une autre.
- Scénarios intouchables : `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` et leurs seuils. Un seuil faux = `Bloqué (échec : …)`.
- Scénarios existants qui recoupent le calage : `WetTireScenarios` (pneu pluie vs slick), `WetAiScenarios` (slick 40–90 % plus lent), `ImolaScenarios` (plafond FFB), `CalibrationScenarios.VerifyPerformance` (Mercedes), `FuelScenarios`, `CockpitScenarios.CupWithoutAids`. Un seuil **estimé** de ces fichiers contredit par une bande **sourcée** peut être déplacé, dans un commit séparé dont le message cite la bande ; sinon `Bloqué`.
- Empreinte de déterminisme : régénérée dans un commit justifié (« calage <véhicule> : <bandes> »).
- Bande inatteignable avec les leviers autorisés sans en sortir une autre : ne pas forcer ; consigner levier essayé, valeur atteinte et bande bloquante dans le compte rendu. Le prompt de calage reste `Fait` ; le prompt 09 tranche (bande `HORS` : blocage ; bande `HORS(est)` : informative).
