# Chantier « Launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : les clients Godot et Unreal ne font que l'image ; toute l'interface (partie, options, commandes, retour de force, pause) est dans un launcher Avalonia relié au jeu par un tube ; l'hôte lit clavier, volant et compose FMOD ; contenu commun dans `content/`, clients dans `src/clients/`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 25-launcher

## Règles communes

- Branche `feature/launcher` tirée de `main` à jour. Noms de l'hôte : ceux des contrats, jamais réinventés.
- Toute règle (bornes, défaut, visibilité, persistance, capture, pause) est dans `Host` ; launcher et moteurs n'affichent que ce que `Host` publie. Bornes et défauts référencés, jamais recopiés.
- Godot et Unreal doivent pouvoir tourner en même temps : un dossier de réglages par moteur, un seul écrivain à la fois (verrou passé par le lien).
- Hors périmètre : solveur, IA, empreinte ; hôte hors processus ; second écran ; module C++ Unreal.
- Validation : exception au règlement de `AGENTS.md` : prompts 01, 14, 22 validés par leurs outils (matériel, scripts Godot, Unreal) ; essais en jeu aux prompts 01, 13, 16 à 20, 22.

## Contrats figés

- [contrat-options.md](contrat-options.md) : `OptionCatalog`, table des options (dont `ffb`, `render.display`), lecteur du launcher.
- [contrat-session.md](contrat-session.md) : `HostPaths`, migration, `SessionRequest`, `--session`, verrou passé, `EngineLaunch`.
- [contrat-lien.md](contrat-lien.md) : tube jeu ↔ launcher, messages, `WindowFocus`, pause de l'hôte, Échap.
- [contrat-entrees.md](contrat-entrees.md) : `KeyboardPoller`, table des touches, focus lu par l'hôte.
- [contrat-controles.md](contrat-controles.md) : `HostControls`, lectures de présentation, télémétrie FFB.
- [contrat-launcher.md](contrat-launcher.md) : projet Avalonia, règles, pages, lancement et pause.
- [contrat-natif.md](contrat-natif.md) : API C version 2 et client Unreal.
- [contrat-rangement.md](contrat-rangement.md) : `content/`, `src/clients/`, outils par moteur, export Godot.
- [contrat-documentation.md](contrat-documentation.md) : règles d'architecture et leurs contrôles, documents à mettre à jour.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Essai matériel : premier plan, volant et jonction](prompt-01.md) — À faire — essai en jeu
- [Prompt 02 — Relevé des sources](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Scénarios « options : » et surfaces vides](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Scénarios « lien : », « entrées : », « contrôles : » et surfaces vides](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Dossier utilisateur et contenu hors moteur](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Catalogue d'options](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Requête de session, verrou passé et lancement](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Lien et pause dans l'hôte](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Clavier et focus lus par l'hôte](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Commandes dans l'hôte : périphériques, profils, liaisons, calibration](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Retour de force et lectures de présentation par l'hôte](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — FMOD composé par l'hôte](prompt-12.md) — À faire — dépend de 11
- [Prompt 13 — Godot : démarrage sans menu](prompt-13.md) — À faire — dépend de 12 — essai en jeu
- [Prompt 14 — Scripts Godot sur SessionSetup et retrait de l'ancien menu](prompt-14.md) — À faire — dépend de 13
- [Prompt 15 — Projet launcher et règles](prompt-15.md) — À faire — dépend de 14
- [Prompt 16 — Launcher : page Partie, lancement, deux moteurs](prompt-16.md) — À faire — dépend de 15 — essai en jeu
- [Prompt 17 — Launcher : page Commandes](prompt-17.md) — À faire — dépend de 16 — essai en jeu
- [Prompt 18 — Launcher : page Retour de force](prompt-18.md) — À faire — dépend de 17 — essai en jeu
- [Prompt 19 — Launcher : pause en jeu](prompt-19.md) — À faire — dépend de 18 — essai en jeu
- [Prompt 20 — Godot réduit à l'image](prompt-20.md) — À faire — dépend de 19 — essai en jeu
- [Prompt 21 — API C version 2](prompt-21.md) — À faire — dépend de 20
- [Prompt 22 — Client Unreal : session, lien, affichage, sans clavier](prompt-22.md) — À faire — dépend de 21 — essai en jeu
- [Prompt 23 — Contenu commun dans content/](prompt-23.md) — À faire — dépend de 22
- [Prompt 24 — Clients déplacés et renommés](prompt-24.md) — À faire — dépend de 23
- [Prompt 25 — Outils rangés par moteur et vérification par client](prompt-25.md) — À faire — dépend de 24
- [Prompt 26 — Export Godot : données hors paquet](prompt-26.md) — À faire — dépend de 25
- [Prompt 27 — Documentation et contraintes d'architecture](prompt-27.md) — À faire — dépend de 26
- [Prompt 28 — Revue du diff](prompt-28.md) — À faire — dépend de 27
- [Prompt 29 — Finalisation](prompt-29.md) — À faire — dépend de 28 — essai en jeu
