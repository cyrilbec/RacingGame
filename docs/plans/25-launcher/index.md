# Chantier « Launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : options de partie décrites par un catalogue dans `RacingGame.Host`, affichées par un lecteur générique (menu de départ et Échap dans Godot, launcher Avalonia) ; démarrage par `--session` ; réglages et données hors du moteur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 25-launcher

## Règles communes

- Démarre après le merge du plan 22 dans `main` (`git rebase main`) ; les noms du plan 22 viennent de ses « Acquis » (prompt 01), jamais réinventés.
- Toute règle d'option (bornes, défaut, visibilité, persistance) est dans `OptionCatalog` ; Godot et le launcher n'affichent que `Descriptors` et `GetState`. Bornes et défauts référencés depuis les constantes existantes, jamais recopiés.
- Hors périmètre : commandes, profils, FFB (plans 23 et 24 ; `ControlsScreen`, `ForceFeedbackPanel` intouchés) ; solveur et empreinte ; canal entre processus.
- Validation : `RG_ONLY` puis headless complet à chaque prompt ; essais en jeu aux prompts 06, 08, 11 ; Godot complet au dernier.

## Contrats figés

- [contrat-options.md](contrat-options.md) : types, API de `OptionCatalog`, table des options, lecteurs.
- [contrat-session.md](contrat-session.md) : `HostPaths`, migration, `SessionRequest`, `--session`, verrou, `EngineLaunch`, scénarios.
- [contrat-launcher.md](contrat-launcher.md) : projet Avalonia, règles d'architecture, fenêtre.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Recalage sur le plan 22 et relevé](prompt-01.md) — À faire
- [Prompt 02 — Scénarios « options » et surface vide](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Dossier utilisateur et contenu hors moteur](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Catalogue d'options](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Requête de session, verrou et lancement](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Lecteur d'options Godot et menu de départ](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Scripts de vérification Godot](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Options en jeu (Échap)](prompt-08.md) — À faire — dépend de 07 — essai en jeu
- [Prompt 09 — Export Godot : données hors paquet](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Projet launcher et règles](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Launcher : options et lancement](prompt-11.md) — À faire — dépend de 10 — essai en jeu
- [Prompt 12 — Règles et documentation](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Revue du diff](prompt-13.md) — À faire — dépend de 12
- [Prompt 14 — Finalisation](prompt-14.md) — À faire — dépend de 13 — essai en jeu
