# Prompt 10 — Protocole de calibrage documenté

Modèle : Haiku, thinking medium

- Objectif et périmètre : faire de `docs/vehicle-calibration.md` le protocole de référence pour toute voiture future, sec et mouillé. Documentation seulement.
- Fichiers à modifier :
  - `docs/vehicle-calibration.md` : tableau « Outils », ajouter `--calibrate-real <véhicule>` (rôle, durée relevée dans les Acquis du prompt 03) ; « Procédure », ajouter après l'étape 6 : « 7. Équilibre et transitoire » (ISO 4138 à rayon et à vitesse constants, échelon ISO 7401, leviers D6 à D10 de `docs/plans/20-calibrage-physique/contrat-calage.md` recopiés en prose), « 8. Mouillé par hauteur d'eau » (hauteurs H1 à H4, ratios, effet de la vitesse, règle « même classe de pneu, mêmes multiplicateurs ») ; renuméroter « Validation sur circuit » en 9 ; « Principes » : une puce « Bandes sourcées : `docs/calibration-references.md`, contrôlées par le scénario `calibrage réel` ». Remplacer la section « Cibles du pneu pluie » par un renvoi aux bandes W, en gardant les cibles thermiques et d'aquaplanage qui n'y sont pas.
  - `src/RacingGame.Physics.Headless/README.md` : section « Calibration sur circuit » (~l.323, titre par grep), ajouter les scénarios `banc réel` et `calibrage réel` (une ligne chacun).
  - Section « Exemple : Porsche » : nouveau sous-titre daté avec les valeurs finales de `docs/plans/20-calibrage-physique/mesures-finales.md` (5 lignes au plus).
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py`.
- Critère de sortie : un lecteur peut calibrer une 3e voiture avec ce seul document et `docs/calibration-references.md` ; Acquis : sections ajoutées.
