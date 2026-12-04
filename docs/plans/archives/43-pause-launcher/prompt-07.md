# Prompt 07 — Documentation

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : documentation seulement, aucun changement de code. Décrire l'état final (lire `docs/regles-agents.md`, « Documentation »), sans historique du chantier. Titres par grep, puis section utile.
  - `docs/ARCHITECTURE.md` : « Modules » (`Host/Link`, `WindowFocus`) ; « Frontière client » (`HostOptions.LinkName`, `HostPauseState.PausedInLauncher`, le client n'a aucune logique de lien) ; « Threads » (tâche de lecture du tube, messages traités sur le thread principal) ; « Règles » : le jeu reste seul écrivain de ses réglages, le launcher règle par `set` ; « Points d'extension » : ajouter un message au lien.
  - `docs/portage-moteur.md` : un nouveau moteur obtient la pause liée en passant le nom du tube à `HostOptions.LinkName` ; rien d'autre à écrire.
  - `src/RacingGame.Host/README.md` : lien (tableau des messages, repris du contrat), pause liée, `EngineSession` (états, `Resume`, `Restart`, `Quit`, `NewSession`).
  - `src/RacingGame.Launcher/README.md` : pause en jeu (ce qui se règle en partie, ce qui reste hors partie), boutons.
  - `src/RacingGame.Client/README.md` : argument `--link`.
  - `src/RacingGame.Physics.Headless/README.md` : scénarios « lien : ».
  - `README.md` (racine) : usage, Échap ouvre les réglages dans le launcher ; Godot lancé seul garde la pause autonome.
  - `docs/force-feedback.md` : réglage du FFB en partie (au volant, ou dans le launcher en pause).
- Fichiers de départ : les documents ci-dessus ; `src/RacingGame.Host/Link/LinkMessages.cs` pour vérifier les noms.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_docs.py`.
- Critère de sortie : contrôle des documents vert ; liste des documents modifiés dans le compte rendu.
