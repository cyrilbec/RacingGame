# Prompt 08 — GT3 R : ligne droite

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : étapes 1 et 2 de la procédure pour `2024_porsche_992_gt3_r`. Résultat attendu : masse, répartition, accélérations, vitesse de pointe et roue libre dans les cibles E1 à E6. Comportements touchés : toute la dynamique de la voiture de référence (les contrôles de réglage qui la mesurent passeront en `ECART`, c'est prévu).
- Fichiers de départ :
  - `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` : `physics.massComponents`, `aerodynamics`, `engine`, `gearbox`, `differentials`, `tires` (repères de lignes par grep des clés) ; `SPECIFICATIONS.md` du même dossier.
  - `src/RacingGame.Physics.Headless/targets/2024_porsche_992_gt3_r.json` (lecture seule).
  - `docs/vehicle-calibration.md`, étapes 1 à 3 de la « Procédure » (l.41-59).
- À faire :
  1. Mesure de départ (`--calibrate`), relevé des cibles E.
  2. Étape 1 : masses par composants selon la convention de masse (véhicule vide, pilote 80 kg, demi-plein), répartition et hauteur du centre de gravité sourcées.
  3. Étape 2 : courbe de couple sous BoP, rapports, rendement ; séparer puissance et traînée par le 100-200 puis la roue libre ; raideur longitudinale du pneu si le moteur atteint le rupteur avec plusieurs pourcents de glissement.
  4. `SPECIFICATIONS.md` : chaque valeur modifiée, avec sa source ou son calcul.
- Ne pas modifier `targets/*.json` ni les contrôles `Run`. Le solveur ne se modifie que dans les conditions du contrat (« Droit de modifier le solveur »).
- Scénarios d'itération : `RG_ONLY="calibrage réel : 2024_porsche_992_gt3_r|banc réel : 2024_porsche_992_gt3_r"` ; fin de prompt : headless complet (`AGENTS.md`), dans les conditions de « Fin de chaque prompt de calibrage ».
- Critère de sortie : cibles bloquantes E1-E6 dans leur bande, ou écart restant au journal avec les deux mesures aux bornes ; 0 `FAIL`.
