# Prompt 06 — Calage sec de la Porsche GT3 R

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : faire entrer la GT3 R dans les bandes D1 à D10 (colonnes GT3), P1, P2 (sec, slick) par les seuls leviers de `contrat-calage.md`, dans leur ordre, un levier à la fois.
- Fichiers de départ : `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` (pneus ~l.334-460) et `SPECIFICATIONS.md` ; `docs/plans/20-calibrage-physique/mesures-depart.md` ; guide des champs `src/RacingGame.Client/vehicles/README.md` (titres par grep, section utile seulement).
- Boucle : `--calibrate-real 2024_porsche_992_gt3_r --group dry` (lignes `^REF`) → un levier → nouvelle mesure → garder ou annuler. P1 : `--group qss`, seulement après un changement de grip ou d'appui gardé. Consigner chaque essai gardé dans `SPECIFICATIONS.md`, section « Calibrage réel ».
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ne pas toucher aux bandes W (prompt 08) ni aux autres voitures (la Cup se recale au prompt 13).
- Scénarios d'itération : `RG_ONLY="calibrage réel : 2024_porsche_992_gt3_r : dry|banc réel : 2024_porsche|pneus pluie|Imola"` ; fin de prompt : headless complet. Échecs admis : `calibrage réel` des groupes `wet`, des deux autres voitures, et `qss` de la Cup (C1 dépend de ce calage).
- Critère de sortie : D1 à D10, P1, P2 dans leurs bandes pour la GT3 R, ou bande bloquante documentée selon `contrat-calage.md` ; Acquis : leviers gardés (champ avant → après), QSS Imola sec final, bandes encore hors. — essai en jeu
