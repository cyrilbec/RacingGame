# Prompt 06 — L'hôte applique les réglages de particules

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : les quatre réglages appliqués par l'hôte (`ParticleDensity`, `SprayRange`, `EmitterCapacity`, `ParticleLighting`) agissent sur ce que le plan 81 publie, pour les deux moteurs à la fois ; valeurs lues une fois à l'ouverture de la session par `RenderSettingTable.Effective(s, HostSettings.RenderQuality, HostSettings.RenderSetting(s))`. Aucun client touché ; ne pas changer les formules de placement du plan 81 hormis les points ci-dessous.
- Fichiers de départ (noms exacts : section « Acquis » de l'index du plan 81, `docs/plans/archives/81-particules-natives/index.md`) :
  - `src/RacingGame.Host/Presentation/EffectsPublisher.cs` : masse par particule ÷ (`ParticleDensity` / 100) ; plafonds par image inchangés ;
  - `ParticlePublisher` (placement des gerbes, « 80 m au plus de la caméra », `contrat-placement.md` du plan 81) : rayon = `SprayRange` ;
  - production de `ParticleLookView` (`IGameSession.ParticleLooks`) : `CapacityPerEmitter` × `EmitterCapacity` / 100 (arrondi, au moins 1) ; `ParticleLighting` 0 : `Lit = 0` pour `Dust`, `Grain`, `Sheet`, `Clod`, `Turf`, `Shred`, sinon la table d'apparences ;
  - construction de ces publieurs dans `GameHost` (ou la composition qui les crée) : passage des valeurs effectives, sans lecture de fichier dans le pas.
- Scénario nouveau, inscrit dans `Program.cs` après « rendu : réglages traités par les deux clients » : « rendu : particules réglées par l'hôte », sur le harnais des scénarios de particules du plan 81 (nommés dans ses acquis) : densité 25 puis 150 → particules publiées sur une même séquence dans un rapport ≈ 6 (± 15 %, plafonds non atteints) ; `SprayRange` 40 → aucune gerbe d'une voiture à 60 m ; `EmitterCapacity` 200 → `CapacityPerEmitter` doublé ; `ParticleLighting` 0 → `Lit` 0 pour les six genres ; tout à `Auto` en Haut → publication identique à avant le prompt.
- Scénarios d'itération : `RG_ONLY=rendu :|particules|frontière :|déterminisme` (fragments du plan 81 en plus).
- Critère de sortie : le nouveau scénario et ceux du plan 81 verts ; suite headless complète verte. Banc obligatoire (`AGENTS.md`, `RacingGame.Host` touché) : un `AVERT` de cadence est signalé.
