# Prompt 05 — Client Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : partie « Clients » du contrat dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame`.
- Fichiers de départ : `RacingHud.cpp` (`DrawHUD` ~l.896, retour anticipé existant l.899) ; `RacingLookOptics.cpp` (`UpdateDepthOfFieldTo` l.110) ; `RacingCarPawn.cpp` (appel ~l.853, touches ~l.1120) ; `RacingEnvironment.cpp` (exposition ~l.111-131 : `AutoExposureBias`) ; `RacingCapture.cpp` (`FScreenshotRequest` ~l.354).
- Vérifier que `RacingKeyboard::PollPressed` transmet F10, Entrée et les chiffres 1 à 6 ; les ajouter sinon.
- Dossier Images : `FPlatformMisc::GetEnvironmentVariable(TEXT("USERPROFILE")) / TEXT("Pictures")`.
- Scénarios d'itération : aucun ; compilation par `./tools/unreal/prepare.ps1`.
- Critère de sortie : le client compile (Unreal absent : le signaler). Essai en jeu : mêmes manipulations que sous Godot.
