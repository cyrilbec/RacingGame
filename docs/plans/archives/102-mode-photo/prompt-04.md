# Prompt 04 — Client Godot

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : partie « Clients » du contrat dans `src/clients/RacingGame.Client.Godot`.
- Fichiers de départ : `Gameplay/RacingGameRoot.cs` (HUD instancié ~l.261, profondeur de champ ~l.62) ; `Gameplay/MinimalHud.cs` ; `Look/DepthOfFieldView.cs` (`Configure` l.14) ; `Controls/ControlsHost.cs` l.48 (touches transmises à l'hôte).
- Dossier Images : `OS.GetSystemDir(OS.SystemDir.Pictures)`. Capture : texture du viewport après `RenderingServer.FramePostDraw`, `SavePng`.
- Aucune lecture hors `RacingGame.Host.Contract`.
- Scénarios d'itération : `RG_ONLY=frontière` ; compilation du client.
- Critère de sortie : le client compile. Essai en jeu : F10, les six réglages, capture ouverte et vérifiée sans HUD, sortie par Échap.
