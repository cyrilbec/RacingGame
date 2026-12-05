# Prompt 13 — Marina et fontaine

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : eau de la marina (`water_ocean`, piscines) avec vagues, reflets, profondeur de teinte ; fontaine à jets visibles (particules, brume, bassin) ; bateaux plus lisibles (matériau).
- Clé nouvelle `water` dans `materials_look.json` : `[{"match":regex,"kind":"sea|pool|fountain"}]` ; jets placés par `fountainJets` (positions tirées de l'inventaire). Données en fragment.
- Créer `Track/UrbanWater.gdshader` ; fichiers de départ : `Track/StageMaterials.cs`, `Vehicle/SoilGrain.gdshader` (exemple de particules).
- Critère de sortie : clés et classes dans « Acquis ».
