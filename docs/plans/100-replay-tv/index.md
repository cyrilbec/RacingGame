# Chantier « replay TV » — index

Orchestrateur : Haiku, thinking low

Objectif : un replay réalisé comme une retransmission : postes aux virages, plans ras du sol, hélicoptère et roue, montage selon l'action.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 100-replay-tv

## Règles communes

- Logique pure dans `src/RacingGame.Frontend/Camera/Replay/` ; `CameraDirector` ne fait que la brancher. Repère ISO 8855 (+X avant, +Y gauche, +Z haut), mètres, FOV vertical en degrés.
- Sans route ou sans poste, `CameraDirector` garde son comportement actuel ; ne pas modifier `FrontierePresentationScenarios.Cameras` ni ses valeurs.
- Aucune allocation par image dans `Update` et le calcul des poses. Aucun aléa.
- Validation : scénarios ciblés `RG_ONLY` à chaque prompt ; suite complète au dernier.

## Contrats figés

- [contrat-postes.md](contrat-postes.md) : route, placement des postes, visibilité, cas de référence.
- [contrat-plans.md](contrat-plans.md) : poses des plans et règles de montage, cas de référence.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Scénarios et squelettes](prompt-01.md) — À faire
- [Prompt 02 — Postes et visibilité](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Poses et montage](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Branchement dans l'hôte et les clients](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 04
