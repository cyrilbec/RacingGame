# Prompt 06 — Calage sec de la Porsche

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : faire entrer la Porsche dans les bandes D1 à D10, P1, P2 (sec, slick) par les seuls leviers de `contrat-calage.md`, dans leur ordre, un levier à la fois.
- Fichiers de départ : `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` (pneus ~l.334-460) et `SPECIFICATIONS.md` ; `docs/plans/20-calibrage-physique/mesures-depart.md` ; guide des champs `src/RacingGame.Client/vehicles/README.md` (titres par grep, section utile seulement).
- Boucle : `--calibrate-real 2024_porsche_992_gt3_r` filtré sur `^REF D|^REF P` → un levier → nouvelle mesure → garder ou annuler. Consigner chaque essai gardé dans `SPECIFICATIONS.md`, section « Calibrage réel ».
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ne pas toucher aux bandes W (prompt 08).
- Scénarios d'itération : `RG_ONLY="calibrage réel : 2024_porsche|banc réel|pneus pluie|Imola"` ; fin de prompt : headless complet. Les échecs admis : bandes W et bandes de la Mercedes encore hors.
- Critère de sortie : D1 à D10, P1, P2 dans leurs bandes pour la Porsche, ou bande bloquante documentée selon `contrat-calage.md` ; Acquis : leviers gardés (champ avant → après), bandes encore hors. — essai en jeu
