# Chantier « IA de course, plan 2 : perception et évitement » — index

Orchestrateur : Haiku, thinking low

Objectif : les IA voient les autres voitures (IA, et humains avec leur latence) par une vue de course construite par le serveur, se suivent à distance sûre et s'écartent d'une voiture lente ou à côté, sans se percuter, avec 31 IA dans le budget de cadence ([cadrage](../../etudes/cadrage-ia-course.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 142-ia-perception

## Règles communes

- Branche `feature/ia-perception`, partie de `feature/ia-course` (plan 141 non fusionné) ; la revue compare à `feature/ia-course`. Fusion : plan 141 d'abord.
- Sans `Tactics`, aucune vue n'est construite et la sortie reste identique au bit près : `Determinisme`, `CourseConforme`, `HoteReference`, `AiOptimalReplay` et `IaRythme` passent sans régénération.
- Aucune allocation ni entrée-sortie dans le pas ; la vue n'est écrite que par le thread du serveur, avant `CarWorld.Advance`. Repère unique : la route, décalage positif à gauche.
- Les scénarios de `contrat-scenarios.md` et leurs seuils, une fois fixés par le prompt 01, sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only`, puis `-Palier unit,architecture`. La course de 5 tours (`CourseSeizeIa`) et les paliers entiers sont réservés à la revue et à la finalisation, en arrière-plan.

## Critère de sortie et essai en jeu

- Scénarios C1 à C5, U1 à U3 et B1 à B3 : voir `contrat-scenarios.md` (seuils fixés par le prompt 01). Banc sans `AVERT` avec 31 IA à 1 000 et 2 000 Hz.
- **Essai en jeu, évitement**, à Sebring en Porsche 992 GT3 Cup, sur le sec, niveau 80 :
  - 8 puis 16 IA locales : elles roulent en peloton, se suivent sans se percuter, et il n'y a pas de carambolage au premier virage ;
  - la voiture du joueur, lente ou arrêtée sur la piste, est contournée ou suivie sans contact ;
  - le rythme reste proche de celui du plan 141 (pas de ralentissement visible).

## Contrats figés

- [contrat-vue.md](contrat-vue.md) : repère de la route, `RaceView`, `RaceViewBuilder` (humains : âge, extrapolation, incertitude), liaison aux pilotes, création et construction côté serveur.
- [contrat-planificateur.md](contrat-planificateur.md) : `TacticalPlanner` (algorithme, tables de la ligne, constantes), branchement dans `AiDriver`, cas numériques.
- [contrat-scenarios.md](contrat-scenarios.md) : mesures, scénarios C1 à C5, U1 à U3, B1 à B3 et seuils fixés par la mesure. Contrats dans leurs fichiers (voir `docs/plans/README.md`).

## Acquis

- Prompt 02 : types et tests de la vue et du planificateur écrits, puis implémentés ; les tests unitaires U1 à U3 passent (`unit`, 2026-12-23).
- Prompt 04 : `TacticalPlanner` implémenté, U3 passe.
- Prompt 05 : code des prompts 03, 05, 07 et 08 dans `main`, non validé par leurs critères (`Determinisme`, C5, C3, bancs B1 à B3).
- Prompt 06 : réglage et seuils fusionnés (`ac0814b9`), mesurés avant la physique révision 22 et non relancés depuis (`reference` interrompu) : `W` 26,4 à 28,1 s, `T_seul` 124,78 s, `C_max` 1, `V_max` 0, `L_max` 0.
- Prompt 01 : référence mesurée (`docs/mesures/ia-perception-reference.md`) ; `T_seul` 125,21 s, `W` 17,3 s sans perception, `R5`/`Rv`/`Rl` = 67/1/17 ; seuils déjà fixés (1/0/0), plus stricts que la formule, conservés.
- Prompt 01 : une course de 5 tours dure environ 24 min réelles ; empreinte C5 actuelle `1162251C…`, constante du test à traiter au prompt 05.
- Prompt 03 : vue de course conforme ; U1/U2, `Determinisme`, `AiOptimalReplay`, `IaRythme` passent sans régénération.
- Prompt 03 : références de Sebring (`b-sebring-adversaires-gt3r`, `hote-reference`) réenregistrées (`405f199c`) pour le correctif de grille `GridSpawns.Behind` de `ae1c1727`, et non pour la vue (preuve : ancien calcul rétabli, anciennes références retrouvées).
- Prompt 05 : C5 passe avec un mur extérieur sur `SyntheticStage.Oval` (9/9 à l'arrivée) ; empreinte reprise (l'ancienne était déjà périmée sans le mur). Le mur a révélé un NaN : une voiture tombée sous le terrain était vue enfoncée de 1 628 m, corrigé (`9530d0d0`).
- Prompts 06 à 08 lancés quand même : le code dont ils dépendent est en place.
- Prompt 06 (laissé « À faire ») : C2 (graines 1 à 4) et C4 passent sans changer les constantes. C1 : 1,138 pour 1,05, à cause du « joueur » du scénario (pilote historique, 145 s) que les IA à 125 s doublent mal (environ 80 % du temps perdu en `Follow` plafonné) ; joueur au pilote à la limite : 1,021, 0 contact (essai retiré). Décision de l'utilisateur : changer le joueur de C1, ou ouvrir un chantier de dépassement.
- Prompt 07 : C3 passe (humain à 100 ms) : contacts 0 avec perception contre 156 à 309 sans (`docs/mesures/ia-perception-reference.md`). `RacingGame.Physics.Tests` non revalidé à ce prompt (dépasse 15 min, machine chargée).
- Prompt 08 (laissé « À faire ») : perception sans allocation ni surcoût face à `main` (vue 481 / 750 µs par lot à 1 000 / 2 000 Hz ; `RaceViewBench` 111 µs). « Sans AVERT » non atteint à 31 IA (p99 > 1 ms), pareil sur `main` (6d073337) ; mesuré avec un éditeur Unreal ouvert.
- Prompt 09 : revue faite, une correction (`8b2502ff`, plafond nul du pilote de base) ; `CourseSeizeIa` reste à 1,144. Lu, non reproduit : `Unblock` pourrait ne jamais lever un plafond nul donné par `FollowCap` pour une voiture ni bloqueuse ni à côté (à voir au plan 145).
- Prompt 06, essai 2 : C1 reste à 1,144. Marge de couloir comptée deux fois dans `TacticalPlanner` (réel, conforme au contrat § 3), mais la corriger ne change pas C1 et dégrade R3, R5, R7 et `LesIaRoulent` : non retenu (`artifacts/ia-course-tests/prompt06-marge-couloir.patch`). `ShiftRateMps` et `PlanPeriodSeconds` aux extrêmes : sans effet. Pas de troisième essai : décision de l'utilisateur.
- Prompt 06 : C1, C2 et C4 passent depuis le plan 145 (IaCourse 13/13, 25 décembre 2026).
- Prompt 08 (abandonné à la clôture) : banc au repos du 25 décembre 2026 (48/48, 0 octet) : cadence à 31 IA non tenue (`AVERT`), peloton `AiRoster` sec 764 pas/s en série et 940 à 2 travailleurs, pluie 635, pour 1 000 ; 99e centile du lot 1,5 ms (pipeline) et 2,6 ms (avec vue) pour 1 ms.
- Prompt 10 : clôture demandée par l'utilisateur ; contrôles ciblés seulement (pas de `reference` ni d'`e2e` entiers sur la version finale) ; essais en jeu non faits.

## Prompts

- [Prompt 01 — Mesure de référence : course de 16 IA, contacts et pertes de contrôle](prompt-01.md) — Fait
- [Prompt 02 — Squelettes et tests de la vue et du planificateur](prompt-02.md) — Fait
- [Prompt 03 — Vue de course : `RaceView`, `RaceViewBuilder`, liaison aux pilotes](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Planificateur tactique : suivi et évitement](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Les IA perçoivent : `AiDriver.Tactics`, `AiRoster`, vue du serveur](prompt-05.md) — Fait — dépend de 01, 04 — essai en jeu
- [Prompt 06 — Réglage sur la course de 16 IA](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Un humain à 100 ms de latence](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Bancs : 31 IA avec perception](prompt-08.md) — Abandonné — dépend de 07
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09
