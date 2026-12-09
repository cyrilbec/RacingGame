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

- Squelette `CameraMotion` et scénarios de référence (prompt 01, `45985e45`).
- Calcul du mouvement `CameraMotion` (prompt 02, `74a423ca`).
- Application dans `CameraRig` et alimentation par l'hôte (prompt 03, `9df8060a`) ; essai en jeu à faire.
- Documentation : le réglage « mouvements de vue » règle aussi secousses et poursuite (`docs/ARCHITECTURE.md`).

## Prompts

- [Prompt 01 — Scénarios et squelette](prompt-01.md) — Fait
- [Prompt 02 — Calcul du mouvement](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Application et branchement](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Finalisation](prompt-04.md) — Fait — dépend de 03
