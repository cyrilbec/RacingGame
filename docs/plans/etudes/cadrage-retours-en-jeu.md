# Cadrage : retours depuis le jeu (étape 1, bouton et dossier)

**Statut** : décidé (B), implémentation directe sans plan
**Date** : 2026-12-24

## Symptôme

Le jeu est développé par des agents qui ne sentent pas le volant, n'entendent pas le son et ne jugent ni la fluidité ni le comportement en roulant. Les constats de l'utilisateur sont transmis après coup, de mémoire, sans le lieu, l'instant ni l'état exact du jeu. Le problème n'est pas chiffré.

Sans ce chantier, les essais en jeu restent possibles mais lents à exploiter, et l'agent reproduit les défauts par déduction.

## Réussi si

- Scénario headless : sur un essai marqué, le rejeu jusqu'au pas signalé rend l'état du joueur identique au bit, et le dossier du signalement contient audio, contexte et replay.
- Banc : aucune baisse de cadence avec l'enregistrement de la voix actif.
- Essai en jeu (proposé : Porsche 992 GT3 Cup à Sebring, 20 minutes) : au moins 5 signalements ; chacun donne le texte, le lieu, une capture et un replay que l'agent rejoue jusqu'au même instant ; aucune saccade ni gêne du retour de force au moment de l'appui.

## Priorité et hors périmètre

- Priorité proposée : aucune gêne sur la conduite, puis fidélité du rejeu, puis durée du chantier.
- Décidé : transcription locale après la session ; bouton maintenu pour parler ; client Godot seulement.
- Hors périmètre : surveillance du dossier en direct, liste « à essayer » en jeu, rechargement à chaud, client Unreal, courses en réseau, journal de la sortie réelle de la base.

## Contraintes dures

- La logique reste dans l'hôte ; le client ne lit que le contrat de frontière (`docs/ARCHITECTURE.md`, « Frontière client »).
- Code P/Invoke autorisé seulement dans Session, Audio.Fmod et Controls.DirectInput ; aucun paquet ajouté au jeu. La transcription vit dans `tools/`, hors du jeu.
- Simulation identique au bit quand le bouton n'est pas utilisé ; fréquences temps réel inchangées.

## État existant

- Replay : `GameHost.Recording.cs` écrit un essai à l'arrivée, au reset ou à l'arrêt (30 s simulées au moins), dans les données utilisateur, avec rotation à 50 fichiers. Aucune écriture à la demande. Pas de réseau.
- En-tête (`ReplayHeader`) : véhicule, circuit, empreintes des fichiers, version du solveur, fréquence, réglages du pilote. Pas de commit.
- Rejeu : commandes re-simulées pas à pas depuis le début (`ReplaySource`), sans saut. Les IA sont réinjectées depuis leurs états enregistrés (`ReplayRaceConnection`). Aucune commande sans affichage n'exporte la télémétrie d'un rejeu.
- Boutons : `ControlActionKind`, `ControlCatalog`, `ControlProfile` (`DigitalBehavior` maintenu), `InputRouter`. L'état maintenu ne sert aujourd'hui qu'aux rapports et à la caméra libre.
- Hôte vers client : `HostEvent` (notices à l'écran) ; la capture passe par un compteur publié (`PhotoMode.RequestCapture`), écrite en PNG par `PhotoModeView`.
- Micro : rien dans le jeu ; les liaisons FMOD Core exposent déjà `recordStart`.
- Données utilisateur : `HostPaths.UserDataRoot`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Sans code dans le jeu : filmer écran et voix avec un outil existant, transcrire après | Texte et images ; aucun rejeu au même instant | 1 à 2 | Faible | Oui : ne tient pas le critère, et pas de bouton maintenu |
| B. Bouton, dossier de retours, rejeu sans affichage jusqu'au pas | Tient tout le critère | 7 à 8, Sonnet (Haiku pour la documentation) | Moyen : micro, saccade de la capture | Non |
| C. Journal continu de tous les canaux avec marqueurs, façon acquisition de données en course | Critère, plus la télémétrie telle que vécue, retour de force compris | 10 ou plus | Élevé : coût en course, volume | Non |

La pratique du bouton marqueur sur un enregistreur de données est usuelle en course ; la recherche n'en a pas donné de source directe.

## Option retenue et pourquoi

Recommandée : **B**. Le rejeu déterministe existe et permet de recalculer la télémétrie après coup, sans enregistreur continu. C reste possible ensuite si les remarques sur le retour de force l'exigent.

Contenu d'un signalement : audio, texte transcrit, pas simulé, position sur le circuit, vitesse, réglages, capture, copie du replay, commit et modifications locales non commitées.

Plus petit incrément : le bouton marque le pas et écrit replay et contexte, sans voix.

## Mesures préalables

1. Enregistrer par FMOD sur le micro de l'utilisateur pendant que le jeu tourne.
2. Transcrire cinq phrases dites avec le son du jeu (whisper.cpp, modèles multilingues `small` puis `medium`) et relever les erreurs sur le vocabulaire de pilotage.
3. Mesurer la saccade due à la capture d'écran en course (`tools/godot/hitch-lap.ps1`).

## Pré-mortem : causes et contre-mesures

| Cause de déception | Contre-mesure |
|---|---|
| Le son du jeu couvre la voix | Micro-casque ; mesure 2 ; atténuation du jeu pendant l'appui à décider |
| La capture provoque une saccade | Mesure 3 ; sinon produire l'image depuis le rejeu |
| Une remarque sur une IA : le rejeu montre ses positions, pas ses décisions | Ajouter l'état des IA proches au contexte ; critère de sortie dédié |
| Le code a changé avant le traitement | Noter commit et modifications locales ; rejouer sur cette base |
| Le replay est perdu par rotation ou à la fermeture | Écrire le signalement au relâchement et copier le replay dans son dossier |
| Remarque sur le retour de force | Le rejeu donne le couple physique, pas ce que la base a restitué : le dire dans le rapport |
| L'écriture en pleine course perturbe la boucle | Écriture en tâche de fond ; banc obligatoire |

## Questions ouvertes

- Faut-il atténuer le son du jeu pendant qu'on parle ?
- Le chantier son moteur non commité touche Audio.Fmod : l'intégrer avant de lancer le plan.
