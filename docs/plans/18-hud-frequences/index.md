# Chantier « HUD des fréquences » — index

Orchestrateur : Haiku, thinking low

Objectif : un HUD bascule (touche dédiée) qui affiche en temps réel la fréquence mesurée de chaque composant (physique, lots, FFB, entrées, rendu, audio), face à sa cible, sans coût mesurable sur les boucles.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 18-hud-frequences

## Règles communes

- Worktree `../RacingGame-hud-frequences`, branche `feature/hud-frequences` tirée de `main`. Le plan 10 (fréquence FFB) est en cours en parallèle : ne pas modifier ses signatures, relire `ForceFeedbackRuntime` et `ControlsHost` avant de les toucher, merger après lui.
- Mesure : compteurs atomiques préalloués, aucune allocation, aucun verrou ajouté sur un thread temps réel ; lecture et formatage 4 fois par seconde au plus, côté thread principal.
- Le HUD ne lit que des instantanés ; aucune boucle ne dépend de lui. Masqué, il ne coûte qu'un test booléen.
- Validation : RG_ONLY puis headless complet à chaque prompt, Godot au dernier.

## Contrats figés

- [contrat-mesure.md](contrat-mesure.md) : `RateCounter`, `FrequencySnapshot`, `FrequencyRegistry`, composants et cibles.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Compteurs de fréquence](prompt-01.md) — À faire
- [Prompt 02 — Instrumentation des threads](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — HUD et touche](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Documentation, validation complète et archivage](prompt-04.md) — À faire — dépend de 03
