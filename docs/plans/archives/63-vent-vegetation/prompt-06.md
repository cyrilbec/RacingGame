# Prompt 06 — Interrupteurs d'effets : client Godot

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-effets.md](contrat-effets.md).

- Objectif : `RenderQualitySettings.Has` lit le masque (et `--fx-off`), planchers, SSAO/SSIL/SSR branchés sur leurs bits ; `RenderFeature.FoliageWind` remplacé par les cinq effets de vent (jusqu'au prompt 07, `WindTrees` pilote l'ancien balancement).
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs` (tout), et les appelants de `Has(` : `WeatherLook.cs`, `WorldEnvironmentBuilder.cs`, `Gameplay/Post/PostChain.cs`, `RacingGameRoot.cs`, `Track/StageCatalog.cs`, `Track/StageMaterials*.cs`, `Track/VegetationField.cs`.
- Contrôles : build ; scripts `tools/godot/verify_*.gd` qui dépendent d'un préréglage. Un contrôle qui supposait un effet coupé par le préréglage passe `--fx-off`, sans changer de seuil.
- README du client : tableau des préréglages mis à jour.
- Critère de sortie : lancement en Bas et en Haut sans erreur ; compte rendu : signaler que SDFGI et familles de surfaces sont désormais actifs en Haut.
