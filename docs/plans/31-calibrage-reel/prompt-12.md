# Prompt 12 — AMG : ligne droite, pneu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 1 à 4 pour `mercedes_amg_gt3`. Résultat attendu : E1-E6, L1-L7, D1 et D2 dans leurs bandes. Comportements touchés : toute la dynamique de la Mercedes.
- Fichiers de départ :
  - `src/RacingGame.Client/vehicles/mercedes_amg_gt3/vehicle.json` (`physics.massComponents`, `engine`, `gearbox`, `differentials`, `aerodynamics`, `tires`) et `SPECIFICATIONS.md`.
  - `src/RacingGame.Physics.Headless/targets/mercedes_amg_gt3.json` (lecture seule).
  - `tools/tire_sheet.py`, `tools/tire_sheets/*.json`.
  - Journal : sections « Retouches » et « Changements du solveur » des prompts 08, 09 et 11, à suivre comme modèle. Les clés de manifeste introduites pour la GT3 R (nouveau bloc de pneu éventuel) s'appliquent ici avec les valeurs propres à la Mercedes.
  - `docs/vehicle-calibration.md`, étapes 1 à 4 (l.41-65).
- À faire : mesure de départ (`--calibrate`, `--limit`), puis étapes 1, 2, 3, 4 dans l'ordre. Spécificités : moteur avant (V8 atmosphérique 6,2 l), répartition des masses plus à l'avant que la Porsche, pneus avant et arrière de dimensions différentes de la GT3 R : `nominalLoadNewtons` par essieu selon les charges réelles, pas par copie.
- Pneu : slick GT3 de même catégorie que celui de la GT3 R (manufacturier et dimensions relevés au prompt 05) ; partir de la forme validée de la GT3 R (cibles L1-L7 `validated`) et n'adapter que ce que les dimensions et les charges justifient.
- Pas de modification du solveur dans ce prompt : si une cible bloquante reste hors d'atteinte aux bornes, l'écrire au journal (« Écarts restants et renvois », renvoi 19) et rendre `Fait` si les invariants passent.
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel : mercedes_amg_gt3|banc réel : mercedes_amg_gt3|banc de limite : mercedes_amg_gt3"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles bloquantes E1-E6, L1-L7, D1, D2 dans leur bande ou écart au journal avec mesures aux bornes ; mesures de la GT3 R inchangées (son manifeste n'est pas touché) ; 0 `FAIL`.
