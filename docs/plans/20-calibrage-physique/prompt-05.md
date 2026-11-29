# Prompt 05 — Scénario des bandes de référence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : écrire `CalibrationTargetScenarios.Verify(string vehicleFolder, VehicleSpecs specs)` (nouveau fichier `src/RacingGame.Physics.Headless/CalibrationTargetScenarios.cs`), un `Require` par bande de `CalibrationTargets.For`, message `REF <Id> : <valeur> hors [<Min> ; <Max>]`. Enregistrer `Run("calibrage réel : <véhicule>", …)` dans `Program.cs` pour les deux voitures. Aucun véhicule modifié.
- Fichiers de départ : `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs` (déjà écrits ; ne pas les modifier) ; `CalibrationScenarios.Require` ~l.620 (forme du message) ; `docs/plans/20-calibrage-physique/mesures-depart.md` (bandes déjà hors).
- Tous les `Require` d'un véhicule sont évalués avant l'échec (liste complète des bandes hors dans un seul message), pour que les prompts de calage voient tout d'un coup.
- Durée : si le scénario dépasse 120 s par voiture (mesurer), sortir W12, W13, P1, M1 (QSS) des assertions vers `--calibrate-real` seul, et l'écrire dans le compte rendu.
- Échecs attendus : ce scénario échoue tant que le calage n'est pas fait (prompts 06 à 08). Fin de prompt : headless complet ; seuls les échecs `calibrage réel` listés dans `mesures-depart.md` sont admis, tout autre échec est une régression à corriger.
- Scénarios d'itération : `RG_ONLY="calibrage réel"`.
- Critère de sortie : les bandes hors du scénario sont exactement celles de `mesures-depart.md` ; Acquis : durée par voiture, bandes retirées des assertions s'il y en a.
