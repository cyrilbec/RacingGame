# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- **Objectif** : documentation générale, contrôles d'ensemble, préparation de l'essai en jeu et archivage. Aucune nouvelle fonctionnalité. Une correction de code délicate est confiée à un sous-agent `sonnet` demandé explicitement.
- **Documentation** :
  - `docs/ARCHITECTURE.md` : « Threads » (le serveur local avance dans le thread de simulation), « Couplages à surveiller » et « Points d'extension » (adversaires par `RaceServer`) ;
  - `src/RacingGame.Session/README.md` et `src/RacingGame.Host/README.md` (composition par `LocalRaceComposer`) ;
  - la fiche [cadrage](../../etudes/cadrage-multijoueur-unifie.md) : sous « Plan 1 », les résultats des mesures 1 à 3, avec les chiffres pris dans « Acquis ».
- **Contrôles**, chacun lancé une fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` ;
  - `-Palier e2e` (l'hôte et le rejeu sont touchés) ;
  - le banc, sur une machine au repos et en session locale (`SESSIONNAME`) : `-Palier bench -Only RealtimeAdversaire`, `-Only RealtimeBench` et `-Only ReplayHybrideTaille`. Comparer à la mesure 3 selon le critère du contrat, et signaler tout `AVERT`.
- **Essai en jeu**, à préparer pour l'utilisateur sans le lancer soi-même : Sebring, `porsche_992_gt3_cup` et 8 adversaires choisis dans le launcher.
  - Pousser une IA par l'arrière, puis la percuter sur le côté en courbe : aucun rebond, accrochage ni téléportation perceptible, et aucune saccade des IA. Le chrono s'affiche.
  - Contre-la-montre sans adversaire : ressenti inchangé.
  - Revoir ensuite le dernier replay : les IA y sont, et la voiture du joueur suit la même trajectoire.
- **Archivage** :
  - `python -I tools/check_plans.py` sans erreur ;
  - `git mv` du dossier vers `docs/plans/archives/` ;
  - liens corrigés, dont la ligne « Plan 1 » de la fiche ;
  - commit.
- **Critère de sortie** :
  - les contrôles passent ;
  - les vérifications non faites sont listées dans le compte rendu, en particulier l'essai en jeu et le banc, si la machine n'était pas au repos.
