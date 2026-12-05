# Prompt 06 — Gomme et eau : portage des formules et décalques

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-route.md](contrat-route.md), [contrat-calque.md](contrat-calque.md) (matériaux).

- Objectif et périmètre : `Shaders/RgRoad.ush` (portage de `RoadState.gdshaderinc` l.15-124, sans les anneaux) ; `M_RgRoadColor`, `M_RgRoadSurface`, `M_RgRoadNormal` (opacité 0) générés par `build_materials.py`, dans la forme retenue au prompt 04 ; fonctions miroirs `RacingRoad::ComposeColor/ComposeSurface` et test `RacingGame.Road.Composite`. Les trois sections passent sur leurs matériaux ; `M_RgRoadDebug` ne sert plus qu'avec `-rgroaddebug=1`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/RoadState.gdshaderinc` (référence, l.15-124), `src/clients/RacingGame.Client.Unreal/Shaders/RgHeatHaze.ush` (modèle), `tools/unreal/build_materials.py`, `RacingRoadSurface.cpp`.
- Ne pas modifier les valeurs du test `RacingGame.Road.Composite` écrites d'après le contrat ; une valeur fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `build.ps1`, `test.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p06 -State route`.
- Critère de sortie : tests verts ; contrôle à l'œil : `gomme`, trajectoire plus sombre visible sur `depart` et `vibreur` ; `humide`, route assombrie ; `mouille`, eau stagnante sombre et brillante. `stats.txt` : `noir` et `brule` dans les seuils du plan 46.
