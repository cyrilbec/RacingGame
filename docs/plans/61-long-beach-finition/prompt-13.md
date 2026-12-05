# Prompt 13 — Marina et fontaine

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : eau de la marina (`water_ocean`, piscines) avec vagues, reflets, profondeur de teinte ; fontaine à jets visibles (particules, brume, bassin) ; bateaux plus lisibles (matériau).
- Clé nouvelle `water` dans `materials_look.json` : `[{"match":regex,"kind":"sea|pool|fountain"}]` ; jets placés par `fountainJets` (positions relevées).
- Créer `Track/UrbanWater.gdshader` ; fichiers de départ : `Track/StageMaterials.cs`, `Vehicle/SoilGrain.gdshader` (exemple de particules).
- Contrôles : `verify_stage_materials.gd` ; vues `marina`, `fontaine`.
- Critère de sortie : planche `lb-p13` ; `gpu_ms` dans « Acquis ».
