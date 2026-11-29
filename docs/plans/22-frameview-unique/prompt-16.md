# Prompt 16 — Règles et documentation

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : documentation seulement ; mettre les documents en conformité avec le code final, sans en changer les décisions.
  - `docs/ARCHITECTURE.md` : section « Règles » (bloc « Frontière client » ajouté à la création du plan : écrire « stricte pour `Physics`, `Session`, `Frontend` ; cliquet pour `Controls`, `ForceFeedback`, `Audio` jusqu'au plan 23 », donner les noms des scénarios « frontière : … » qui vérifient) ; tableau des modules (références du client à jour) ; « Flux d'une commande », « Threads », « Chemins de présentation » (chaque chemin passe maintenant par `FrameView`, `HostBuffers` ou `SessionInfo` ; supprimer les mentions de `VehiclePresentation` lue par le client) ; « Points d'extension » (autre client : `HostOptions` en types de `Host` sauf fabriques de backends, `HostCommands`, `HostEvents`, `HostSettings`, `SessionInfo` ; commandes et FFB : plan 23) ; « Couplages à surveiller ».
  - `docs/portage-moteur.md` : sections 1, 3, 5 ; les tableaux de shaders citent les champs de `FrameView` ou `SessionInfo` à la place de `VehiclePresentation` et des calculs du client ; retirer les « points ouverts » résolus (formes de pneu).
  - `src/RacingGame.Host/README.md` : les trois surfaces, règle de dépendance, comment ajouter un champ à `FrameView` (contrat, version, scénario « champs consommés »).
  - `src/RacingGame.Client/README.md` ou `Track/README.md` (par grep des mentions de `Presented`, `VehiclePresentation`, `Weather` lue par le client) : corriger.
  - `AGENTS.md` : la ligne « Client : aucune lecture hors de `RacingGame.Host` … » (ajoutée à la création) reste ; vérifier qu'elle renvoie aux bons scénarios. Ne rien ajouter d'autre.
  - Un document dit une seule fois ; ne pas recopier le contrat dans plusieurs fichiers : renvoyer vers `ARCHITECTURE.md` et `src/RacingGame.Host/README.md`.
- Fichiers de départ : `docs/ARCHITECTURE.md`, `docs/portage-moteur.md`, `src/RacingGame.Host/README.md`, `AGENTS.md`.
- Scénarios d'itération : aucun ; `python -I tools/check_plans.py` sans erreur.
- Critère de sortie : grep `VehiclePresentation` dans `docs/ARCHITECTURE.md` et `docs/portage-moteur.md` : seulement des mentions côté hôte ; chaque affirmation « vérifié » cite un scénario existant.
