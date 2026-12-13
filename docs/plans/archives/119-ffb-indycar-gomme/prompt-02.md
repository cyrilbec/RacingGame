# Prompt 02 — Option A : paramètres de direction et de chasse sourcés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure-texture.md](contrat-mesure-texture.md).

- Objectif et périmètre : pour chacune des quatre voitures, sourcer et corriger seulement ce qui sort des critères A du contrat (valeurs de départ : « Acquis » du prompt 01).
  1. `physics.steering.system` (inertie, frottement, amortissement) : l'IndyCar porte une copie des valeurs de la Porsche. Chercher (recherche web `standard`) si chaque voiture a une assistance de direction et des valeurs publiées ; à défaut, estimation justifiée (rapport, masse de roue, chasse), marquée « estimation ». Garde : `Lache*` < 0,03 rad.
  2. Forme de la chasse pneumatique (`pneumaticTrail.decayExponent`, `slidingTrailFraction` des composés `tires.compounds`) : ne changer que si `R98` ou `MzRatio` sort de sa bande, dans les plages des sources de `docs/force-feedback.md` (« Courbe de référence Mz(α) »). Ces deux clés ne se tirent d'aucune donnée publique : une valeur changée est marquée « calé sur la bande de référence, provisoire » dans `SPECIFICATIONS.md`, jamais « sourcé » (un Mz calculé depuis l'état de la brosse les remplacera, hors de ce plan).
  3. Chasse mécanique (`KinematicPose.MechanicalTrailMeters`, rotules de `suspension.front.kinematics`) : comparer aux sources publiques ; **ne pas déplacer les rotules**. Un écart au-delà de l'incertitude de `SPECIFICATIONS.md` se signale dans le compte rendu.
- Fichiers de départ : `content/vehicles/<id>/vehicle.json` et `content/vehicles/<id>/SPECIFICATIONS.md` des quatre voitures ; `src/RacingGame.Physics.Headless/FfbTextureReport.cs` (rapport, lecture seule).
- Chaque valeur changée a sa source ou la mention « estimation » dans `SPECIFICATIONS.md` de la voiture ; forme de chasse : mention « calé sur la bande de référence, provisoire » (point 2).
- Un changement de chasse modifie le solveur : régénérer les empreintes (`--update-fingerprints`, une fois, en le signalant) et lancer `--calibrate <id>` pour la voiture touchée : aucun nouvel `ECART`, sinon `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="texture FFB|parc : "` ; fin de prompt : headless complet.
- Critère de sortie : critères A tenus pour chaque voiture, ou raison sourcée de l'écart ; rapport relancé.
- Acquis à proposer : valeurs changées (voiture, clé, ancienne → nouvelle), nouvelles valeurs du rapport par voiture, écarts de chasse mécanique signalés.
