# Prompt 08 — Documentation

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : documentation seulement, aucun changement de code. Décrire l'état final (lire `docs/regles-agents.md`, « Documentation »), sans historique du chantier. Titres par grep, puis section utile.
  - `docs/portage-moteur.md`, « 3. Intégration Unreal (état réel) » (~190) : API C version 2 (requête de session, dossier par moteur et verrou, lien, souris, qualité et mode d'affichage, `rg_session_resolve`) ; ligne de commande `-session=` et `-link=` ; clavier par positions physiques ; carte choisie d'après le circuit ; `rg_host_stop` cité à tort (~193) retiré. « 4. Unity » : même API, mêmes options.
  - `docs/ARCHITECTURE.md` : « Modules » (`Host.Native` réduit à une traduction d'options) ; « Frontière client » (un client natif transmet touches, focus et souris comme Godot) ; « Points d'extension » : brancher un moteur sur le launcher (`EngineLaunchSettings`, `-session`, `-link`).
  - `src/RacingGame.Host.Native/README.md` s'il existe, sinon la section de `src/RacingGame.Host/README.md` (~88) : exports, structure d'options, constantes.
  - `src/RacingGame.Unreal/README.md` : lancement (launcher, ou `UnrealEditor.exe … -game`), dossier `%APPDATA%\RacingGame\unreal`, commandes copiées de Godot au premier lancement, contenu à importer.
  - `src/RacingGame.Launcher/README.md` : moteur Unreal, recherche de l'éditeur (`RACINGGAME_UNREAL`).
  - `tools/native/README.md` (~11) : `rg_win_keys.h` porte des codes de balayage. `tools/README.md` : rien si les scripts n'ont pas changé d'usage.
  - `src/RacingGame.Physics.Headless/README.md` : scénarios « natif : » nouveaux. `README.md` (racine) : lancer une partie Unreal.
- Fichiers de départ : les documents ci-dessus ; `src/RacingGame.Host.Native/include/rg_host.h` pour vérifier les noms.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_docs.py`.
- Critère de sortie : contrôle des documents vert ; liste des documents modifiés dans le compte rendu.
