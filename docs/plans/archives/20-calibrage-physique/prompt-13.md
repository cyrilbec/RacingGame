# Prompt 13 — Calage sec de la Porsche Cup

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : faire entrer la 992 GT3 Cup dans les bandes D1 à D10 (colonnes Cup), C1 et C2 par les leviers de `contrat-calage.md`, un levier à la fois. La GT3 R est déjà calée (prompt 06) : C1 se mesure contre elle, ne pas la modifier.
- Fichiers de départ : `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/vehicle.json` (composés ~l.1639-1770) et `SPECIFICATIONS.md` (« Pneus et calage » : échelle s = 0,862 du grip de la GT3 R d'avant calage, à recalculer) ; `tools/tire_sheets/porsche_992_gt3_cup_dry.json` ; `docs/plans/20-calibrage-physique/mesures-depart.md` ; section « Calibrage réel » du `SPECIFICATIONS.md` de la GT3 R (valeurs de pneu finales).
- Ordre :
  1. grip : reprendre les valeurs de pneu calées de la GT3 R, puis régler la seule échelle s (règle « Cup » du contrat) jusqu'à D1, D4 et C1 ;
  2. répartition de freinage pour D3 à D5 (pas d'ABS : le premier essieu qui bloque fixe le seuil) ;
  3. équilibre (D6, D7), puis transitoire (D8 à D10).
- Boucle : `--calibrate-real porsche_992_gt3_cup --group dry` (lignes `^REF`) → un levier → mesure → garder ou annuler ; C1 par `--group qss` après chaque valeur de s gardée. Consigner dans `SPECIFICATIONS.md` : section « Calibrage réel », et « Pneus et calage » mise à jour (s final, chronos QSS des deux voitures, rapport).
- Sans aides : règle du contrat ; le contrôle `cockpit : 992 Cup sans ABS ni TC` reste vert.
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ne pas toucher aux deux GT3 ni aux bandes W.
- Scénarios d'itération : `RG_ONLY="calibrage réel : porsche_992_gt3_cup|banc réel : porsche_992_gt3_cup|992 Cup"` ; fin de prompt : headless complet. Échecs admis : `calibrage réel` des groupes `wet`, et `qss` pour W12 et W13 seulement.
- Critère de sortie : D1 à D10, C1, C2 dans leurs bandes, ou bande bloquante documentée ; Acquis : s final, répartition de freinage, leviers gardés, bandes encore hors. — essai en jeu
