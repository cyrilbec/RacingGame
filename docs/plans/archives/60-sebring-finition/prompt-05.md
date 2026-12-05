# Prompt 05 — Niveau lointain par pile de pneus

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-bord.md](contrat-bord.md).

- Objectif : colonnes `tyre_stack` au loin, avant d'étendre les pneus à tout le circuit.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/TracksideField.cs` (constantes ~16, `TryAttach` ~35), `tools/content/blender/trackside/build.py` et `build-trackside-library.ps1`, `content/trackside/assets.json`, `tools/godot/verify_trackside.gd`.
- Contrôles : `verify_trackside.gd` ; `RG_ONLY=frontière|architecture` ; vue `lot-pneus` avant et après : même aspect, `gpu_ms` en baisse ou égal.
- Critère de sortie : transition sans saut visible à 60 m ; MultiMesh, triangles et `gpu_ms` dans « Acquis ».
