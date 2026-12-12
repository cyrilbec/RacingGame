# Prompt 05 — Sens solveur et présentation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-analyseur.md](contrat-analyseur.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : `RG2003`, `RG2004`, `RG2005`, puis retrait de `VerifyPhysicsDirection`.
- Fichiers de départ : `ArchitectureScenarios.VerifyPhysicsDirection`, `src/RacingGame.Analyzers/`, `GardeFousScenarios.Cases`.
- Les cas injectent dans `RacingGame.Physics` : une classe de présentation appelée par le solveur, un type de présentation qui lit `VehicleSimulator`, un composant `*Model` qui le référence ; inclure une violation dans une fermeture.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture`.
- Critère de sortie : trois codes prouvés ; `RacingGame.Physics` compile sans changement de ses sources.
