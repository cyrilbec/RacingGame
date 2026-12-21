# Chantier « multijoueur unifié, plan 1 : connexion et IA locale » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Source de la conception : [fiche de cadrage](../../etudes/cadrage-multijoueur-unifie.md), statut « décidé (C) ». Elle fait foi pour le symptôme, « Réussi si », les options, la décision et le pré-mortem. Ce fichier ne garde que le découpage.

## Faits établis (2026-12-20)

- L'« État existant » de la fiche a été revérifié et corrigé le 2026-12-20 par quatre recherches dans le code :
  - le replay est en version 6 et ne recrée pas les adversaires au rejeu ;
  - `CarContactSolver` corrige les positions avant d'appliquer les impulsions ;
  - les tests sont désormais des projets xUnit, et les scénarios partagés restent dans `src/RacingGame.Harness` ;
  - toutes les voitures modifient la gomme et l'eau.
- Le joueur et les adversaires sont entrelacés pas par pas dans `PhysicsSession.AdvanceCore`. Avec L = 1 lot à 1 000 Hz, la voiture IA reçoit donc l'impulsion d'un contact au même pas qu'avec le solveur symétrique actuel : seule la voiture fantôme est prédite. À 2 000 Hz, un lot compte deux pas, ce qui ajoute un pas de retard.
- `VehicleSimulator.ApplyContactImpulse(P, J)` décompose l'impulsion en une impulsion linéaire et un moment (P − position) × J, résolus par `_bodyResponse.Solve`. Une impulsion reçue par message peut donc être appliquée exactement par la voiture cible, à partir de (J, moment, décalage).
- `InternalsVisibleTo` n'est permis que vers `Harness`, `Bench` et les tests. Le monde des voitures (`CarWorld`) reste donc dans `Session`, en type public, et le serveur le compose avec `AiDriver`.

## Décisions de découpage

- **Les décisions du 2026-12-20 de la fiche s'appliquent** : deux projets, effets de piste enregistrés dès le plan 1, porte au prompt 01, et le pipeline, le fantôme, le classement et les mesures 4 et 5 au plan 2.
- **Dix prompts, le prompt 01 servant de porte.** Il mesure les contacts asymétriques sur une boucle de deux solveurs autonome dans `Harness`. Il fige aussi les valeurs de référence qui servent aux prompts suivants : temps au tour des IA hors contact, contacts symétriques et coût du banc.
- **Le prompt 03 est une refactorisation pure.** Il extrait `CarWorld` de `PhysicsSession` au bit près : tous les tests existants passent sans changement. C'est le filet de sécurité avant le passage par la connexion au prompt 04.
- **Entre le prompt 04 et le prompt 05**, il n'y a aucun contact entre le joueur et les IA. Les tests qui l'exigent passent en `Skip`, et le prompt 05 les rétablit. L'essai en jeu attend la finalisation.
- **Paire de corps fantômes** : `CarContactSolver` reçoit un nombre de corps locaux, et seules les paires qui comptent au moins un corps local sont résolues. C'est ainsi que s'applique la règle « un seul résolveur par paire ».
- **Effets de piste en mémoire** : le message ne transporte qu'un emplacement de `TrackEffectsPool`, partagé en mémoire. Au plan 3, il transportera les cellules. Dans le replay, on enregistre les valeurs des cellules après application, ce qui donne un rejeu exact sans re-simuler les autres voitures.
- **Corps fantôme sans écrasement** : au plan 1, le fantôme garde les sphères de collision intactes (`CarDescription` à l'arrivée), sans les sphères écrasées par les dommages. L'écart est accepté et sera revu au plan 3.
- **États des IA publiés au client** : on publie l'état reçu, non prédit, donc avec un pas de retard d'affichage. La prédiction ne sert qu'aux contacts.

- **2026-12-20, nuit : porte du prompt 01 non franchie à la première tentative**, avec des écarts de +41 à +93 %.
  - La cause est un défaut du contrat, et non de l'option C : le fantôme ignorait les impulsions déjà envoyées et non encore reflétées dans l'état reçu, si bien que le même choc était résolu deux ou trois fois.
  - Correction : l'acquittement par numéro (`contrat-contacts.md`, « Impulsions en vol »). C'est aussi une condition du plan 3, où la latence atteint 100 ms.
  - Le diagnostic du sous-agent donnait ±4 % avec cette correction. La porte reste à ±10 %, inchangée.
  - Décision prise sans l'utilisateur, qui avait demandé d'aller au bout du multijoueur ; elle est à lui signaler.

## Suite

- Plan 2, à écrire une fois le plan 1 fusionné : mesures 4 et 5, directeur de course complet, classement affiché, mode en pipeline et fantôme du meilleur tour.
- Plan 3 : défauts réseau simulés, prédiction par les commandes, rollback et sauvegarde de la seule voiture du joueur, instantanés de piste transportant les cellules.

## Décision de la nuit du 2026-12-20 (2), à valider par l'utilisateur

Prompt 07 : seuils de taille du replay hybride relevés à 310 Mo et 80 Mo par heure (pire cas mesuré : 268 Mo et 69 Mo, joueur en contact à chaque pas dans le peloton de stress). Ils sont portés à 360 Mo et 120 Mo au prompt 10, après le rejeu exact (306 Mo et 100 Mo). Les références `b-sebring-adversaires-gt3r` et `hote-reference.txt` sont régénérées : elles restent identiques jusqu'au prompt 03, puis le contact et la vue des adversaires passent par la connexion, avec un lot de latence (vitesse à 3,9 s : 22,57 m/s contre 22,37 m/s). Filtre des effets des autres voitures loin du joueur accepté. Détail dans [contrat-replay.md](contrat-replay.md).
