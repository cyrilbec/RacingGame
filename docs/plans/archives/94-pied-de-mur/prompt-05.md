# Prompt 05 — Unreal : afficher les bandes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-format.md](contrat-format.md), [contrat-aspect.md](contrat-aspect.md).

- Objectif et périmètre : types 6 et 7 dans Unreal.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRibbons.{h,cpp}` (`AddRibbon` ~28, garde `Kind > 5`, `AppendRibbon`) et `Tests/RibbonsTest.cpp` ; `tools/unreal/rg_trackside_import.py` (`place_ribbons` ~68, même garde) ; `tools/unreal/rg_ribbon_materials.py`.
- Ajouter une fonction d'ajout à plusieurs lignes ; points convertis comme ceux des rubans existants ; les deux types dans `M_RgRibbon` (le Z monde sert à q sur le mur).
- Vérifier que `tools/unreal/prepare.ps1` voit la spéciale comme périmée quand `wallfoot.json` change ; sinon, l'ajouter à ce qu'il compare.
- Scénarios d'itération : aucun `RG_ONLY` ; `tools/unreal/build.ps1`, test d'automatisation des rubans (cas à 4 lignes), import de Sebring (journal `RG_IMPORT rubans`). Unreal absent : le signaler.
- Critère de sortie : build et test verts, types 6 et 7 comptés à l'import.
