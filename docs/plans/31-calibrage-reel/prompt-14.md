# Prompt 14 — Cup : ligne droite, pneu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 1 à 4 pour `porsche_992_gt3_cup`. Résultat attendu : E1-E6, L1-L7, D1 et D2 dans leurs bandes. Comportements touchés : toute la dynamique de la Cup.
- Fichiers de départ :
  - `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/vehicle.json` : `physics.massComponents` (l.~55), `aerodynamics` (l.~116), `engine` (l.~1266), `gearbox` (l.~1409), `differentials` (l.~1447), `tires` (l.~1628 ; `compounds` l.~1636, `frontModel` l.~1772, `rearModel` l.~1803) ; `SPECIFICATIONS.md` (« Valeurs : réel contre mod » l.11, « Pneus et calage » l.40, « Aérodynamique » l.68, « Limites connues » l.88).
  - `src/RacingGame.Physics.Headless/targets/porsche_992_gt3_cup.json` (lecture seule).
  - `tools/tire_sheet.py`, `tools/tire_sheets/*.json`.
  - Journal : retouches des prompts 08, 09, 11 et 12.
  - `docs/vehicle-calibration.md`, étapes 1 à 4 (l.41-65).
- À faire : mesure de départ (`--calibrate`, `--limit`), puis étapes 1, 2, 3, 4 dans l'ordre. Spécificités : moteur arrière atmosphérique 4,0 l, appui nettement inférieur à une GT3, slick de coupe monotype (manufacturier et dimensions relevés au prompt 05, différents de la GT3 R).
- Pneu : le slick de la Cup n'est pas celui de la GT3 ; partir de la forme validée de la GT3 R et n'adapter que ce que les données du pneu réel justifient (adhérence plus basse, largeur, charges). Les facteurs 0,86 (grip) et 0,83 (appui) du `SPECIFICATIONS.md` ne servent plus de justification quand une donnée directe existe.
- Les valeurs héritées du mod (colonne « mod » de la fiche) qui n'ont pas de contrepartie réelle : les garder si la mesure est dans la cible, sinon les remplacer par une valeur réelle sourcée ; le noter dans « Limites connues ».
- Pas de modification du solveur dans ce prompt (même règle qu'au prompt 12).
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel : porsche_992_gt3_cup|banc réel : porsche_992_gt3_cup|banc de limite : porsche_992_gt3_cup"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles bloquantes E1-E6, L1-L7, D1, D2 dans leur bande ou écart au journal avec mesures aux bornes ; manifestes des deux GT3 non touchés ; 0 `FAIL`.
