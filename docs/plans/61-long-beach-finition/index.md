# Chantier « long-beach-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : porter Long Beach à la qualité graphique maximale (palmiers, murs, grillages, chaussée, façades, eau, parcs, public, ponts), vibreurs sentis au volant, au moins 60 images/s en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 61-long-beach-finition

## Règles communes

- À lancer après la fusion du plan 60 dans `main` (contrôlé au prompt 01). Client Godot seul.
- Validation : exception à `AGENTS.md` (consigne utilisateur) : jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt ; contrôles ciblés nommés.
- Un prompt à la fois. GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree ; mod en lecture seule.
- Ressources générées ou CC0 (`SOURCES.md`) ; photos de référence hors git. Les autres circuits ne changent pas.
- Aucune fusion vers `main` avant l'essai en jeu final de l'utilisateur.

## Contrats figés

- [contrat-budget.md](contrat-budget.md) : worktree, captures, budget GPU, vues.
- [contrat-outils.md](contrat-outils.md) : outils hérités du plan 60 et règles de placement.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Base après le plan 60 et photos](prompt-01.md) — À faire
- [Prompt 02 — Vues et mesure de référence](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Palmiers : washingtonia HD](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Gains de performance avant ajouts](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Mobilier urbain instancié](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Murs béton](prompt-06.md) — À faire — dépend de 04
- [Prompt 07 — Grillages et bannières](prompt-07.md) — À faire — dépend de 04
- [Prompt 08 — Chaussée de ville](prompt-08.md) — À faire — dépend de 04
- [Prompt 09 — Vibreurs à dents](prompt-09.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 10 — Pneus aux échappatoires](prompt-10.md) — À faire — dépend de 03
- [Prompt 11 — Façades et vitrages](prompt-11.md) — À faire — dépend de 04
- [Prompt 12 — Point visuel de mi-plan](prompt-12.md) — À faire — dépend de 05, 06, 07, 08, 10, 11 — essai en jeu
- [Prompt 13 — Marina et fontaine](prompt-13.md) — À faire — dépend de 12
- [Prompt 14 — Parcs, sols et massifs](prompt-14.md) — À faire — dépend de 12
- [Prompt 15 — Horizon de la ville](prompt-15.md) — À faire — dépend de 12
- [Prompt 16 — Tribunes, public et paddock](prompt-16.md) — À faire — dépend de 12 — essai en jeu
- [Prompt 17 — Passages sous les ponts](prompt-17.md) — À faire — dépend de 12
- [Prompt 18 — Preuves et performance](prompt-18.md) — À faire — dépend de 09, 13, 14, 15, 16, 17
- [Prompt 19 — Revue](prompt-19.md) — À faire — dépend de 18
- [Prompt 20 — Finalisation et essai en jeu](prompt-20.md) — À faire — dépend de 19 — essai en jeu
