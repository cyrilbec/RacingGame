# Prompt 05 — Scénario des bandes de référence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : écrire `CalibrationTargetScenarios.Verify(string vehicleFolder, VehicleSpecs specs, string group)` (nouveau fichier `src/RacingGame.Physics.Headless/CalibrationTargetScenarios.cs`), un `Require` par bande de `CalibrationTargets.For` du groupe, message `REF <Id> : <valeur> hors [<Min> ; <Max>]`. Enregistrer `Run("calibrage réel : <véhicule> : <groupe>", …)` dans `Program.cs` pour les trois voitures et les trois groupes. Aucun véhicule modifié.
- Fichiers de départ : `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs` (déjà écrits ; ne pas les modifier) ; `CalibrationScenarios.Require` ~l.620 (forme du message) ; `docs/plans/20-calibrage-physique/mesures-depart.md` (bandes déjà hors).
- Tous les `Require` d'un scénario sont évalués avant l'échec (liste complète des bandes hors dans un seul message), pour que les prompts de calage voient tout d'un coup.
- Une bande de `CalibrationTargets.Informative` est affichée (`HORS(est)` si elle est hors) et n'entre pas dans l'échec. Les bandes estimées restent exigées tant qu'elles n'y figurent pas.
- Le rapport `--calibrate-real` et le scénario partagent le même calcul des valeurs (une fonction, deux appelants).
- Durée : mesurer `banc réel` et `calibrage réel` réunis pour les trois voitures. Au-delà de 300 s, retirer les scénarios du groupe `qss` de `Program.cs` (ils restent dans `--calibrate-real --group qss`) et l'écrire dans le compte rendu.
- Échecs attendus : ces scénarios échouent tant que le calage n'est pas fait (prompts 06 à 08). Fin de prompt : headless complet ; seuls les échecs `calibrage réel` des bandes listées dans `mesures-depart.md` sont admis, tout autre échec est une régression à corriger.
- Scénarios d'itération : `RG_ONLY="calibrage réel"`.
- Critère de sortie : les bandes hors des scénarios sont exactement celles de `mesures-depart.md` ; Acquis : durée par voiture et par groupe, groupe retiré des assertions s'il y en a un.
