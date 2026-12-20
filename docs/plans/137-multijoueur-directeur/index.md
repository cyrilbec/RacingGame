# Chantier « multijoueur unifié, plan 2 : directeur de course complet » — index

Orchestrateur : Haiku, thinking low

Objectif : des courses en tours avec départ arrêté à 5 feux, classement en direct et final, drapeaux et pénalités, affichés dans le HUD des deux clients ; le fantôme du meilleur tour en contre-la-montre ; les mesures 4 et 5 de la fiche. La partie libre reste identique au bit près ([cadrage](../etudes/cadrage-multijoueur-unifie.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 137-multijoueur-directeur

## Règles communes

- Branche `feature/multijoueur-directeur`, empilée sur `feature/multijoueur-unifie` (plan 1, non fusionné) : la revue compare à cette branche.
- Avec 0 tour (partie libre), la simulation est identique au bit près : `CourseConforme` et `Determinisme` passent sans régénération.
- Aucune allocation ni verrou dans le pas, ni allocation par `Tick` (hors fichier du fantôme). La course vit dans le serveur, reçue par la connexion ; les clients ne font que dessiner `FrameView`.
- Les tests des contrats et `CourseTroisToursScenarios` (après le prompt 04) sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only` puis `-Palier unit,architecture`. Paliers entiers `reference` et `e2e` à la finalisation.

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) : coût du rollback, rapport de déterminisme entre machines.
- [contrat-directeur.md](contrat-directeur.md) : format, phases, feux, retenue des IA, progression, classement, arrivée, pénalités, drapeaux, message de classement.
- [contrat-affichage.md](contrat-affichage.md) : statut de course dans la session, textes du HUD, `FrameView.Race`, disposition des clients.
- [contrat-fantome.md](contrat-fantome.md) : trace, fichier, lecture, `FrameView.Ghost`, rendu translucide.

## Acquis

## Prompts

- [Prompt 01 — Mesures 4 et 5](prompt-01.md) — À faire
- [Prompt 02 — Format, phases, feux et retenue des IA](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Progression, tours, arrivée et classement](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Pénalités, drapeaux et course de trois tours](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Statut de course dans la session et textes du HUD](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Affichage de la course dans les deux clients](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Fantôme : trace, fichier et lecture dans l'hôte](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Fantôme : rendu translucide dans les deux clients](prompt-08.md) — À faire — dépend de 07 — essai en jeu
- [Prompt 09 — Revue](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu

## Critère de sortie

Repris de [contexte.md](contexte.md), « Critère de sortie du plan » : partie libre identique au bit près ; course headless de 3 tours avec 8 IA complète et cohérente ; 0 allocation, banc sans `AVERT` ; essai en jeu de la course et du fantôme dans les deux clients.
