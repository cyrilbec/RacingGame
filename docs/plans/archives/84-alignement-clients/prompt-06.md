# Prompt 06 — Personnages et drapeaux : règle dans le cœur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-bord-de-piste.md](contrat-bord-de-piste.md).

- Objectif : appliquer le contrat de bout en bout (contrat d'hôte, `assets.json`, Frontend, JSON natif, Godot, import Unreal) pour que le vocabulaire fermé reste valide.
- Fichiers de départ : `src/RacingGame.Host.Contract/StageLook.cs` ~19, `SceneInfo.cs` ~50-57, `SceneConstants.cs` ; `src/RacingGame.Frontend/Scene/Placement.cs` ~157-176 ; `src/RacingGame.Host/SessionInfoBuilder.cs` ~101, ~140 ; `src/RacingGame.Host.Native/SceneDescriptionJson.cs` ~19-169 ; `content/trackside/assets.json` (~105-146 pour `person_*`, plus `flag_pole`) ; Godot `Track/TracksideSway.cs`, `Track/TracksideFlag.cs`, `Track/TracksideField.cs` ~286-290 ; Unreal `tools/unreal/rg_look_import.py` (`wind_sway` ~245, `HANDLERS` ~313-331), `rg_trackside_import.py`, `rg_effects_materials.py` (création de matériaux).
- Après le changement du contrat : `HeaderGenerator --write` (régénère `rg_vocab.py` et les en-têtes).
- Comportement attendu : rendu identique dans Godot ; les personnages se balancent dans Unreal ; aucune chaîne `person_` ni `flag_pole` dans le code des clients.
- Scénarios d'itération : `RG_ONLY=vocabulaire|frontière : client Godot sans fichier de contenu|frontière : client Unreal|contrat d'hôte|natif`.
- Critère de sortie : les scénarios passent ; `./tools/unreal/check-boundary.ps1` réussit. Essai en jeu à lister : personnages et drapeaux de bord de piste dans les deux moteurs.
