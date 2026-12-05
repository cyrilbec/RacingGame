# Chantier « headless déterministe » — index

Orchestrateur : aucun (un agent unique et autonome exécute le seul prompt et délègue à sa guise)

Objectif : à commit identique, la suite headless rend les mêmes verdicts sur toute machine et sous toute charge, et va nettement plus vite.

## Prompt de lancement (à coller dans une nouvelle session Opus, effort high, ouverte sur le worktree RacingGame-headless)

> Lis docs/plans/56-headless-deterministe/index.md puis exécute prompt-01.md en autonomie complète, jusqu'à ses critères de sortie.

## Règles communes

- Tout le travail dans `C:\Projets\RacingGame-headless` (branche `feature/headless-deterministe`), par chemins absolus ; aucun push, aucun merge.
- Les règles du projet sur les tests peuvent évoluer, dans les limites de `contrat-objectifs.md` ; elles l'emportent sur `AGENTS.md` pour ce chantier.
- Sous-agents autorisés ; commits intermédiaires à chemins explicites.

## Contrats figés

- [contrat-objectifs.md](contrat-objectifs.md) : définition, critères de sortie, garde-fous, décisions préautorisées.
- [contrat-constats.md](contrat-constats.md) : relevés de départ dans le code, à vérifier.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Suite headless déterministe et efficiente](prompt-01.md) — À faire
