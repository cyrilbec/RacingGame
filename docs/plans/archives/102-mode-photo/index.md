# Chantier « mode photo » — index

Orchestrateur : Haiku, thinking low

Objectif : en jeu ou en replay, mettre en pause, cadrer avec la caméra libre, régler focale, ouverture et exposition, enregistrer un PNG sans HUD.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 102-mode-photo

## Règles communes

- L'état et l'optique vivent dans l'hôte ; les clients lisent `view.Photo`, appliquent et capturent.
- La pause passe par `PauseArbiter`. Quitter le mode photo rétablit vue, pause et champ d'avant.
- Validation : `RG_ONLY` à chaque prompt ; suite complète au dernier.

## Contrats figés

- [contrat-optique.md](contrat-optique.md) : formules, état, cas de référence.
- [contrat-frontiere.md](contrat-frontiere.md) : `PhotoView`, touches, comportement de l'hôte et des clients.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Scénarios et squelette de l'optique](prompt-01.md) — À faire
- [Prompt 02 — Optique et état](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Hôte, frontière et touches](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Client Godot](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Client Unreal](prompt-05.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 04, 05
