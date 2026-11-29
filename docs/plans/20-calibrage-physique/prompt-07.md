# Prompt 07 — Calage sec de la Mercedes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : comme le prompt 06, pour la Mercedes-AMG GT3 : bandes D1 à D10 et M1 ; ses `PerformanceBands` existantes (`Program.cs` ~l.362) restent vertes.
- Fichiers de départ : `src/RacingGame.Client/vehicles/mercedes_amg_gt3/vehicle.json` et `SPECIFICATIONS.md` ; `docs/plans/20-calibrage-physique/mesures-depart.md` ; la section « Calibrage réel » du `SPECIFICATIONS.md` de la Porsche (méthode et leviers déjà efficaces, à essayer d'abord).
- Boucle : `--calibrate-real mercedes_amg_gt3` filtré sur `^REF D|^REF M` → un levier → mesure → garder ou annuler ; consigner dans `SPECIFICATIONS.md`.
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ne pas toucher à la Porsche ni aux bandes W.
- Scénarios d'itération : `RG_ONLY="calibrage réel : mercedes|banc réel|calibrage Mercedes"` ; fin de prompt : headless complet ; seuls échecs admis : bandes W.
- Critère de sortie : D1 à D10 et M1 dans leurs bandes, ou bande bloquante documentée ; Acquis : leviers gardés, bandes encore hors. — essai en jeu
