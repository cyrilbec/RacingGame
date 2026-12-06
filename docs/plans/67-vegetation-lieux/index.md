# Chantier « vegetation-lieux » — index

Orchestrateur : Haiku, thinking low

Objectif : la végétation de Long Beach (Californie) et de Road Atlanta (Géorgie, Piémont) est celle des lieux réels, avec huit nouvelles essences ; Daytona et Sebring sont ramenés à leur flore. Un contrôle (`check_flore.py`) l'impose et le skill `import-circuit` l'utilise.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 67-vegetation-lieux

## Règles communes

- Branche `feature/vegetation-lieux`, un seul Blender et un seul Godot à la fois : les prompts 03 à 10 se suivent.
- Aucune planche ni capture ouverte (consigne de l'utilisateur) : contrôles chiffrés, l'utilisateur juge en jeu.
- `species.json` : ajouts à la fin, jamais de réordonnancement (le plan 66 y ajoute aussi trois essences : en cas de conflit, garder les deux blocs ; les GLB déjà construits ne se régénèrent pas).
- Les GLB ne sont pas versionnés : rangés au magasin par `sync-assets.ps1 -Collect`. Rien vers `main` avant la finalisation.
- Validation : exception à `AGENTS.md` : scénarios ciblés (tests Python, `verify-vegetation.ps1`) à chaque prompt ; suite headless complète et `verify-quick.ps1` au dernier prompt.

## Contrats figés

- [contrat-essences.md](contrat-essences.md) : dimensions, budgets et déroulé de création d'une essence (prompts 03 à 10).
- [contrat-lieux.md](contrat-lieux.md) : essences autorisées par circuit, règles de remplacement, interface de `remap_species.py` et `check_flore.py` (prompts 11 à 14).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Photos de référence, Californie](prompt-01.md) — À faire — vague 1, parallélisable
- [Prompt 02 — Photos de référence, Géorgie](prompt-02.md) — À faire — vague 1, parallélisable
- [Prompt 11 — Tests de la flore et du remplacement](prompt-11.md) — À faire — vague 1, parallélisable
- [Prompt 12 — Outils : contrôle de la flore et remplacement](prompt-12.md) — À faire — dépend de 11
- [Prompt 03 — Palmier des Canaries](prompt-03.md) — À faire — dépend de 01
- [Prompt 04 — Ficus](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Jacaranda](prompt-05.md) — À faire — dépend de 04 — essai en jeu
- [Prompt 06 — Eucalyptus](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Pin à encens](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Tulipier de Virginie](prompt-08.md) — À faire — dépend de 07 — essai en jeu
- [Prompt 09 — Liquidambar](prompt-09.md) — À faire — dépend de 08 — essai en jeu
- [Prompt 10 — Caryer](prompt-10.md) — À faire — dépend de 09 — essai en jeu
- [Prompt 13 — Daytona, Sebring et Long Beach](prompt-13.md) — À faire — dépend de 06, 10, 12 — essai en jeu
- [Prompt 14 — Road Atlanta](prompt-14.md) — À faire — dépend de 13 — essai en jeu
- [Prompt 15 — Finalisation](prompt-15.md) — À faire — dépend de 14
