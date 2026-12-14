# Prompt 02 — Prototype hors jeu de la brosse discrétisée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-brosse.md](contrat-brosse.md), [contrat-pression.md](contrat-pression.md), [contrat-reference.md](contrat-reference.md).

- Objectif : écrire `tools/pneu/brosse_discretisee.py` (Python 3, `numpy` autorisé, sans build) qui implémente exactement les étapes 1 à 10 de contrat-brosse et les lois de contrat-pression, pour une roue au glissement imposé (`v_s`, `u_r` et `F_z` donnés). Il sert d'oracle aux scénarios C#. L'ajouter à `tools/README.md`.
- Paramètres par voiture, lus dans `content/vehicles/<id>/vehicle.json` : `physicsModel.front` (raideurs de brosse et de carcasse), `unsprungWheel.tireRateNPerMeter`, rayon de roue, masse et répartition, d'où la charge statique avant ; `F_z` de la roue extérieure = 1,4 × la charge statique avant. Frottement : `μ = 1,6`, `κ = 0,7`, `v_ref = 4 m/s`, à moins que le profil asphalte de `content/surfaces` ne se lise sans ambiguïté.
- Mesures, pour les quatre voitures :
  1. Balayage stationnaire de α de 0 à 15° à 17 m/s. Calculer MzRatio, qui vaut α au pic de `M_b` divisé par α à `F_y` = 98 % du maximum (définition de `FfbTextureReport.TextureReport`), ainsi que l'indicateur R98 (Σ `M_b` avant quand Σ `F_y` = 98 % du max, divisé par le maximum). Comparer `F_y` max et l'angle du pic au modèle actuel (`TangentDynamics.Step` + `BrushTireModel.TrailShape` avec `decayExponent` 2 et `slidingTrailFraction` −0,12), recopié en Python.
  2. Convergence en N (10, 16, 20, 24, 32) : `ElementCount` = plus petit N dont le MzRatio reste à 0,01 de N = 32 ; `OpponentElementCount` = plus petit N dont le MzRatio est à 0,03.
  3. Ondulation : écart type de `M_b` divisé par sa moyenne, pour α = 0,9 α_pic, à 50 m/s et 1 000 Hz, sur 1 s après 1 s d'établissement, en fonction de N et de la vitesse (5, 20, 50, 90 m/s).
  4. Cadences 400, 1 000, 2 000 et 4 000 Hz : écart relatif stationnaire de `F_y` et `M_b` en adhérence et au-delà du pic.
  5. Vitesses 0, 0,5, 5 et 90 m/s, de 0 à 8 000 N : valeurs finies et `|F| ≤ μ F_z`.
  6. Coût : nombre d'opérations par élément et par pas, puis estimation en µs par roue.
- Inscrire `ElementCount`, `OpponentElementCount`, l'ondulation admise (valeur mesurée pour `ElementCount` × 1,5) et la tolérance entre cadences (écart mesuré × 2, au moins 1e-5) dans la section « Réglé par le prototype » de contrat-brosse. Inscrire les résultats et au moins 8 cas de référence dans contrat-reference, section « Prototype », avec 9 chiffres significatifs.
- Porte : si le MzRatio d'une voiture sort de 0,35 à 0,55 pour tout N ≤ 32, rendre `Bloqué (échec : bandes)` sans commit. Chiffrer alors les leviers physiques : carcasse en corde tendue, répartition de pression, raideurs. Ne jamais introduire de paramètre de forme.
- Critère de sortie : script, contrats et index des outils committés (`docs(plan 123): prompt 02, prototype de brosse discrétisée`).
