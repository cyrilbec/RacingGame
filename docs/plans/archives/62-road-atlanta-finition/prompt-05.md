# Prompt 05 — Vibreurs à dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : dents à l'image et à la physique sur les vibreurs `RATL_KERB` et `RATL_KERB2`.
- Fichiers de départ : `build_kerbs.py` (`tooth_mask` ~34, filtre `material` ~327), `lots/long_beach.json`, `KerbTeethScenarios.cs` (`LongBeach` ~53), `Program.cs` (~299), `test_build_kerbs.py`.
- `kerbs.material` accepte une chaîne ou une liste ; avec une chaîne, mêmes octets (Long Beach rejoué vers le scratchpad avec `--out`, comparé).
- Créer `lots/road_atlanta.json` (stations 0 à 4086, `pitchMeters` 0.30, `heightMeters` 0.006, `axis: "component"`) et la clé `trackside` de la recette. `teethV` : bande peinte en dents lue sur les textures de vibreur, sinon `null`. Bosses déjà en 3D exclues. Générer `kerbs.json`.
- Bandes non identifiables : `Bloqué (échec : relevé des bandes)` avec l'inventaire des composantes.
- Relevé : écart GLB / contact p95 ≤ 15 mm ; coude < 3° ; surface couverte entre 80 % et 110 % de la surface identifiée.
- Scénario `dents : road atlanta` sur le modèle de « dents : long beach ». La ligne `stage:road_atlanta` du scénario `json` est recalée au prompt 12. Aucun seuil existant modifié.
- Contrôles : tests Python ; `RG_ONLY=dents :`.
- Critère de sortie : bandes, stations, longueur, surface dans « Acquis ».
