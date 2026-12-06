# Prompt 05 — Vibreurs à dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : dents à l'image et à la physique sur les vibreurs d'Imola (`curbs.001`, `curb_green.001`, bandes de `groove.001` si ce sont des vibreurs ; rôles confirmés au prompt 01). Circuit sans dévers.
- Fichiers de départ : `build_kerbs.py` (`tooth_mask`, filtre `material`), `lots/daytona.json` et `lots/road_atlanta.json` (modèles), `KerbTeethScenarios.cs` (scénarios Road Atlanta et Daytona), `Program.cs`, `test_build_kerbs.py`.
- `kerbs.material` accepte une liste ; sans changement de code, mêmes octets pour les autres circuits.
- Compléter `lots/imola_2024.json` (créé au prompt 01 ; stations 0 à 4940, `pitchMeters` 0.30, `heightMeters` 0.006, `axis: "component"`) et la liaison de chaîne notée au prompt 01. `teethV` : bande peinte en dents lue sur les textures de vibreur, sinon `null`. Bosses déjà en 3D exclues. Générer `kerbs.json`. Lire les repères sur `artifacts/road-uv/imola_2024/road_frames.json`.
- Bandes non identifiables : `Bloqué (échec : relevé des bandes)` avec l'inventaire des composantes.
- Relevé : écart GLB / contact p95 ≤ 15 mm ; coude < 3° ; surface couverte entre 80 % et 110 % de la surface identifiée.
- Scénario `dents : imola` sur le modèle des scénarios existants. Aucun seuil existant modifié ni scénario des autres circuits.
- Contrôles : tests Python ; `RG_ONLY=dents :`.
- Critère de sortie : bandes, stations, longueur, surface dans « Acquis ».
