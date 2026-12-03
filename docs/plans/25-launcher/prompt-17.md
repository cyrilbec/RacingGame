# Prompt 17 — Launcher : page Commandes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : page Commandes sur `HostControls` (ouvert sur la fenêtre du launcher, `TryGetPlatformHandle`) : périphériques et aperçu des axes et boutons (`Update` à chaque image de l'interface), profils (choix, duplication), liaisons par groupe d'actions, capture (Échap annule ; conflit affiché, rien n'est écrit), effacement, calibration des axes, autres onglets relevés au prompt 02 (dont pneus). Hors partie et pendant une pause : écriture ; partie en cours : lecture seule.
  - Aucune règle dans les modèles de vue (`HostCaptureState` et `HostControlsResult` affichés tels quels).
  - Résultat attendu : tout ce que faisait l'écran Godot (`ControlsScreen`, 7 fichiers) se fait dans le launcher ; un profil modifié ici est celui que Godot charge au lancement suivant.
- Fichiers de départ : `src/RacingGame.Launcher/`, `src/RacingGame.Host/Controls/HostControls.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen*.cs` (disposition et libellés à reprendre, aucune règle), `src/RacingGame.Client/controls.md`.
- 500 lignes par fichier ; aucun jeton interdit.
- Scénarios d'itération : `RG_ONLY=contrôles|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : essai en jeu : Moza R12 listé, axes visibles, frein recapturé sur le pédalier, calibration de l'embrayage, profil dupliqué ; puis Godot lancé avec ce profil.
