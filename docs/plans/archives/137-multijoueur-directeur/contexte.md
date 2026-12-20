# Contexte — multijoueur unifié, plan 2 : directeur de course complet

Source de la conception : [fiche de cadrage](../../etudes/cadrage-multijoueur-unifie.md), statut « décidé (C) », section « Découpage décidé » (plan 2) et décision 4 du 2026-12-20. Plan 1 : [136](../archives/136-multijoueur-unifie/index.md), sur la branche `feature/multijoueur-unifie`.

## Branche empilée

Ce plan part de `feature/multijoueur-unifie` (plan 1), qui n'est pas encore fusionné dans `main` : l'utilisateur a demandé d'écrire et de lancer les plans suivants sans attendre son essai en jeu du plan 1. La revue compare à `feature/multijoueur-unifie`, pas à `main`. La fusion se fait dans l'ordre : plan 1, puis plan 2.

## Choix de l'utilisateur (2026-12-20)

L'utilisateur a validé les propositions suivantes :

1. **Format de course** : une option « nombre de tours » dans le launcher. 0 = partie libre, comme aujourd'hui, au bit près. De 1 à 50 tours, la course a un départ arrêté avec 5 feux rouges, et les IA restent freinées jusqu'à l'extinction.
2. **Drapeaux** : vert, damier, jaune local (une voiture arrêtée devant le joueur) et bleu (une voiture qui va prendre un tour au joueur).
3. **Pénalités** : +5 s pour un départ anticipé ; +5 s tous les 3 avertissements pour limites de piste (4 roues hors piste).
4. **Fantôme du meilleur tour** : une voiture translucide en contre-la-montre, dans les deux clients.
5. **Classement affiché** : position, tour et écarts dans le HUD des deux clients, avec la tour du classement masquable.

## Décisions de découpage

- **Le mode en pipeline passe au plan 3.** Pour qu'il reste identique au bit près au mode synchrone, le monde des IA ne doit plus lire en mémoire partagée la gomme et l'eau que le joueur écrit au même pas. Il lui faut sa propre copie de la piste, et c'est ce qu'apporte le plan 3 (« piste partagée par instantanés »). Le banc du plan 1 ne réclame pas le pipeline : 584,5 µs par lot à 1 000 Hz avec 31 IA, aucun `AVERT`. Écart à signaler à l'utilisateur.
- **La mesure 5 (déterminisme entre machines) est outillée, et mesurée sous Windows seulement.** La machine de travail n'a ni WSL ni Linux. Le prompt 01 livre la commande `--determinism-report` et consigne le rapport Windows ; le rapport Linux reste à faire par l'utilisateur, avant l'écriture du plan 4.
- **Le directeur reste dans le serveur.** Le joueur reçoit le classement par la connexion (`StandingsMessage`, mémoire partagée par un pool comme `TrackEffectsPool`), jamais par lecture directe du serveur : le plan 3 sérialisera le même message.
- **Le replay hybride ne rejoue pas le classement.** Pendant un rejeu, le panneau de course est masqué ; l'enregistrement des événements de course est un ajout possible plus tard.
- **Le joueur part en tête de grille**, comme aujourd'hui (`GridSpawns.Behind`). Le choix de la place sur la grille est hors périmètre.
- **Les IA ignorent les drapeaux** : elles ne voient pas les autres voitures (question ouverte 4 de la fiche).
- **Partie libre inchangée** : avec 0 tour, ni feux, ni classement, ni retenue des IA, et les courses de référence et `hote-reference.txt` (hors champs nouveaux) restent identiques au bit près.

## Critère de sortie du plan (repris de la fiche et des choix)

- Partie libre et contre-la-montre identiques au bit près à `feature/multijoueur-unifie` : empreinte du solveur, courses de référence, `SoloIdentical`.
- Une course de 3 tours à Sebring avec 8 IA se déroule de bout en bout dans un scénario headless : feux aux pas attendus, aucune IA ne bouge avant l'extinction, tours comptés, damier, arrivée de toutes les voitures, classement final cohérent avec les pénalités.
- Aucune allocation dans le pas (`Allocations`), banc sans `AVERT` à 1 000 et 2 000 Hz avec 31 IA en course.
- **Essai en jeu** : Sebring, Porsche 992 GT3 Cup, 8 IA, 3 tours : feux, départ, classement à jour, drapeaux jaune et bleu, avertissement de limites de piste, arrivée et position finale ; puis un contre-la-montre de deux tours avec le fantôme du meilleur.

## Pré-mortem propre au plan

| Cause | Contre-mesure |
|---|---|
| La partie libre change de bits (feux, retenue, messages). | Avec 0 tour, aucun objet nouveau n'est composé ; courses de référence (`CourseConforme`) et `Determinisme` sans régénération. |
| Une IA bouge avant les feux ou part en retard. | Scénario de départ : vitesse nulle à 1 cm près jusqu'au pas vert + 1, accélération ensuite. |
| Un tour est compté deux fois ou pas du tout (ligne près de la fin de la route, recul). | Progression déroulée P et compteur monotone ; cas numériques du contrat, recul sur la ligne. |
| Les écarts affichés sautent. | Écart mesuré aux repères de 50 m, scénario à écart connu. |
| Le HUD alloue en course. | Textes écrits dans les tampons fixes, `Allocations` côté hôte. |
| Le fantôme est opaque, ou masque la voiture dans Unreal. | Matériau translucide sans ombre, essai en jeu dans les deux clients. |
| Un ancien fichier de fantôme d'une autre voiture est montré. | Empreintes du véhicule et du circuit vérifiées au chargement, test de refus. |
