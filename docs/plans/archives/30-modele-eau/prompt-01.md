# Prompt 01 — Scénario de saturation de λ

Modèle : Sonnet, thinking medium (débogage numérique de la loi).

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- Objectif et périmètre : écrire d'abord le scénario qui montre la saturation (il doit ÉCHOUER avant tout changement de code). Aucune modification de `Aquaplaning.cs`.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/Aquaplaning.cs` (`Lift`, `FullLiftDepthMeters`, `OnsetSpeed`) ; scénarios headless dans `src/RacingGame.Physics.Headless/` (chercher `aquaplanage` par grep pour le scénario existant « pneus pluie » et l'imiter).
- Scénario à créer : nouveau fichier `src/RacingGame.Physics.Headless/AquaplaningDepthScenarios.cs` (500 lignes au plus). Contrôles : les trois cas du contrat (λ(0,5) < λ(1,0) < λ(2,5), écarts ≥ 0,03). Valeurs attendues calculées en lisant la loi actuelle : doivent échouer pour le cas 1 mm et 2,5 mm.
- Enregistrer le scénario dans `Program.cs` à côté des autres scénarios d'aquaplanage.
- Scénarios d'itération : `RG_ONLY="aquaplanage"` ; fin de prompt : `./tools/verify-quick.ps1 -HeadlessOnly -ExecutionPolicy Bypass` (échec attendu sur le nouveau scénario seulement).
- Critère de sortie : scénario écrit, échoue pour la bonne raison (λ identiques à 1 mm et 2,5 mm), commit `test(plan 30): saturation de λ, scénario qui échoue avant correction`.
