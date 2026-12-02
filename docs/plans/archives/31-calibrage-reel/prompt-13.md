# Prompt 13 — AMG : châssis

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 5 à 8 pour `mercedes_amg_gt3`. Résultat attendu : D3-D10, L8-L12, A1-A4 dans leurs bandes, tour lancé bouclé à Imola. Comportements touchés : équilibre, freinage et aides de la Mercedes.
- Fichiers de départ :
  - `src/RacingGame.Client/vehicles/mercedes_amg_gt3/vehicle.json` (`physics.suspension`, `differentials`, `steering`, `massComponents`, `frontBrakeTorqueNm`, `rearBrakeTorqueNm`, `driverAids`) et `SPECIFICATIONS.md`.
  - Journal : retouches du prompt 10 et suites de l'essai en jeu du prompt 11 (même démarche, valeurs propres à la voiture).
  - `docs/vehicle-calibration.md`, étapes 5 à 7 (l.67-85) et « Diagnostiquer un échec du pilote » (l.87-99).
- À faire :
  1. Étape 5 : D6-D10 puis L8-L12. Caractère réel à retrouver : moteur avant, voiture réputée stable et sous-vireuse en virage lent, bonne motricité ; le traduire en chiffres par les cibles, pas par impression. `CAL_BALANCE=1` à R80, R160, R300.
  2. Étape 6 : répartition de freinage par la formule des charges dynamiques, avec la répartition des masses et la hauteur du centre de gravité de la Mercedes ; D3-D5 ; `CAL_TRAIL=1` puis `CAL_TRAIL_CLOSED=1`.
  3. Étape 7 : ABS et antipatinage réels ; A1-A4.
  4. Étape 8 : QSS (`LAP_QSS_ONLY=1`) comparé aux groupes `qss` et `track` ; puis tour complet du pilote, `_scales.txt` supprimé avant.
- Pas de modification du solveur dans ce prompt (même règle qu'au prompt 12).
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel : mercedes_amg_gt3|banc réel : mercedes_amg_gt3|banc de limite : mercedes_amg_gt3"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles bloquantes des groupes `dry`, `limit`, `aids` dans leur bande ou écart au journal ; tour lancé bouclé sans sortie ni tête-à-queue ; cibles des étapes 1 à 4 toujours tenues ; 0 `FAIL`.
