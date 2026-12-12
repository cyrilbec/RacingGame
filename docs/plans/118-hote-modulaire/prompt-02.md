# Prompt 02 — Interface et migration des publieurs de la liste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-interface.md](contrat-interface.md), [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : créer `IHostFeature`, `IResettableFeature`, `IFeatureBlocks`, `HostFeatureEntry`, `FeatureRegistry`, `HostFeatureContext`, `HostFeatures.All` ; y migrer les 12 publieurs de `BuildFramePublishers` dans le même ordre (`tyres` si déformation, `opponents`, `spray`, `weather`, `surface`, `hud`, `dashboard`, `weather-fx`, `effects`, `sky`, `seasons`, `lamps`), sources croisées comprises ; supprimer `IFramePublisher` et `BuildFramePublishers`. `Registry` : valeurs provisoires `"à compléter"` (le prompt 08 les remplit) ; `Writes` : champs écrits constatés dans chaque `Publish`.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (`BuildFramePublishers`, `Tick`, boucle `_framePublishers`, bloc `AttemptChanged`), `GameHost.Compose.cs` (`Compose`, `Start`), `GameHost.cs` (`DisposeCore`), `src/RacingGame.Host/Presentation/IFramePublisher.cs` (`FrameContext`), chaque `*Publisher` cité (grep du nom de classe).
- Contraintes : ne pas modifier `HoteReferenceScenarios.cs`, `testdata/hote-reference.txt` ni le masque ; un écart = `Bloqué (échec : image, champ)` ; 0 allocation par `Tick`.
- Scénarios d'itération : `RG_ONLY=hôte : vue rejouée identique|ContratHote|ControlsHost|frontière`.
- Critère de sortie : ces scénarios verts ; Acquis : noms des 12 modules (`Name`), emplacement de `HostFeatures`.
