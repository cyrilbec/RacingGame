# Chantier « unreal-contrat-natif » — index

Orchestrateur : Haiku, thinking low

Objectif : le client Unreal applique les vues publiées par l'hôte depuis le plan 68 (HUD, écrans, surface, météo, émissions, caméras) et perd les règles qu'il recopiait de Godot. Aucune nouvelle version d'API.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 70-unreal-contrat-natif

## Règles communes

- Démarre après la fusion du plan 68 dans `main` (rebase au prompt 01). Une seule instance d'Unreal à la fois.
- Le client applique, il ne calcule pas : toute donnée manquante se signale `Bloqué (contrat : …)`, elle ne se recalcule pas dans le client.
- Rien sous `Content/` n'est commité ; aucune capture ouverte, l'utilisateur juge à l'œil en jeu.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt : `build.ps1` et `test.ps1` ; suite complète et `verify-quick.ps1 -Client all` au prompt 05.

## Contrats figés

- [contrat-bascule.md](contrat-bascule.md) : code Unreal à remplacer, champ de vue à lire, ce que le client garde.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — HUD et écrans de bord sur les vues](prompt-01.md) — À faire — essai en jeu
- [Prompt 02 — Surface, film d'eau, météo et pluie sur les vues](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — Émissions et gerbes sur les vues](prompt-03.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 04 — Caméras de rejeu, capot et arrière par l'hôte](prompt-04.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 02, 03, 04
