# Prompt 03 — Migration des publieurs hors liste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-interface.md](contrat-interface.md), [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : faire entrer dans `HostFeatures.All`, à leur position actuelle dans `GameHost.Tick`, `ParticlePublisher` (avec `EffectsPublisher.CopyTextures` juste avant, dans le module `effects` ou un module `effects-textures`), `VergePublisher`, `ScatterPublisher` (et l'écriture de `view.Scatter`), `CameraDirector` (suspension en photo), la photo (`FillPhoto`, module `photo` provisoire, fondu dans `camera` au prompt 04), `BirdPublisher`, `WakePublisher`, `DriverPublisher` (si réglages utilisateur), `WindscreenBuffer.Step`. Les réinitialisations à la main du bloc `AttemptChanged` passent par `IResettableFeature`. Les champs correspondants quittent `GameHost`.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (`Tick`), `GameHost.Photo.cs` (`FillPhoto`), `GameHost.Compose.cs`, `GameHost.cs` (`DisposeCore`), `src/RacingGame.Host/Features/` (prompt 02), classes citées (grep).
- `GameHost.Rehearsals.cs` reste en l'état jusqu'au prompt 04.
- Contraintes : mêmes que le prompt 02 (référence intouchable, 0 allocation).
- Scénarios d'itération : `RG_ONLY=hôte : vue rejouée identique|ContratHote|ControlsHost|oiseaux|photo|Camera|frontière`.
- Critère de sortie : scénarios verts ; plus aucun appel de publication hors de la boucle des modules dans `Tick` (hors `FrameViewBuilder` et écritures « hôte ») ; Acquis : noms des modules ajoutés.
