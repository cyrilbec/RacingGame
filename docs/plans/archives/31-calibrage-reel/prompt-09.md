# Prompt 09 — GT3 R : pneu sec

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-limite.md](contrat-limite.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 3 et 4 pour `2024_porsche_992_gt3_r`. Résultat attendu : courbes du slick à plateau après le pic, couple d'auto-alignement qui culmine avant le pic de grip (L1-L7), puis grip mécanique et appui dans D1 et D2. Comportements touchés : adhérence, décrochage et couple au volant de la voiture de référence.
- Fichiers de départ :
  - `vehicle.json` de la voiture : `physics.tires` (`lateralGrip`, `longitudinalGrip`, `compounds`, `frontModel`, `rearModel`), `physics.aerodynamics`.
  - `tools/tire_sheet.py`, `tools/tire_sheets/*.json`, `tools/README.md` (section de l'outil) : le fragment pneu du manifeste se génère, il ne s'édite pas à la main.
  - `src/RacingGame.Physics/BrushTireModel.cs` (`Evaluate` l.27, `TrailShape` l.56), `BrushTireForceModel.cs`, `TireCarcass.cs` ; `docs/tire-model.md` (« Modèle d'efforts à brosses » l.27, « Composés » l.71, « Carcasse » l.92).
  - `src/RacingGame.Client/surfaces/surfaces.json` : profil `TarmacDry` (lecture ; l'adhérence de l'asphalte ne sert pas à régler une voiture).
- À faire :
  1. `--limit` : relever L1-L7 par essieu et la courbe de sortie.
  2. Étape 3 : régler la forme (raideur de dérive, rapport frottement glissant / adhérent, longueur de contact, exposant de chasse, sensibilité à la charge) dans les plages réelles d'un slick GT, jusqu'aux bandes L1-L7. Ces cibles sont `estimate` : elles guident ce prompt par exception (décision du plan), l'essai en jeu du prompt 11 tranche.
  3. Si le modèle à brosses ne peut pas produire la forme visée (preuve aux bornes) : étendre le modèle selon « Droit de modifier le solveur » (par exemple frottement dépendant de la vitesse de glissement, distribution de pression non uniforme : lois de Pacejka, Tire and Vehicle Dynamics, chap. 3, à citer). Contrôle invariant de la loi sur pneu synthétique.
  4. Étape 4 : cercle de 40 m (grip, sensibilité à la charge, `nominalLoadNewtons`), puis cercle de 160 m (appui, balance aéro).
  5. Remesurer E1-E5 : ils ne doivent pas avoir bougé hors bande.
- Signes : Mz ramène la roue ; un Mz qui change de signe au-delà du pic est admis (chasse négative), une discontinuité de Fy ne l'est pas (contrôle invariant : Fy(α) continue, variation inférieure à 2 % de Fy_pic par pas de 0,25°).
- Ne pas modifier `targets/*.json` ni les contrôles `Run` existants.
- Scénarios d'itération : `RG_ONLY="banc de limite : 2024_porsche_992_gt3_r|calibrage réel : 2024_porsche_992_gt3_r|banc réel : 2024_porsche_992_gt3_r"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : L1-L7 dans leur bande pour les deux essieux, D1 et D2 dans leur bande si bloquantes, E1-E5 toujours tenues ; 0 `FAIL` ; tout changement du solveur consigné au journal.
