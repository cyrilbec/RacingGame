# Prompt 04 — Convertisseur des données physiques AC

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-repere.md](contrat-repere.md), [contrat-physique.md](contrat-physique.md).

- Objectif : `tools/assetto_corsa/ac_car_data.py`, réutilisable pour tout mod AC dont `data/` est en clair, qui écrit le fragment `physics` et `aeroTargets` de la Cup et le rapport du contrat.
- Fichiers de départ : `ac_cars/bny_porsche_992_gt3_cup/data/` (`car.ini`, `engine.ini`, `power.lut`, `drivetrain.ini`, `brakes.ini`, `suspensions.ini`, `tyres.ini`, `aero.ini` et ses `.lut`, `electronics.ini`) ; `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` (clés et valeurs de repli) ; `vehicles/README.md` (grep `massComponents` pour l'origine du repère physique).
- Valeurs **réel** du contrat : dictionnaire `REAL_OVERRIDES` passé en option (`--overrides <json>`, fichier `tools/assetto_corsa/overrides/porsche_992_gt3_cup.json`), pour que l'outil reste générique ; le rapport marque ces lignes `réel` avec la valeur du mod à côté.
- Python stdlib seul, lancé avec `-I`. Le chemin de la GT3 R de référence est un argument (`--reference`).
- Tests d'abord : `tools/assetto_corsa/test_ac_car_data.py` (`unittest`) avec les cas chiffrés des deux contrats (CG 1,4656/0,9934, h 0,4135, inertie 430,5/1 487,9/1 664,3, pic de couple 470 à 6 250, angle 0,2844, freins 2 432/1 368, réduction 3,7375, cylindrée 3,996, absence de `driverAids`, `upperInner` y ≈ 0,489, signe de `DRIVEREYES` et du réservoir), à 1e-3 près. Ne pas changer ces valeurs ; une valeur fausse selon toi = `Bloqué (échec : …)`.
- Sortie : `artifacts/porsche-992-cup/physics-fragment.json` (hors git) ; le rapport est collé, réduit aux lignes `repli` et `sans équivalent`, dans « Acquis » proposé (3 lignes au plus) et en entier dans le compte rendu.
- Scénarios d'itération : aucun (Python seul : `python -I -m unittest tools/assetto_corsa/test_ac_car_data.py`) ; fin de prompt : headless complet.
- Critère de sortie : tests verts ; fragment produit ; ressorts marqués `repli` si hors plage, valeurs de repli calculées.
