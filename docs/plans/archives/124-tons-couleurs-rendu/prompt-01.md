# Prompt 01 — Frontière : trois contrôles réparés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : faire repasser « frontière : formules en double », « client Unreal sans règle » et « constantes de présentation » par les trois réparations du contrat. Rien de visible à l'écran ; aucune tolérance élargie, aucune dérogation ajoutée.
- Fichiers de départ : `src/RacingGame.Host.Contract/SceneConstants.cs` (`PresentationConstants`) ; `src/RacingGame.Host.Native/include/rg_host.h` (miroirs des constantes) ; `tools/unreal/rg_constants.py` ; `src/clients/RacingGame.Client.Godot/Track/TracksideFlag.cs` ; `tools/unreal/rg_effects_materials.py` ; `src/RacingGame.Physics.Headless/FrontiereDoublonsScenarios.cs` (`VerifyDuplicateFormulas`) ; `src/RacingGame.Physics.Headless/doublons-formules.txt` ; `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` (`VerifyNoRule`, `JsonReaders`) ; `src/RacingGame.Physics.Headless/FrontiereConstantesScenarios.cs` (`Verify`) ; `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingTracksideMotion.cpp` ; `tools/unreal/rg_trackside_visuals.py`. Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : `RG_ONLY="formules en double|sans règle|constantes de présentation|surface de l'hôte|aucun client ne cite"` ; compilation du client Godot et `./tools/unreal/build.ps1`.
- Critère de sortie : les cinq contrôles passent ; `doublons-formules.txt` inchangé ; les deux clients compilent.
