# Prompt 10 — Joints dans le solveur

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-dalles.md](contrat-dalles.md).

- Objectif : appliquer `SlabJointField` au contact du pneu. Scénarios d'abord, les voir échouer, puis coder.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`ApplyKerbTeeth` ~173-187, `TrySampleTireContact` ~197-269), `VehicleSimulator.cs` (`SetTrackQuery` ~98), `VehicleSimulator.State.cs` (~16), `Contracts/SolverRevision.cs` (~6), `Physics.Headless/KerbTeethSolverScenarios.cs`.
- Déplacer `ApplyKerbTeeth` et le nouveau code dans un partiel `VehicleSimulator.SurfaceProfiles.cs` ; `Tires.cs` ne grossit pas (échec « architecture » préexistant, ne pas l'aggraver).
- Scénarios (`2024_porsche_992_gt3_r`, 1000 Hz, piste plane, joints tous les 6 m, Δ +4 mm partout, 150 km/h) : `dalles : charge` (raie à 6,9 ± 0,3 Hz, entre 2 % et 40 % de la charge statique, charge jamais nulle) ; `dalles : stabilité` (volant droit 3 s, cap < 3°) ; `dalles : sans fichier` (identique au bit) ; `dalles : allocation` (0 octet par pas).
- `SolverRevision.Current` + 1 et `fingerprints/solver.json` régénéré (`--update-fingerprints`) ; les empreintes existantes restent identiques, sinon `Bloqué`.
- Seuil non atteint : `Bloqué` avec les valeurs, ne pas le déplacer.
- Scénarios d'itération : `RG_ONLY=dalles :|dents :|pneu|dévers|empreinte|Replay :`. Banc obligatoire (`--bench`, `AGENTS.md`).
- Critère de sortie : verts ; amplitude, révision et coût du pas dans « Acquis ».
