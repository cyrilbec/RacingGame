# Chantier « boucle pilote » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Audit d'architecture du 2026-12-01 (conversation, non versionné), points 4.1, 4.2, 4.3, 4.4 et 4.6. Les points 4.9 et 4.10 sont les plans 28 et 29.

## Fiche de cadrage

- **Symptôme** :
  - L'angle du volant et les pédales n'atteignent le solveur qu'au rythme de l'image Godot. Le worker DirectInput lit le périphérique, mais `ControlsService.Update` (appelé par `ControlsHost._Process`) mappe puis remet la commande par `ConfiguredDriver.Capture`. Retard estimé : 3 à 20 ms, variable avec l'image. Le traitement FFB reçoit l'angle commandé (`PhysicsSession.cs:229-230`), donc retardé lui aussi.
  - Version du solveur figée à `1.0.0.0` dans les rejeux.
  - Un NaN ou une exception arrête la simulation sans rien montrer au joueur.
  - Aucun tour du joueur n'est enregistré : `ReplayFile.Save` n'a aucun appelant en production.
  - L'absence d'allocation n'est vérifiée que sur `Step` et `Tick`.
- **Réussi si** :
  - Le retard axe → solveur reste ≤ 3 ms au p99, même avec le thread principal bloqué 100 ms.
  - Un rejeu enregistré avec une autre révision du solveur est refusé.
  - Un NaN injecté donne un défaut visible et un couple nul en moins de 35 ms.
  - Chaque tour franchissant l'arrivée produit un fichier qui se rejoue à l'identique.
  - Les threads de simulation et du worker allouent 0 octet en régime établi.
  - Essai en jeu : Porsche 992 GT3 R sur Imola. Le volant doit se sentir plus direct dans les petits gestes (chicane Variante Alta), sans oscillation en ligne droite.
- **Priorité** : ressenti et sûreté du couple, puis coût CPU.
- **Hors périmètre** : `HostControls` et `Host.Platform` (plan 23) ; options de partie (plan 25) ; liste des rejeux dans le menu ; déterminisme entre machines ; transport réseau.

## Options retenues

- **4.3, axes rapides seulement** (choix de l'utilisateur, 2026-12-01).
  - Le thread principal compile des canaux d'axe figés pour volant, accélérateur, frein et embrayage.
  - Le worker les évalue à chaque lecture et les publie dans un `TripleBuffer`.
  - `ConfiguredDriver` les substitue aux valeurs capturées quand la commande de l'image dit « analogique ».
  - Écartée : le mapper entier sur le worker. Trop gros, et en conflit avec le plan 23.
  - Écartée : relever la cadence de Godot. Ne supprime pas la dépendance à l'image.
- **4.3, mesure d'abord** (choix de l'utilisateur) : le prompt 01 fixe le retard de référence.
- **4.1** : une révision entière `SolverRevision.Current`, liée à `fingerprints/solver.json`. Un écart de révision donne un refus de rejeu, plus un simple avertissement.
- **4.4** : l'enregistreur stocke par blocs, pris dans une réserve que le thread principal réapprovisionne. Le sim thread n'alloue donc jamais.

## Faits établis (2026-12-01)

- `TripleBuffer.TryRead` consomme la valeur : un second appel sans publication rend `false`. Le lecteur garde sa dernière valeur.
- `NormalizedDrivingControls` porte `DigitalSteering`, `DigitalThrottle`, `DigitalBrake` et `DigitalClutch` (`DrivingCommandMapper.cs:179-182`).
- Un axe vaut `AxisBinding.Calibration.Normalize(raw)` (`BindingResolver.cs:51-53`).
- `ControlsService._generation` augmente à chaque `Invalidate` (`ControlsService.cs:458-460`).
- Le plan 24 est fusionné dans `main` (`aa0040c`, sans sa finalisation) : `ForceFeedbackRuntime` est dans `RacingGame.Controls`.
- Le contrat cité par `FrameView.cs:70` (`contrat-frameview.md`) n'existe plus : lien mort, signalé à la finalisation.

## Pré-mortem

- **Le volant oscille avec les axes rapides** : le couple réagit plus vite. Essai en jeu au prompt 04 ; le prompt 11 vérifie le chien de garde et les rampes.
- **Le seuil p99 dépend de la machine** : la mesure est isolée (`RunIsolated`). Le seuil n'est jamais élargi ; un écart se corrige à la source.
- **L'enregistrement remplit le disque** : 50 fichiers au plus, les plus anciens sont supprimés.

## Décisions

- 2026-12-01 : plan créé. Démarre sur `main` après la fusion du plan 24.
