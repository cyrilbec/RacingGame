# Prompt 06 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : revue bornée. D'abord `git diff --stat -M main...HEAD`, puis dossier par dossier : `src/RacingGame.Host/Link`, `src/RacingGame.Host/Session`, `src/RacingGame.Host/GameHost*.cs`, `src/RacingGame.Controls.DirectInput`, `src/RacingGame.Launcher`, `src/RacingGame.Client`.
- Corriger :
  - message du lien traité hors du thread principal (jeu) ou hors du thread de l'interface (launcher) ; état lu à moitié ; écriture concurrente sur le tube ;
  - allocation par `Tick` ou par `Update` sans message ; tâche de lecture ou tube non libéré (`Dispose`, exception au démarrage, jeu tué) ; attente bloquante sur le thread principal hors des 5 s de `Start` ;
  - jeu figé sans issue : `PausedInLauncher` sans lien connecté, raison `User` jamais baissée, `resume` perdu ; couple non nul en `PausedInLauncher` ou pendant le décompte ;
  - écriture de réglages par le launcher pendant une partie autrement que par `set` ; périphérique ouvert par le launcher hors `Ready` ;
  - type du lien, `Process` ou P/Invoke dans `src/RacingGame.Launcher` ; décision de pause ou de fenêtre dans le client Godot ; second appelant de `RealtimePhysicsLoop.SetPaused` ;
  - `set` accepté sans passer par `GameHost.Options.Set` (bornes et visibilité contournées) ; identifiant ou borne recopié au lieu de venir du catalogue ;
  - réflexion JSON (incompatible NativeAOT) ; fichier de plus de 500 lignes.
- Ne pas modifier les valeurs ni les seuils des scénarios ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=lien :|pause :|options :|frontière|architecture` ; fin de prompt : mêmes scénarios, build de la solution et du client, `./tools/native/publish-host.ps1`.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.
