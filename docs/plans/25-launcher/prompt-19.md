# Prompt 19 — Launcher : pause en jeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : section « Lancer et pause » du contrat : traitement de `paused` (prise du verrou du catalogue et de `HostControls`, page demandée, plein écran, `Topmost`, `Activate`), boutons « Reprendre », « Recommencer », « Nouvelle partie », « Quitter le jeu », fin de processus et tube rompu ; deux parties simultanées (un `LauncherLink` par partie). Messages lus sur le thread de l'interface (minuterie de 50 ms, `TryRead`).
  - Résultat attendu : en course dans Godot, Échap → launcher plein écran sur la page Partie ; ABS +1 et gain FFB −10 % ; Reprendre → Godot au premier plan, volant repris, ABS et gain appliqués. Action `FfbSettings` au volant → page Retour de force.
- Fichiers de départ : `src/RacingGame.Launcher/` (prompts 15-18), `src/RacingGame.Host/Link/LauncherLink.cs`, `src/RacingGame.Host/HostWindow.cs`.
- 500 lignes par fichier ; aucun jeton interdit.
- Scénarios d'itération : `RG_ONLY=lien|options|contrôles|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`.
- Critère de sortie : essai en jeu ci-dessus (Moza R12, Porsche 911 GT3 Cup, Imola), plus Recommencer, Nouvelle partie (Sebring) et Quitter ; launcher fermé de force pendant une pause → Godot en pause autonome, Échap reprend.
