# Prompt 15 — Rejeu et catalogues

Modèle : Sonnet, thinking medium (déplacements sans invariant fin ; scénarios et symboles nommés)

Contrats à lire : [contrat-entrees.md](contrat-entrees.md), [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : retirer du client l'accès direct au rejeu et aux catalogues.
  - Rejeu : `ReplayController` (lectures par `FrameView.Replay`, écritures par `HostCommands`), `ReplayLauncher` (`Session.Replay`, `ReplayFile`, `ReplayVerdict`) par une façade de `Host`.
  - Catalogues et chargement : `StageCatalog`, `VehicleCatalog`, `VehiclePackageLoader`, `CoordinateConverter` (`Frontend.Content`) ; `VehicleSelectionMenu.cs` lit les catalogues exposés par `HostSettings` (DTO `VehicleOption`, `StageOption`).
  - Tests d'abord : « frontière : équivalence rejeu et catalogues » (catalogues et verdicts de rejeu égaux aux valeurs relevées puis figées en constantes).
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ReplayController.cs` (~115-151), `RacingGameRoot.cs`, `Vehicle/VehicleSelectionMenu.cs`, `Vehicle/VehiclePackageLoader.cs` ; trouver les autres par grep des types ci-dessus dans `src/RacingGame.Client`.
- Ne pas toucher à `ControlsHost.cs`, aux écrans de commandes, `ForceFeedbackPanel.cs`, `StudioBankLocator.cs` (plan 23).
- Cliquet : retirer les lignes de ces types ; il ne doit jamais augmenter.
- Scénarios d'itération : `RG_ONLY=frontière|rejeu` ; fin de prompt : headless complet, build client.
- Critère de sortie : ces lignes disparaissent du cliquet, scénarios verts, empreinte inchangée, 0 octet par `Tick`.
