# Prompt 12 — Règles et documentation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md).

- Objectif et périmètre : documentation seulement.
  - `docs/ARCHITECTURE.md` : « Points d'extension » : catalogue d'options (ajouter une option = un descripteur dans `Host`, aucun code moteur) ; « Autre client » : `--session`, `HostPaths`, données dans `content/` ; « Couplages à surveiller » : retirer ce qui ne vaut plus (menus propres au client Godot).
  - `docs/portage-moteur.md` : « 3. Intégration Unreal (état réel) » : API 2 (`session_path`, `rg_host_render_quality`), `-session=`, dossier de réglages `unreal` et verrou, données dans `content/` à l'empaquetage (`DirectoriesToAlwaysStageAsNonUFS`) ; retirer `rg_host_stop`, absent du code ; « 5. Points ouverts » : panneau d'options UMG, API C de `OptionCatalog`.
  - `src/RacingGame.Launcher/README.md` (rôle, moteurs, lancement, réglages, lecture seule) ; `src/RacingGame.Host/README.md` (options, session, dossiers par moteur) ; `src/RacingGame.Unreal/README.md` (`-session=`, `UserDataDir` vide par défaut, qualité).
- Lire les documents par titres (grep), puis la section utile.
- Scénarios d'itération : aucun ; fin de prompt : `RG_ONLY=architecture`.
- Critère de sortie : liens valides ; plus de mention de `VehicleSelectionMenu` ni de `user://` comme dossier de réglages, hors historique.
