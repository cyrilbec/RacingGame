# Prompt 07 — Calage sec de la Mercedes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : comme le prompt 06, pour la Mercedes-AMG GT3 : bandes D1 à D10 (colonnes GT3) et M1 ; ses `PerformanceBands` existantes (`Program.cs` ~l.391) restent vertes.
- Fichiers de départ : `src/RacingGame.Client/vehicles/mercedes_amg_gt3/vehicle.json` et `SPECIFICATIONS.md` ; `docs/plans/20-calibrage-physique/mesures-depart.md` ; la section « Calibrage réel » du `SPECIFICATIONS.md` de la GT3 R (méthode et leviers déjà efficaces, à essayer d'abord).
- Boucle : `--calibrate-real mercedes_amg_gt3 --group dry` (lignes `^REF`) → un levier → mesure → garder ou annuler ; M1 par `--group qss` après un changement de grip ou d'appui gardé ; consigner dans `SPECIFICATIONS.md`.
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ne pas toucher aux deux Porsche ni aux bandes W.
- Scénarios d'itération : `RG_ONLY="calibrage réel : mercedes_amg_gt3 : dry|banc réel : mercedes|calibrage Mercedes"` ; fin de prompt : headless complet. Échecs admis : `calibrage réel` des groupes `wet` et de la Cup.
- Critère de sortie : D1 à D10 et M1 dans leurs bandes, ou bande bloquante documentée ; Acquis : leviers gardés, bandes encore hors. — essai en jeu
