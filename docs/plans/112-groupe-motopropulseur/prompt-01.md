# Prompt 01 — Écrire les scénarios du groupe motopropulseur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-moteur.md](contrat-moteur.md), [contrat-hybride.md](contrat-hybride.md), [contrat-freins.md](contrat-freins.md).

- Objectif : écrire les scénarios headless de tous les cas numériques des trois contrats (M1 à M4, T1, T2, P1 à P3, H1 à H6, B1 à B4), avec leurs valeurs et tolérances, avant le code. Ils échouent tant que le code manque ; noter la cause attendue de chaque échec.
- Nouveau fichier `src/RacingGame.Physics.Headless/PowertrainPhysicsScenarios.cs`, enregistré dans `Program.cs` comme `RunAero` (~727, ~1148). Libellés commençant par « moteur : frottements », « moteur : wastegate », « moteur : push-to-pass », « hybride » et « freins : thermique ».
- Véhicules de test : correctifs dans `src/RacingGame.Physics.Headless/testdata/vehicules/` sur le modèle de `test_turbo_aero.patch.json`, un par bloc (`friction`, `wastegate` et `pushToPass`, `hybrid`, `brakes.thermal`). Les cas sans bloc (M3 historique, H6, B3) comparent aux empreintes de `fingerprints/solver.json` (`SolverFingerprintScenarios.cs`).
- Fichiers de départ : `EngineStallScenarios.cs`, `FuelScenarios.cs`, `SolverFingerprintScenarios.cs`, `DrivingScenarios.cs` (`TorqueConverterShift` ~147).
- Scénarios d’itération : `RG_ONLY=moteur|hybride|freins|empreinte`.
- Critère de sortie : liste des fichiers et libellés, nouveaux scénarios en échec pour la cause attendue, scénarios existants verts.
