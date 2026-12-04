# Prompt 08 — Matériaux par script et matériau de nuage

Modèle : Sonnet, thinking medium (génération de graphes de matériaux en Python, portage d'un shader).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-nuages.md](contrat-nuages.md).

- Objectif : la chaîne « matériaux générés par script » (sections « Matériaux générés » et « M_RgCloud » du contrat) : `tools/unreal/rg_materials.py`, `tools/unreal/build_materials.py`, `tools/unreal/build-materials.ps1`, `Shaders/RgCloud.ush`, et le matériau `M_RgCloud`. Le composant de nuages est le prompt 09.
- Fichiers de départ :
  - `tools/unreal/import_content.py` (`pipeline_asset` l.~21-25) et `tools/unreal/import-content.ps1` : modèles pour créer un asset et lancer un script Python d'éditeur.
  - `src/clients/RacingGame.Client.Godot/Assembly/SkyShader.gdshader` : `cloud_density` (l.~86-140), constantes `DOME_*` (l.~37-41). Lire ces plages seulement.
  - API : `Engine/Source/Editor/MaterialEditor/Public/MaterialEditingLibrary.h` du moteur (`CreateMaterialExpression`, `ConnectMaterialExpressions`, `ConnectMaterialProperty`, `RecompileMaterial`).
- Sorties d'un matériau de volume : albédo sur la couleur de base, extinction sur la couleur de sous-surface.
- Inclusion `/Project` : la tenter d'abord ; n'ajouter le module `RacingGameShaders` que si la compilation échoue sur l'inclusion.
- Vérification du matériau à l'exécution : faute de composant, ajouter à `build_materials.py` un contrôle qui recharge `M_RgCloud` et liste ses paramètres (`Coverage`, `CloudParams`, `ExtinctionScale`, `Albedo`) dans une ligne `RG_MATERIAL M_RgCloud parametres=…`.
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1` seulement si un module est ajouté.
- Critère de sortie : `./tools/unreal/build-materials.ps1` rend 0, journal avec `RG_MATERIAL M_RgCloud ok` et les quatre paramètres ; relancé une seconde fois, même résultat (le script est idempotent).
- Acquis à proposer : chemin de l'asset, signature de `RgCloudDensity`, mode d'inclusion retenu (`/Project` ou module), noms exacts des nœuds Python utilisés.
