# Prompt 02 — Contrat et API C des particules

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-particules.md](contrat-particules.md).

- Objectif : types, membres d'interface et points d'entrée du contrat, branchés sur des tampons vides de l'hôte (le remplissage vient au prompt 04).
- Fichiers de départ :
  - Contrat : nouveau `src/RacingGame.Host.Contract/Particles.cs` ; `SceneConstants.cs` (`HostBufferLimits`, l.20) ; `IGameSession.cs` (`IHostBuffers` l.107, modèle `SkidPoints` l.109 ; `IGameSession` l.18-103, modèle `GrassChunk` l.102).
  - Hôte : `src/RacingGame.Host/HostBuffers.cs` (propriétés `ParticleSpawns`, `ParticleSpawnsDropped` ; tableau de `HostBufferLimits.ParticleSpawnCapacity` alloué une fois, longueur courante 0) ; implémentation de `IGameSession.ParticleLooks` qui rend 0 pour l'instant.
  - Natif : `src/RacingGame.Host.Native/Exports.cs` (modèle `rg_host_skid_points` l.392 ; `ApiVersionValue` l.13 : + 1), `include/rg_host.h` (déclarations et `#define` du contrat, `static_assert` des tailles 40 et 96, `RG_API_VERSION` + 1) ; en-tête généré : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` si les types y vont.
  - Unreal : `Source/RacingGame/RacingHostApi.cpp` (l.70, `Resolve`) et son en-tête : résoudre les deux points d'entrée.
  - Scénarios : `src/RacingGame.Physics.Headless/FrameViewScenarios.cs` l.22 (`RequireSize<ParticleSpawnView>(40)`, `RequireSize<ParticleLookView>(96)`) ; `NativeHostScenarios.VerifyConstants` (scénario « natif : constantes », `Program.cs` l.478) : y ajouter `RG_PARTICLE_KIND_COUNT` et `RG_PARTICLE_SPAWN_CAPACITY`.
- Garde-fous : `[NativeExport]` sur chaque membre (`RG1003`), aucun corps dans le contrat (`RG1005`), en-têtes exacts (`RG1004`, `RG0004`). Un garde-fou ne se contourne pas.
- Scénarios d'itération : `RG_ONLY=host : frameview|natif :|contrat d'hôte|garde-fous` ; `tools/unreal/build.ps1` (résolution des points d'entrée).
- Critère de sortie : build complet sans avertissement nouveau ; scénarios ciblés verts ; `rg_host_particle_spawns` rend 0 et `rg_host_particle_looks` 0.
