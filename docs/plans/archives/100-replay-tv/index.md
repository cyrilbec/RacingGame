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

- Postes et route (`RacingGame.Frontend/Camera/Replay/`), visibilité par les arbres ; cas de référence dans `contrat-postes.md`.
- Poses des six plans (`ReplayShotKind`) et montage `ReplayEditor` ; cas de référence dans `contrat-plans.md`.
- Branchement dans `CameraDirector`, clients Godot (`--replay-cams`) et Unreal (`-rgreplaycams=1`), scénario hôte « replay tv : hôte ».
- Documentation des caméras de rejeu mise à jour (READMEs Godot et Unreal) ; validations à lancer (voir compte rendu du prompt 05).

## Prompts

- [Prompt 01 — Scénarios et squelettes](prompt-01.md) — Fait
- [Prompt 02 — Postes et visibilité](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Poses et montage](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Branchement dans l'hôte et les clients](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 04
