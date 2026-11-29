# Contrat — règles de calage

Lu par les prompts 06, 07, 08, 09. Méthode générale : `docs/vehicle-calibration.md` (principes, un levier à la fois).

## Autorisé

- Données seulement : `vehicle.json` du véhicule (schéma `vehicle.schema.json`, `tools/validate_vehicle_schema.py`), et pour le mouillé les constantes d'eau de la piste ci-dessous. Aucun code de modèle, aucun effet synthétique (option C hors plan).
- Chaque valeur reste dans une plage physique ; source ou raisonnement consignés dans le `SPECIFICATIONS.md` du véhicule, section « Calibrage réel » (tableau : levier, avant → après, bandes touchées, mesure avant → après).

## Leviers par bande (dans cet ordre)

| Bandes | Levier | Champs |
|---|---|---|
| D1, D4, D5 | grip mécanique slick | `compounds[slick].surfaces.tarmacDry` `lateralGrip`, `longitudinalGrip`, `loadSensitivity` |
| D2, D3 | appui, balance | `aeroMap`, `rearDownforceScale` (les SCx/SCz affichés par `--calibrate` restent plausibles) |
| D6, D7 | équilibre | répartition de raideur anti-roulis (champs des barres et ressorts du guide des véhicules), `nominalLoadNewtons` par essieu, `peakSlipAngleDegrees` avant/arrière |
| D8 à D10 | transitoire | longueur de relaxation / amortissement de carcasse (`CarcassLateralDampingRatio` et champs voisins de `frontModel`/`rearModel`), inertie de lacet par les composants de `massComponents` (masse totale inchangée) |
| P1, P2, M1 | validation seulement | ne rien régler pour le chrono ; un écart renvoie à la bande D responsable |
| W1 à W7, W15 | adhérence mouillée | `compounds[*].surfaces.tarmacWet` (multiplicateurs) |
| W8 à W11 | effet de la vitesse | `slidingVelocityScaleMps`, `evacuationMm` du pneu pluie, puis `TrackWaterSettings.WetnessReferenceMeters` (constante de piste, commune aux deux voitures, littérature citée) |
| W12 à W14 | validation | comme P1 |

## Règles

- Même classe de pneu (slick GT3, pluie GT3) : mêmes multiplicateurs mouillés et mêmes réglages d'eau pour les deux voitures, sauf source propre à un manufacturier.
- Mesurer avant et après chaque levier avec `--calibrate-real <véhicule>` ; ne garder un changement que s'il rapproche au moins une bande sans en faire sortir une autre.
- Scénarios intouchables : `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` et leurs seuils. Un seuil faux = `Bloqué (échec : …)`.
- Scénarios existants qui recoupent le calage : `WetTireScenarios` (pneu pluie vs slick), `WetAiScenarios` (slick 40–90 % plus lent), `ImolaScenarios` (plafond FFB), `CalibrationScenarios.VerifyPerformance` (Mercedes), `FuelScenarios`. Un seuil **estimé** de ces fichiers contredit par une bande **sourcée** peut être déplacé, dans un commit séparé dont le message cite la bande ; sinon `Bloqué`.
- Empreinte de déterminisme : régénérée dans un commit justifié (« calage <véhicule> : <bandes> »).
- Bande inatteignable avec les leviers autorisés sans en sortir une autre : ne pas forcer ; consigner levier essayé, valeur atteinte et bande bloquante dans le compte rendu (repris par le prompt 09).
