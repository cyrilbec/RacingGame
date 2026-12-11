# Chantier « Pilote physique GT3 » — index

Orchestrateur : Haiku, thinking low

Objectif : Qualifier le nouveau couple suspension–pneu en GT3 R à Sebring derrière une option de manifeste réversible.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 108-pilote-physique-gt3

## Règles communes

- Prérequis : plan 107 terminé, contrats de calcul figés et joints aux prompts concernés.
- Mode historique par défaut, sélection par voiture à la composition.
- Contrôles ciblés par RG_ONLY aux prompts intermédiaires, validation complète à la finalisation.
- Mode chantier (`docs/regles-agents.md`, « Scénarios et seuils ») : ouvert par le premier prompt de calibrage, refermé par la finalisation ; chaque prompt de calibrage tient les cibles `targets/<véhicule>.json` de ses voitures.

## Contrats figés

- [contrat-pilote.md](contrat-pilote.md) — Préservation de l’historique, interfaces de pas et acceptation.

## Acquis

- Aucun prompt fait pour l’instant.

## Prompts

- [Prompt 01 — Écrire les scénarios du pilote](prompt-01.md) — À faire
- [Prompt 02 — Brancher le modèle par manifeste](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Intégrer la verticale et l’assiette](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Intégrer les efforts tangentiels](prompt-04.md) — À faire — dépend de 03
- [Prompt 09 — Construire les bancs de séparation](prompt-09.md) — À faire — dépend de 03, 04
- [Prompt 05 — Coupler la direction mécanique](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Calibrer et qualifier le pilote](prompt-06.md) — À faire — dépend de 05, 09 — essai en jeu
- [Prompt 07 — Revoir la physique du pilote](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finaliser le pilote](prompt-08.md) — À faire — dépend de 07
