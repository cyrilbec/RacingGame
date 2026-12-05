# Prompt 08 — Champ des joints de dalles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-dalles.md](contrat-dalles.md).

- Objectif : écrire d'abord les scénarios « dalles : » avec les valeurs du contrat (ils échouent), puis `SlabJointField`, la lecture de `slabs.json` et le transport par `ImportedTrack`.
- Fichiers de départ : `src/RacingGame.Physics/Track/KerbTeeth.cs` (modèle, ~22-120), `Track/ImportedTrack.cs` (~6-33), `src/RacingGame.Session/StagePackage.cs` (~56-90), `src/RacingGame.Physics.Headless/KerbTeethScenarios.cs`, `Program.cs` (~291-298).
- Scénarios : `dalles : profil` (tableau du contrat), `dalles : lecture` (bornes refusées), `dalles : allocation` (0 octet sur 10 000 requêtes).
- Pas encore d'effet dans le solveur. Fichiers de moins de 500 lignes.
- Scénarios d'itération : `RG_ONLY=dalles :|dents :|json|frontière`.
- Critère de sortie : scénarios verts, valeurs du contrat inchangées.
