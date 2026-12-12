# Prompt 03 — Règles de projet au build

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-msbuild.md](contrat-msbuild.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : ajouter `RG0005` à `RG0009` à `src/GardeFous.targets`, puis retirer les contrôles équivalents.
- Fichiers de départ : `src/GardeFous.targets`, `src/ProjectGraph.props` (`RgProject`), `ArchitectureScenarios` (`BuildTasks`, `VerifyProjects`, `VerifyAot`, `VerifyFileSizes`, `ThirdPartyFiles`, `VerifyContentOutsideSrc`), `GardeFousScenarios.Cases`, `Program.cs` (lignes `Run("architecture…`).
- `VerifyProjects` garde la comparaison des projets, références et paquets.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture`.
- Critère de sortie : un cas par code échoue au build avec ce code ; solution complète compilée ; scénarios retenus verts.
