# Prompt 01 — Socle : données, types et frontière

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-comportement.md](contrat-comportement.md).

- D'abord `git merge main` dans le worktree du plan (arbre propre exigé).
- Objectif : tout ce dont la vague 1 a besoin pour compiler, sans comportement : `content/wildlife/species.json` (table complète) ; types de `Host/Wildlife/` et lecture JSON AOT (`WildlifeData.TryLoad(HostContent, stageId)`, null sans `wildlife.json`) ; `BirdWorld` coquille (API complète, `Evaluate` rend 0) ; types de prélèvement et file dans `Session/WildlifeTraffic.cs`, avec `ConfigureWildlifeTraffic` et la propriété (sans alimentation) ; `BirdInstanceView`, `HostBuffers.Birds`, `FrameView.BirdCount`, `SessionInfo.BirdSpecies` ; exports C et en-tête.
- Fichiers de départ : `Session/SkidMarks.cs` (file ~14), `Session/PhysicsSession.cs` (~204), `Host/HostBuffers.cs`, `Host/FrameView.cs` (~169), `Host/SessionInfo.cs`, `Host.Native/Exports.cs` (~344), `include/rg_host.h` (~157, ~376), `Physics.Headless/FrontiereClientScenarios.cs` (tables ~305-350), `Host/README.md` « Ajouter un champ à FrameView ».
- `BirdCount` : exception temporaire dans les tables de « champs consommés », commentée « plan 64, retirée au prompt 10 ».
- Scénarios d'itération : `RG_ONLY=frontière|natif|host : frameview|architecture` (+ `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).
- Critère de sortie : ces contrôles verts, aucun fichier de production au-delà de 500 lignes.
