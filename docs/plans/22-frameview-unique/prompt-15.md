# Prompt 15 — Rejeu, catalogues et simulations de présentation

Modèle : Sonnet, thinking medium (transcriptions fidèles de formules existantes, sans invariant fin ; scénarios et symboles nommés)

Contrats à lire : [contrat-entrees.md](contrat-entrees.md), [contrat-chargement.md](contrat-chargement.md).

- Objectif et périmètre : retirer du client les dernières lignes `…|Session`, `…|Frontend`, `…|Physics` du cliquet, hors `Controls`, `ForceFeedback`, `Audio`.
  - Rejeu : `ReplayController` (lectures par `FrameView.Replay`, écritures par `HostCommands`), `ReplayLauncher` (`Session.Replay`, `ReplayFile`, `ReplayVerdict`) par une façade de `Host`.
  - Catalogues et chargement : `StageCatalog`, `VehicleCatalog`, `VehiclePackageLoader`, `CoordinateConverter` (`Frontend.Content`) ; `VehicleSelectionMenu.cs` lit les catalogues exposés par `HostSettings` (DTO `VehicleOption`, `StageOption`).
  - Simulations de présentation côté client : `DriverBodyDynamics`, `KeychainPendulumDynamics`, `WindowNetDynamics`, `WindscreenWater`, `WindscreenDrops`, `DashboardLightsEngine`, `SkidMarkQueue`, `TrackRubberState`. Transcription fidèle (mêmes formules, même ordre, mêmes unités) dans le client si le type ne dépend que de types de `Host`, sinon donnée publiée par l'hôte.
  - Types de configuration : `WiperSpecs`, `VehicleWipersConfiguration`, `DashboardDisplayConfiguration` en jumeaux dans `Host`.
  - Tests d'abord : « frontière : équivalence rejeu et catalogues » (catalogues et verdicts de rejeu égaux aux valeurs relevées puis figées) ; une trajectoire par simulation comparée aux valeurs relevées avant déplacement.
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ReplayController.cs` (~115-151), `RacingGameRoot.cs`, `Vehicle/VehicleSelectionMenu.cs`, `Vehicle/VehicleDriverMotion.cs`, `Vehicle/VehicleKeychain.cs`, `Vehicle/VehicleWiper.cs`, `Track/RubberOverlay.cs` ; trouver les autres par grep des types ci-dessus dans `src/RacingGame.Client`.
- Ne pas toucher à `ControlsHost.cs`, aux écrans de commandes, `ForceFeedbackPanel.cs`, `StudioBankLocator.cs` (plan 23).
- Cliquet : retirer les lignes de ces types ; aucune ligne `…|Physics`, `…|Session`, `…|Frontend` ne reste ; vérifier la liste.
- Scénarios d'itération : `RG_ONLY=frontière|host|rejeu` ; fin de prompt : headless complet, build client.
- Critère de sortie : ces lignes disparaissent du cliquet, scénarios verts, empreinte inchangée, 0 octet par `Tick`.
