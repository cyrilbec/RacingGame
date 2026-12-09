# Prompt 03 — Hôte, frontière et touches

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : parties « Frontière », « Touches » et « Hôte » du contrat, avec `PhotoMode` (`RacingGame.Frontend`).
- Fichiers de départ : `src/RacingGame.Host/PauseArbiter.cs` (`PauseReason` l.6, `_raised` l.14 à agrandir) ; `src/RacingGame.Host/GameHost.cs` (`NotifyKeyPress` ~l.323, `HandleEscape` ~l.335) ; `src/RacingGame.Host/GameHost.Commands.cs` (`ApplyFreeCamera` ~l.19, commandes de replay ~l.79) ; `src/RacingGame.Host/GameHost.Tick.cs` (~l.160-190) ; `src/RacingGame.Host/Presentation/CameraDirector.cs` (`Publish`) ; `src/RacingGame.Host.Contract/FrameView.cs` (`CurrentVersion` ~l.188), `FrameView.Camera.cs` ; `HostKeys.cs`.
- En-tête : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. Si un contrôle « frontière » réclame le nouveau bloc dans `tools/reference_client/besoins.json`, l'y déclarer.
- Vérifier par grep qu'aucun usage existant de F10 n'est perdu ; sinon `Bloqué (échec : touche prise par …)`.
- Scénario « mode photo : hôte » (dans `PhotoModeScenarios.cs`) : F10 → pause levée, `Photo.Active`, FOV 37.85 ; touche 2 → 50 mm ; Entrée → `CaptureSerial` 1 ; Échap → état d'avant ; même cycle en replay avec `ReplayCameras` (`ReplayShot` 0 pendant le mode).
- Scénarios d'itération : `RG_ONLY=mode photo|frontière|architecture`.
- Critère de sortie : ces contrôles passent.
