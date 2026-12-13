# Prompt 10 — Particules de débris côté hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-scenarios.md](contrat-scenarios.md).

- Objectif : genre `Debris`, apparence, émission dans `ParticlePublisher`, ABI à jour ; puis scénarios `DebrisCasse` et `DebrisAbsentSansObjet` (lignes prompt 10 du contrat de scénarios) dans `BordDePisteScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Host.Contract/Particles.cs` (`ParticleKind` ~7, `ParticleKinds.Count` ~11), `src/RacingGame.Host/Presentation/ParticleLooks.cs:~38`, `ParticlePublisher.cs` (`SplitMix` ~29-50, `Reset` ~64, `Publish` ~72), `src/RacingGame.Host/HostBuffers.cs`, l'appelant de `ParticlePublisher.Configure` (pour `ConfigureTrackside`), `rg_host.h` (structs particules ~258-274), `src/RacingGame.Physics.Headless/FrontiereParticulesScenarios.cs`, `NativeHostScenarios.Api2.cs:~303-310`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/HostAlignmentTest.cpp`.
- Calculer la référence de `DebrisAbsentSansObjet` sur l'arbre avant modification (`git stash`), puis l'écrire en constante.
- Ne pas modifier les scénarios des prompts 02 et 03 ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=bord de piste|particules|natif :|architecture`.
- Critère de sortie : scénarios verts ; Acquis : valeur de `ParticleKind.Debris`, version d'API, nom de `ConfigureTrackside` et son appelant.
