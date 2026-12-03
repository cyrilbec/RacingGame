# Chantier « Launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : options de partie décrites par un catalogue dans `RacingGame.Host`, affichées par un lecteur générique (menu de départ et Échap dans Godot, launcher Avalonia) ; démarrage de Godot ou d'Unreal par une requête de session ; réglages par moteur et données hors du moteur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 25-launcher

## Règles communes

- Branche `feature/launcher` tirée de `main` à jour. Noms de l'hôte : ceux des contrats (recalés le 2026-12-03), jamais réinventés.
- Toute règle d'option (bornes, défaut, visibilité, persistance) est dans `OptionCatalog` ; Godot et le launcher n'affichent que `Descriptors` et `GetState`. Bornes et défauts référencés depuis les constantes existantes, jamais recopiés.
- Hors périmètre : commandes, profils, FFB (plan 23 à venir ; `ControlsScreen`, `ForceFeedbackPanel` intouchés) ; solveur, IA et empreinte ; canal entre processus ; panneau d'options en jeu dans Unreal.
- Godot et Unreal doivent pouvoir tourner en même temps : aucun fichier de réglages écrit par les deux (un dossier par moteur).
- Validation : exception au règlement de `AGENTS.md` : prompts 16 et 17 validés par leurs outils (Unreal, scripts Godot) ; essais en jeu aux prompts 06, 08, 11, 16, 18.

## Contrats figés

- [contrat-options.md](contrat-options.md) : types, API de `OptionCatalog`, table des options, lecteurs.
- [contrat-session.md](contrat-session.md) : `HostPaths` (dossier par moteur), migration, `SessionRequest`, `--session`, verrou, `EngineLaunch`, scénarios.
- [contrat-launcher.md](contrat-launcher.md) : projet Avalonia, règles d'architecture, fenêtre, choix du moteur.
- [contrat-natif.md](contrat-natif.md) : API C version 2 (`session_path`, `rg_host_render_quality`), dossier et verrou de l'hôte natif, client Unreal.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Relevé des sources d'options](prompt-01.md) — À faire
- [Prompt 02 — Scénarios « options » et surface vide](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Dossier utilisateur et contenu hors moteur](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Catalogue d'options](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Requête de session, verrou et lancement](prompt-05.md) — À faire — dépend de 04
- [Prompt 15 — Hôte natif : requête de session, dossier Unreal, verrou](prompt-15.md) — À faire — dépend de 05
- [Prompt 16 — Client Unreal : `-session=` et qualité de rendu](prompt-16.md) — À faire — dépend de 15 — essai en jeu
- [Prompt 06 — Lecteur d'options Godot et menu de départ](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Scripts de vérification Godot](prompt-07.md) — À faire — dépend de 06
- [Prompt 17 — Scripts d'outils Godot et retrait de l'ancien menu](prompt-17.md) — À faire — dépend de 07
- [Prompt 08 — Options en jeu (Échap)](prompt-08.md) — À faire — dépend de 17 — essai en jeu
- [Prompt 09 — Export Godot : données hors paquet](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Projet launcher et règles](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Launcher : options et lancement](prompt-11.md) — À faire — dépend de 10 — essai en jeu
- [Prompt 18 — Launcher : profil Unreal et parties simultanées](prompt-18.md) — À faire — dépend de 11, 16 — essai en jeu
- [Prompt 12 — Règles et documentation](prompt-12.md) — À faire — dépend de 18
- [Prompt 13 — Revue du diff](prompt-13.md) — À faire — dépend de 12
- [Prompt 14 — Finalisation](prompt-14.md) — À faire — dépend de 13 — essai en jeu
