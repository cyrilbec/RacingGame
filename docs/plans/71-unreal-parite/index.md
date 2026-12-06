# Chantier « unreal-parite » — index

Orchestrateur : Haiku, thinking low

Objectif : le client Unreal atteint le niveau de Godot fonction par fonction (HUD FFB, suspensions, écrans amg et generic, pneus, porte-clés, sol, bord de piste, rubans, abri de pluie, vue, adversaires), sur des données publiées par l'hôte (FrameView 12, API 16).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 71-unreal-parite

## Règles communes

- Démarre après la fusion des plans 69 et 70 (rebase au prompt 01). Une seule instance d'Unreal à la fois.
- Le client applique, il ne calcule pas : une donnée manquante s'ajoute au contrat de l'hôte (`Bloqué (contrat : …)`), jamais dans le client.
- Chaque effet coûteux ajouté garde un interrupteur, actif par défaut. Rien sous `Content/` n'est commité ; aucune capture ouverte.
- Validation : exception au règlement de `AGENTS.md` ; prompts hôte : `RG_ONLY` ; prompts Unreal : `build.ps1` et `test.ps1` ; banc, suite complète et `verify-quick.ps1 -Client all` au prompt 10.

## Contrats figés

- [contrat-publication.md](contrat-publication.md) : données nouvelles publiées par l'hôte, versions.
- [contrat-portage.md](contrat-portage.md) : fonction par fonction, source Godot, données, cible Unreal.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Vues vides, versions et scénarios (en échec)](prompt-01.md) — À faire
- [Prompt 02 — L'hôte publie, Godot lit](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — HUD Unreal : télémétrie FFB, suspensions, rejeu](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Écrans amg et generic](prompt-04.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 05 — Déformation des pneus et porte-clés](prompt-05.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 06 — Herbe écrasée, ornières et bas-côtés](prompt-06.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 07 — Bord de piste, débris, rubans, abri de pluie](prompt-07.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 08 — Tête, mouvements de vue et rétroviseurs](prompt-08.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 09 — Adversaires : surface et dégâts](prompt-09.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 03, 04, 05, 06, 07, 08, 09
