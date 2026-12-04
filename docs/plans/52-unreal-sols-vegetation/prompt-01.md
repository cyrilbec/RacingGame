# Prompt 01 — Humidité globale du sol

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-sols.md](contrat-sols.md) (« Humidité globale »).

- Objectif et périmètre : `MPC_RgWeather`, `MF_RgWetGround` générés ; écriture de `OffRoadWetness` par `ARacingEnvironment::Tick`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/WetGround.gdshaderinc` (l.3-6), `AcMultilayer.gdshader` (l.111) (références), `tools/unreal/build_materials.py`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingEnvironment.cpp` (`Tick` l.~198-237).
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `test.ps1`.
- Critère de sortie : compilation sans erreur ; journal `RG_ENV` de la capture `-State pluie` avec la valeur écrite de `OffRoadWetness` (> 0).
