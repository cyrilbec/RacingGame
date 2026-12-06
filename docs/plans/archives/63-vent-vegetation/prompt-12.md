# Prompt 12 — Unreal : interrupteurs et vent de base

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md), [contrat-effets.md](contrat-effets.md), [contrat-shader.md](contrat-shader.md).

- Objectif : lire `rg_host_render_effects` ; `MPC_RgWind` écrite par image ; tronc et feuilles des arbres, herbe, nuages. Ni branches ni souffle.
- Fichiers de départ (sous `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` et `tools/unreal/`) : `RacingRenderQuality.cpp` (`ApplyQuality`), `RacingHostSubsystem.cpp` (`ApplyDisplaySettings` ~l.357), `RacingEnvironment.cpp` (~l.197-260), `RacingCloudField.h`, `RacingVegetation.cpp` (`WorldPositionOffsetDisableDistance` l.22), `build_materials.py` (~l.190), `rg_ground_materials.py` (`build_foliage` ~l.215), `rg_grass.py` (~l.215).
- Distance de coupure du WPO : 150 m si WindTrees, sinon 60 m. Imposteurs seulement si le client en a ; sinon le noter.
- Contrôles : `./tools/unreal/prepare.ps1` sans rien d'absent ; compilation du client. Unreal indisponible : `Bloqué`.
- Critère de sortie : verts, README du client à jour. — essai en jeu.
