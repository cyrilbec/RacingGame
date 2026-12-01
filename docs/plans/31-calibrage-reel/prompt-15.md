# Prompt 15 — Cup : châssis

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 5 à 8 pour `porsche_992_gt3_cup`. Résultat attendu : D3-D10, L8-L12, A1-A4 dans leurs bandes, tour lancé bouclé à Imola. Comportements touchés : équilibre, freinage et aides de la Cup.
- Fichiers de départ :
  - `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/vehicle.json` : `physics.steering` (l.~107), `frontBrakeTorqueNm` et `rearBrakeTorqueNm` (l.~437), `differentials` (l.~1447), `suspension` (l.~1455), `massComponents` (l.~55), `driverAids` ; `SPECIFICATIONS.md`.
  - Journal : retouches des prompts 10, 11 et 13.
  - `docs/vehicle-calibration.md`, étapes 5 à 7 (l.67-85) et « Diagnostiquer un échec du pilote » (l.87-99).
- À faire :
  1. Étape 5 : D6-D10 puis L8-L12. Caractère réel à retrouver : moteur arrière, avant léger en entrée, forte motricité, arrière qui pivote au lever de pied ; peu d'appui, donc limite plus basse et plus mobile qu'une GT3. `CAL_BALANCE=1` à R80, R160, R300.
  2. Étape 6 : répartition de freinage par la formule des charges dynamiques ; D3-D5 ; `CAL_TRAIL=1` puis `CAL_TRAIL_CLOSED=1`.
  3. Étape 7 : monter dans `driverAids` ce que la voiture réelle possède, d'après la section des aides de `SPECIFICATIONS.md` écrite au prompt 05. Une aide absente de la voiture réelle est retirée du manifeste ; les cibles A correspondantes ne s'appliquent pas (le noter au journal).
  4. L12 si la voiture n'a pas d'antipatinage : la dérive peut dépasser la bande ; ce n'est une anomalie que si le conducteur correcteur ne rattrape pas la voiture. Écart éventuel au journal, renvoi 19.
  5. Étape 8 : QSS (`LAP_QSS_ONLY=1`) comparé aux groupes `qss` et `track` ; puis tour complet du pilote, `_scales.txt` supprimé avant.
- Pas de modification du solveur dans ce prompt (même règle qu'au prompt 12).
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel : porsche_992_gt3_cup|banc réel : porsche_992_gt3_cup|banc de limite : porsche_992_gt3_cup"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles bloquantes des groupes `dry`, `limit`, `aids` dans leur bande ou écart au journal ; tour lancé bouclé ; cibles des étapes 1 à 4 toujours tenues ; 0 `FAIL`.
