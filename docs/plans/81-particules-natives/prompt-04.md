# Prompt 04 — L'hôte place les particules des pneus

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-placement.md](contrat-placement.md), [contrat-apparences.md](contrat-apparences.md).

- Objectif : remplir `ParticlePublisher` (pneus du joueur seulement, gerbes au prompt 08) et `ParticleLooks.All`, les brancher dans l'hôte et l'API C ; les scénarios « particules : » passent.
- Fichiers de départ :
  - `src/RacingGame.Host/Presentation/ParticlePublisher.cs`, `ParticleLooks.cs` (squelettes du prompt 03).
  - `src/RacingGame.Host/Presentation/EffectsPublisher.cs` : `EmitWheel` l.136 (style, `MuddyWetness` l.16), `Backward` l.182 (arrière du moyeu) ; ne pas changer ses nombres.
  - `src/RacingGame.Frontend/EngineCoordinates.cs` l.14-75 (conversions).
  - `src/RacingGame.Host/GameHost.Tick.cs` : publieurs l.28, `_effectsPublisher` l.43, `CopyTextures` l.172 → appeler `ParticlePublisher.Publish` juste après, avec le repère du client ; `Configure(0, front, rear)` depuis `SessionInfo.FrontWheelRadiusMeters` / `WheelRadiusMeters` à la composition ; `Reset` avec `EffectsPublisher.Reset`.
  - `IGameSession.ParticleLooks` : copie de `ParticleLooks.All`.
- Générateur SplitMix64 en champ (struct), aucun `System.Random`, aucune allocation par image ; tableaux tenus par `HostBuffers`.
- Ne pas modifier `ParticuleScenarios.cs` ni `FrontierePresentationScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=particules :|émissions|frontière : équivalence émissions|natif :|host : frameview` ; ajouter à `NativeHostScenarios` un cas « natif : particules (rg_host_particle_spawns et rg_host_particle_looks contre HostBuffers) » sur le modèle de `VerifyGroundFields` (`Program.cs` l.450). Fin de prompt : suite headless complète (`AGENTS.md`).
- Critère de sortie : quatre « particules : » et le nouveau « natif : particules » verts, suite complète verte ; aucun client modifié.
