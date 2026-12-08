# Prompt 07 — Unreal : lumière à travers les feuilles

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : `UnrealLeafTransmission` : les feuilles laissent passer la lumière du soleil (contre-jour), réglable.
- Matériau : dans le maître des feuilles (`tools/unreal/rg_ground_materials.py`, autour de `wind_offset` ~623, ou celui que `tools/unreal/rg_vegetation_import.py` `configure_mesh` ~106 affecte aux feuilles), slab Substrate à deux faces de type feuillage : couleur de transmission = couleur de base × (1.2, 1.35, 0.8) bornée à 1, épaisseur 0.5 mm, poids multiplié par le scalaire `LeafTransmission` de la collection `/Game/Generated/Materials/MPC_RgVegetation` (nouvelle, défaut 1). Modèle à suivre : `slab` et `clear_coat` de `tools/unreal/rg_car_materials.py` (~189-240).
- Client : nouveau `RacingVegetationLook.h`/`.cpp` (`ApplyVegetationLook(int32 Setting, int32 Value, UWorld*)` : écrit `LeafTransmission` dans l'instance de la collection) ; `RacingRenderSettings.cpp` (`case` d'une ligne) ; `Tests/RenderVegetationTest.cpp` (`RacingGame.Render.Vegetation` : valeur relue pour 0 et 1).
- La collection `MPC_RgVegetation` est partagée avec le prompt 08 (`GrassVariation`) : la créer avec ses deux scalaires (`LeafTransmission` 1, `GrassVariation` 1) dans `tools/unreal/rg_materials.py` ; le prompt 08 ne la recrée pas.
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` ; `build-materials.ps1`, `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles verts ; aucune erreur de compilation de matériau ; réglage absent des manques du garde-fou.
