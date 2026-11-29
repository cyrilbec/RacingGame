# Prompt 12 — Commandes : fenêtre et actions par l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-gamehost.md](contrat-gamehost.md).

- Objectif et périmètre : appliquer l'inventaire à `ControlsHost`.
  - Le handle de fenêtre est lu une fois par le client (`DisplayServer.WindowGetNativeHandle`) et passé dans `HostOptions.WindowHandle`. Il n'est plus lu ailleurs.
  - Les actions de touche ou de menu classées Host passent par `GameHost.SendAction`.
  - La résolution, le mapper (`DrivingCommandMapper`) et les backends suivent la destination de l'inventaire.
  - `ControlsHost` garde l'entrée Godot (`_Input`, `_UnhandledKeyInput`), l'édition des profils pour l'écran de contrôles et ce que l'inventaire laisse au client.
- Fichiers de départ : `src/RacingGame.Client/Controls/ControlsHost.cs` (HWND ~115-122, `Attach` ~134, `Detach` ~154, `_Process` ~202), `ControlsHost.Driving.cs` ; `src/RacingGame.Client/RacingGameRoot.cs` (`_UnhandledKeyInput` ~253) ; `src/RacingGame.Host/GameHost*.cs`.
- Verrous : seuls ceux qui existent (`ConfiguredDriver`, `WheelDriver`) ; aucun nouveau.
- Comportement à conserver : FFB identique (gain, plafond, test FFB du menu), confirmation de rapport, éditions de profil, rechargement des réglages par véhicule, fréquence choisie appliquée au lancement suivant.
- Ne pas modifier les scénarios existants ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=host|controls|ffb|architecture` ; fin de prompt : headless complet.
- Critère de sortie : `WindowGetNativeHandle` présent une seule fois dans `src/RacingGame.Client` (grep) ; `ControlsHost.Attach/Detach` supprimés ou réduits à l'abonnement aux entrées. — essai en jeu au prompt 16 : volant, FFB, palettes, reset.
