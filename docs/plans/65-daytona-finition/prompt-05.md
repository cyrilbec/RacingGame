# Prompt 05 — Vibreurs à dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : dents à l'image et à la physique sur les vibreurs de Daytona (`road_dayt_rumblegroove_001`, `rumbgroovelong_001`, `rumble_square_001`, `rumbconcrete_001`, nœuds `1KERB_beton`), banking de 31° compris.
- Fichiers de départ : `build_kerbs.py` (`tooth_mask`, filtre `material`), `lots/road_atlanta.json` (modèle), `KerbTeethScenarios.cs` (scénario Road Atlanta), `Program.cs`, `test_build_kerbs.py`.
- `kerbs.material` accepte déjà une liste (plan 62) ; sans changement de code, mêmes octets pour les autres circuits.
- Créer `lots/daytona.json` (stations 0 à 5729, `pitchMeters` 0.30, `heightMeters` 0.006, `axis: "component"`) et la clé `trackside` de la recette. `teethV` : bande peinte en dents lue sur les textures de vibreur, sinon `null`. Bosses déjà en 3D exclues. Générer `kerbs.json`. Lire les repères sur `artifacts/road-uv/daytona/road_frames.json`.
- Bandes non identifiables : `Bloqué (échec : relevé des bandes)` avec l'inventaire des composantes.
- Relevé : écart GLB / contact p95 ≤ 15 mm ; coude < 3° ; surface couverte entre 80 % et 110 % de la surface identifiée ; compte rendu séparé des bandes en dévers > 10°.
- Scénario `dents : daytona` sur le modèle du scénario Road Atlanta. La ligne `stage:daytona` du scénario `json` est recalée au prompt 12. Aucun seuil existant modifié.
- Contrôles : tests Python ; `RG_ONLY=dents :`.
- Critère de sortie : bandes, stations, longueur, surface dans « Acquis ».
