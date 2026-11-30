# Prompt 12 — Règles et documentation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-launcher.md](contrat-launcher.md).

- Objectif et périmètre : documentation seulement.
  - `docs/ARCHITECTURE.md` : « Points d'extension » : catalogue d'options (ajouter une option = un descripteur dans `Host`, aucun code moteur) ; « Autre client » : `--session`, `HostPaths`, données dans `content/` ; « Couplages à surveiller » : retirer ce qui ne vaut plus (menus propres au client Godot).
  - `docs/portage-moteur.md` : section Unreal : données dans `content/` (`DirectoriesToAlwaysStageAsNonUFS`), lecteur UMG du catalogue ; « Points ouverts » : API C pour `OptionCatalog` et `SessionRequest`.
  - `src/RacingGame.Launcher/README.md` (rôle, lancement, réglages, lecture seule) ; `src/RacingGame.Host/README.md` (options, session, dossiers).
- Lire les documents par titres (grep), puis la section utile.
- Scénarios d'itération : aucun ; fin de prompt : headless complet.
- Critère de sortie : liens valides ; plus de mention de `VehicleSelectionMenu` ni de `user://` comme dossier de réglages, hors historique.
