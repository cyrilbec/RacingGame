# Prompt 10 — Unreal : ciel de nuit, lune et étoiles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-nuit.md](contrat-vue-nuit.md), [contrat-ciel-contenu.md](contrat-ciel-contenu.md).

- Objectif : dans `Source/RacingGame/RacingSky.cpp` (client Unreal) : lune en seconde lumière directionnelle d'atmosphère (indice 1, éclairement = 100 000 lx × `MoonIlluminanceRel`, couleur `MoonColor`) ; dôme d'étoiles (matériau ciel non éclairé, texture `stars_equatorial` tournée par `CelestialRotation`, × `StarVisibility`, derrière les nuages volumétriques) ; disque lunaire éclairé par `SunDirection` ; exposition auto d'après `ExposureOffsetEv` (prompt 08 du plan 87, plancher relevé).
- Matériaux : créés par un script de `tools/unreal/` (sur le modèle de `rg_materials.py`), jamais à la main ; textures importées par `import_content.py`.
- Mode 0 : rien ne change.
- Scénarios : aucun ; compilation Unreal et `./tools/unreal/prepare.ps1`.
- Critère de sortie : compilation verte, `prepare.ps1` sans absent ni périmé.
