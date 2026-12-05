# Chantier « unreal-sols-vegetation » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 4), écrit le 2026-12-04 avec les plans 49 à 55, sans nouveau cadrage (rendu d'abord, texte seul). Reprend l'humidité du bord de piste, exclue du plan 49.

## Fiche de cadrage

- **Symptôme** : le décor Unreal garde les matériaux importés : sols plats, sans couches de terre, d'herbe et de gravier mélangées, sans humidité sous la pluie ; pas d'herbe en relief ; Sebring sans ses 3 099 arbres.
- **Réussi si** : planches Imola et Sebring, états `sec` et `pluie` : sols à couches, herbe en brins près de la caméra, arbres de Sebring placés comme dans Godot, sols plus sombres et plus brillants sous la pluie. Essai en jeu : Sebring, tour complet, sans arbre qui saute (LOD) ni herbe qui clignote.
- **Priorité** : rendu d'abord.
- **Hors périmètre** : nouvelles essences d'arbres, Imola sans `vegetation.json` (aucune donnée d'arbres : rien à placer), PCG.

## Faits établis (2026-12-04)

- Godot : sols `Track/AcMultilayer.gdshader` (masque RGBA, quatre couches `layer_r/g/b/a`, `layer_tile`, `WetGround.gdshaderinc`, `rg_offroad_wetness`) ; autres shaders `TerrainSurface`, `SoilGround`, `GrassGround`, `RoadSurface`, `Foliage` ; matériaux par spéciale `StageMaterials*.cs`. Humidité : `WetGround.gdshaderinc` l.3-6 (luma × (1 + 0,25·w) puis × (1 − 0,5·w)) ; `AcMultilayer` l.111 (rugosité × (1 − 0,4·w)).
- Herbe Godot : `GrassBlades.cs` (pavés de 6 m, rayon 45 m, brins sur `GrassBlades.gdshader`).
- Arbres Godot : `VegetationField.cs` (lit `vegetation.json`, par essence, variante et niveau, LOD0 à LOD2 + imposteur ; déplacement 4 m, mise à jour 0,1 s, fondu 0,3 s). Données : `content/stages/sebring/vegetation.json` (schemaVersion 1, `trees[]` : species, variant 0-2, x/y/z, yawDeg, heightM, rMaxM ; 3 099 arbres ; format dans `content/stages/README.md`). Modèles produits par `tools/content/blender/vegetation/` (build.py, palm.py, impostor.py).
- Sebring : `materials.json`, `materials/`, `materials_look.json`, `road_materials.json`, `terrain.bin`. Imola : `materials_look.json`, `road_materials.json`, `terrain.bin`, pas de `vegetation.json` ni de `materials.json`.
- Import Unreal : matériaux du décor en instances Interchange (`import_content.py` l.28-45), aucun traitement de sol ni de végétation.
- `look.off_road_wetness` est valide dans l'API C (plan 46).

## Options

| Option | Verdict |
|---|---|
| **Maîtres de sol générés, re-parentage à l'import ; arbres Nanite placés par instances depuis `vegetation.json` ; herbe en instances autour de la caméra** | Retenue : parité avec Godot et Nanite pour les arbres (pas d'imposteurs nécessaires) |
| PCG | Écartée : graphes non éditables en texte de façon fiable |
| Paysage (Landscape) | Écartée : le terrain vient du glTF de la spéciale |

## Pré-mortem

- Feuillage Nanite masqué trop coûteux → mesure de `gpu_ms` au prompt 05, repli LOD classique avec imposteurs de Godot.
- Arbres mal placés (repère) → conversion glTF → Unreal connue (plan 46 : 100·(−z, x, y)), contrôle sur planche aérienne.
- Herbe qui scintille (TSR) → densité et taille réglables, essai en jeu.
- Re-parentage qui perd les masques → copie des textures par nom, journal des manques (même règle que le plan 50).
