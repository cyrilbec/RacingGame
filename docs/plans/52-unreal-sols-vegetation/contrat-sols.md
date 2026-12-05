# Contrat — sols, herbe, arbres

## Humidité globale

Collection de paramètres `/Game/Generated/Materials/MPC_RgWeather` (générée) : scalaire `OffRoadWetness` = `clamp(look.off_road_wetness, 0, 1)`, écrit à chaque image par `ARacingEnvironment::Tick`. Fonction `MF_RgWetGround(couleur, rugosité, w)` : `luma = dot(couleur, (0,299 ; 0,587 ; 0,114))`, `couleur' = lerp(couleur, couleur · (1 + 0,25·w), …)` exactement comme `WetGround.gdshaderinc` l.3-6, puis `· (1 − 0,5·w)` ; rugosité `· (1 − 0,4·w)` bornée à [0,12 ; 1] (`AcMultilayer.gdshader` l.111). Formules recopiées du fichier Godot, pas réinterprétées.

## Maîtres de sol (`build_materials.py`, `/Game/Generated/Materials/Ground/`)

- `M_RgMultilayer` : portage de `AcMultilayer.gdshader` (masque RGBA, quatre couches et leurs pavages, normales), suivi de `MF_RgWetGround`.
- `M_RgGroundSimple` : couleur, rugosité et normale importées, suivi de `MF_RgWetGround` (tous les autres matériaux de sol).
- Feuillage `M_RgFoliage` : masqué, deux faces, transmission (sous-surface fine de Substrate), vent léger par WPO (amplitude 3 cm, 0,6 Hz), portage de `Foliage.gdshader` pour la couleur.

## Re-parentage à l'import (`import_content.py`)

Classement des matériaux de la spéciale selon les fichiers de `content/stages/<id>/` (`materials.json`, `materials_look.json`, `road_materials.json` ; règles lues dans `StageMaterials.Families.cs`, même classement que Godot) : multicouche → `M_RgMultilayer`, sol → `M_RgGroundSimple`, route → inchangé (calque du plan 49), feuillage → `M_RgFoliage`. Journal `RG_IMPORT sols famille=<f> materiaux=<n> manquants=<liste>`.

## Arbres (`import_content.py` et `ARacingVegetation`)

- Import : modèles d'arbres produits par `tools/content/blender/vegetation/` dans `content/vegetation/<species>/<species>_v<variant>.glb` (essences : `content/vegetation/species.json`), importés en maillages Nanite (LOD0 seul, feuillage masqué), dossier `/Game/Imported/Stages/<id>/Vegetation/`.
- Placement à l'import : un `HierarchicalInstancedStaticMeshComponent` par essence et variante, dans un acteur `RgVegetation` de la carte ; transformée par arbre : position glTF (x, y, z) m → Unreal `100·(−z, x, y)` cm, lacet `yawDeg` (sens à vérifier sur la planche aérienne), échelle `heightM / hauteur du modèle`.
- Journal `RG_IMPORT vegetation arbres=<n> essences=<n>` ; Sebring : `arbres=3099`.

## Herbe (`ARacingGrass`)

Portage de `GrassBlades.cs` et `GrassBlades.gdshader` : pavés de 6 m dans un rayon de 45 m autour de la caméra, brins en instances (`UInstancedStaticMeshComponent`, maillage de brin généré par script), placement et densité selon les règles de Godot (masque d'herbe ou matériau `grass`, lus dans `GrassBlades.cs`), couleur et vent du shader de Godot. Densité par préréglage : Bas 0, Moyen 0,5, Haut 1, Ultra 1,5 × la densité de Godot.
