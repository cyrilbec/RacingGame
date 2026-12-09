# Chantier « caméra de conduite » — index

Orchestrateur : Haiku, thinking low

Objectif : les caméras de conduite transmettent bosses, chocs, freinages et sauts à partir des accélérations de la caisse.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 101-camera-conduite

## Règles communes

- Aucun aléa ni effet synthétique : tout mouvement vient de la force spécifique de la caisse (repère ISO : +X avant, +Y gauche, +Z haut).
- Intensité = réglage existant `ViewMotionPercent / 100` ; à 0, les poses sont celles d'avant le chantier.
- Aucun client ni contrat de frontière modifié ; aucune allocation par image.
- Validation : `RG_ONLY` à chaque prompt ; suite complète au dernier.

## Contrats figés

- [contrat-mouvement.md](contrat-mouvement.md) : `CameraMotion`, formules, application dans `CameraRig`, cas de référence.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Scénarios et squelette](prompt-01.md) — À faire
- [Prompt 02 — Calcul du mouvement](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Application et branchement](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Finalisation](prompt-04.md) — À faire — dépend de 03
