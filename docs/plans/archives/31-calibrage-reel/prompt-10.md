# Prompt 10 — GT3 R : châssis

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 5 à 8 pour `2024_porsche_992_gt3_r`. Résultat attendu : sous-virage de limite modéré, réponse transitoire rapide et amortie, décrochage progressif et rattrapable (D6-D10, L8-L12), freinage (D3-D5), aides (A1-A4), puis recoupement à Imola. Comportements touchés : équilibre, freinage, ABS et antipatinage de la voiture de référence.
- Fichiers de départ :
  - `vehicle.json` de la voiture : `physics.suspension`, `differentials`, `steering`, `massComponents` (inerties), `frontBrakeTorqueNm`, `rearBrakeTorqueNm`, `driverAids`.
  - `src/RacingGame.Physics.Headless/HandlingBench.cs` (`UndersteerConstantRadius` l.22, `UndersteerConstantSpeed` l.49, `StepSteer` l.70, `VehicleLimit`), `CalibrationScenarios.cs` (`ReportBalance` l.357, `TrailBrake` l.450, `VerifyDriverAids` l.584) : lecture, pour interpréter les mesures.
  - `docs/vehicle-calibration.md`, étapes 5 à 7 (l.67-85) et « Diagnostiquer un échec du pilote » (l.87-99).
- À faire :
  1. Étape 5 : raideurs, barres antiroulis, amortisseurs, géométrie et différentiel dans les plages d'une GT3 R réelle (documents de réglage du constructeur trouvés au prompt 04, sinon plage justifiée) ; viser D6-D10, puis L8-L12. `CAL_BALANCE=1` à R80, R160, R300 : l'avant dérive plus que l'arrière à la limite, sans pic arrière de plusieurs dizaines de degrés.
  2. Étape 6 : couples de frein par roue et répartition selon la formule des charges dynamiques de la procédure ; D3-D5 ; `CAL_TRAIL=1` puis `CAL_TRAIL_CLOSED=1`.
  3. Étape 7 : ABS et antipatinage tels que montés sur la voiture réelle ; A1-A4.
  4. Étape 8 : `--lap` avec `LAP_QSS_ONLY=1`. Comparer le QSS et les vitesses par virage aux groupes `qss` et `track`. Hors bande alors que les essais isolés sont tenus : ligne au journal, renvoi au prompt 16 ; ne pas toucher la voiture.
  5. Tour complet du pilote (`--lap` sans `LAP_QSS_ONLY`, fichier `_scales.txt` supprimé avant) : la voiture boucle un tour lancé sans sortie ni tête-à-queue.
- L8 et L9 hors bande alors que L3 et L4 sont tenues : chercher du côté de la chasse mécanique et de la géométrie de direction (`steering`, `suspension`), pas du pneu.
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel : 2024_porsche_992_gt3_r|banc réel : 2024_porsche_992_gt3_r|banc de limite : 2024_porsche_992_gt3_r"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles bloquantes des groupes `dry` et `aids` dans leur bande ; L8-L12 dans leur bande ou écart au journal ; tour lancé bouclé ; cibles des étapes 1 à 4 remesurées et toujours tenues ; 0 `FAIL`.
