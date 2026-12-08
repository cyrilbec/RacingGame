# Chantier « perf-graphique » — index

Orchestrateur : Haiku, thinking low

Objectif : afficher, en option, les performances graphiques de chaque client (temps d'image, FPS, temps CPU/GPU quand le moteur les expose), activable depuis le lanceur, désactivé par défaut. Détail dans `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 93-perf-graphique

## Règles communes

- Le client ne lit que `RacingGame.Host.Contract` ; la mesure se fait dans le client, sans nouveau membre de contrat hôte autre que l'option.
- Option : groupe `render`, clé `render.perf_overlay`, défaut désactivé. Pas de raccourci en jeu.
- Validation : `RG_ONLY` puis `dotnet build` de la solution touchée à chaque prompt ; suite headless complète et `verify-quick -HeadlessOnly` au dernier prompt. Pas de test Godot ni Unreal par les agents ; le rendu se valide à l'œil par l'utilisateur, sans capture d'écran.

## Contrats figés

- [contrat-overlay.md](contrat-overlay.md) : clé d'option, valeurs, champs affichés et leurs unités. Lu par les prompts 01, 02 et 03.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Option du lanceur et transmission aux clients](prompt-01.md) — À faire
- [Prompt 02 — Overlay Godot](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Overlay Unreal](prompt-03.md) — À faire — dépend de 01
- [Prompt 04 — Finalisation](prompt-04.md) — À faire — dépend de 02, 03
