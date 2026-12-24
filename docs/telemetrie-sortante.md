# Télémétrie sortante et canal tactile

Deux sorties facultatives, **éteintes par défaut**, qui sortent le ressenti du jeu vers des outils externes : la télémétrie (mémoire partagée Windows et UDP) et le canal tactile (signal de vibreurs d'assise sur un périphérique audio choisi). Les deux se règlent dans le launcher, page « Retour de force », groupe « Sorties de ressenti » ; elles sont prises en compte au démarrage de la partie (fichier `outputs.json` du dossier utilisateur du moteur).

Ce n'est la disposition d'aucun autre jeu : le paquet est propre à RacingGame, sans prétendre à une compatibilité avec un lecteur existant.

## Réglages

| Option | Défaut | Rôle |
|---|---|---|
| `outputs.sharedMemory` | non | Écrit le paquet dans la zone nommée `Local\RacingGame.Telemetry.V1` (Windows, même session). |
| `outputs.udp` | non | Envoie le paquet en UDP. |
| `outputs.udpAddress` | `127.0.0.1` | Adresse (littérale ou nom d'hôte) de destination. |
| `outputs.udpPort` | 49444 | Port de destination, 1024 à 65535. |
| `outputs.rateHz` | 60 | Paquets par seconde, 10 à 360, pour les deux sorties. |
| `outputs.haptic` | non | Canal tactile : voir plus bas. |
| `outputs.hapticDevice` | aucun | Périphérique audio du canal tactile. |
| `outputs.hapticGain` | 50 % | Gain du canal tactile, 0 à 200 %. |
| `outputs.drivingSoundVolume` | 0 dB | Volume des sons de conduite synthétisés : boîte, pneus, vent, vibreur (`audio.json`, `drivingSoundVolumeDb`, -24 à +6 dB). |

## Où elle est produite

`RacingGame.Host` (`Host/Telemetry/`) : le thread `rg-telemetry-out` lit la publication de la boucle physique par un second lecteur (`RealtimePhysicsLoop.TryReadTap`), empaquette le pas dans un tampon préalloué (`TelemetryEncoder`) et l'envoie à chaque sortie (`SharedMemoryTelemetrySink`, `UdpTelemetrySink`) à la cadence réglée, sur la minuterie à haute résolution de la session. Le thread physique copie seulement le pas dans une case préallouée du second lecteur, sans attente ni allocation, et seulement quand une sortie est demandée ; sans sortie, la boucle publie comme avant. La cadence de la télémétrie est indépendante de la cadence physique : un paquet porte le dernier pas publié, donc au-delà de la cadence physique des paquets se répètent.

Un échec d'ouverture ou d'envoi (zone refusée, adresse introuvable) coupe la sortie concernée, écrit un avertissement une fois, et ne gêne pas la partie.

## Disposition (version 1, 600 octets)

Little-endian, sans remplissage caché, mêmes octets en mémoire partagée et en UDP (un paquet UDP fait exactement 600 octets). Unités SI ; repère ISO 8855 (+X avant, +Y gauche, +Z haut). Une valeur non publiée par la voiture (diagnostics absents, aucun réservoir, aucun turbo) vaut 0, et `noDiagnostics` signale l'absence de diagnostics de solveur. Les constantes sont dans `src/RacingGame.Host/Telemetry/TelemetryLayout.cs`.

| Décalage | Type | Champ | Contenu |
|---|---|---|---|
| 0 | u32 | `magic` | `0x4D544752` (octets `R G T M`). |
| 4 | u32 | `version` | 1. |
| 8 | u32 | `sizeBytes` | 600. |
| 12 | u32 | `sequenceStart` | Compteur de séquence « avant » : écrit en premier. Jamais 0 une fois le jeu lancé. |
| 16 | u32 | `rateHz` | Cadence réglée (10 à 360). |
| 20 | u32 | `flags` | Bits ci-dessous. |
| 24 | f64 | `simulationTimeSeconds` | Temps simulé de l'essai (s). |
| 32 | i64 | `tick` | Pas de simulation de l'essai. |
| 40 | i64 | `attempt` | Numéro d'essai : change à chaque recommencement. |
| 48 | f32 | `speedMps` | Vitesse (m/s). |
| 52 | f32 | `engineRpm` | Régime (tr/min). |
| 56 | i32 | `gear` | -1 marche arrière, 0 point mort, 1 et plus : rapports. |
| 60 | f32 | `throttle` | Accélérateur, 0 à 1. |
| 64 | f32 | `brake` | Frein, 0 à 1. |
| 68 | f32 | `clutch` | Embrayage, 0 à 1. |
| 72 | f32 | `steeringWheelAngleRad` | Angle au volant (rad), positif à gauche. |
| 76 | f32 | `steeringTorqueNm` | Couple de colonne physique, avant tout traitement du retour de force (N·m), positif à gauche. |
| 80 | f32 | `boostBar` | Suralimentation au-dessus de l'atmosphère (bar) ; 0 sans turbo. |
| 84 | f32 | `fuelKg` | Carburant restant (kg) ; 0 sans réservoir. |
| 88 | f32 | `waterTempC` | Eau (°C). |
| 92 | f32 | `oilTempC` | Huile (°C). |
| 96 | f32 | `engineTorqueNm` | Couple de combustion appliqué (N·m). |
| 100 | f32[3] | `accelerationBody` | Accélération de la caisse (m/s²) dans ses axes (avant, gauche, haut), sans la pesanteur : différence finie de la vitesse entre deux paquets d'un même essai, moyenne sur l'intervalle ; 0 au premier paquet d'un essai. |
| 112 | f32[3] | `angularVelocityBody` | Vitesse angulaire (rad/s) dans les axes de la caisse (roulis, tangage, lacet autour de l'avant, la gauche, le haut). |
| 124 | f32[3] | `attitude` | Lacet, tangage, roulis (rad) : lacet positif vers la gauche, tangage positif nez vers le bas, roulis positif côté droit vers le bas. |
| 136 | f32[3] | `velocityBody` | Vitesse (m/s) dans les axes de la caisse (avant, gauche, haut). |
| 148 | f32[3] | `positionWorld` | Position (m), repère monde ISO 8855 (+X avant du circuit, +Y gauche, +Z haut). |
| 160 | roue[4] | `wheels` | Quatre blocs de 64 octets : avant gauche, avant droit, arrière gauche, arrière droit (tableau des roues). |
| 416 | f32[4] | `absPressure` | Pression de frein ABS par roue, 1 quand l'ABS est au repos ou absent. |
| 432 | f32 | `tractionTorqueFraction` | Part du couple moteur gardée par l'antipatinage ; 1 au repos. |
| 436 | f32 | `airSpeedMps` | Vitesse de l'air relative à la caisse (m/s) ; 0 sans aéro. |
| 440 | f32 | `dynamicPressurePa` | Pression dynamique (Pa). |
| 444 | f32 | `frontDownforceN` | Appui avant (N). |
| 448 | f32 | `rearDownforceN` | Appui arrière (N). |
| 452 | f32 | `dragN` | Traînée (N). |
| 456 | f32 | `aeroBetaRad` | Dérive de l'air (rad). |
| 460 | i32 | `lapsCompleted` | Tours terminés par le joueur ; -1 hors course à tours (spéciale, partie libre). |
| 464 | i32 | `totalLaps` | Tours de la course ; 0 hors course à tours. |
| 468 | f32 | `lapProgress01` | Avancement dans le tour (course) ou dans la spéciale (0 à 1). |
| 472 | f64 | `stageElapsedSeconds` | Chrono de la spéciale ou du tour (s). |
| 480 | f64 | `stageBestSeconds` | Meilleur temps (s) ; -1 sans référence. |
| 488 | f32 | `lapDeltaSeconds` | Écart au meilleur temps (s), valable si le bit `lapDeltaValid` est posé. |
| 492 | u32 | `raceState` | Bits 0 à 7 : drapeaux du joueur (1 vert, 2 jaune, 4 bleu, 8 damier) ; bits 8 à 15 : phase (0 libre, 1 grille, 2 feux, 3 course, 4 arrivée, 5 terminée) ; bits 16 à 23 : feux allumés (0 à 5). 0 hors course. |
| 496 | f32[8] | `hapticLevels` | Niveaux du canal tactile, 0 à 1 : roue avant gauche, avant droite, arrière gauche, arrière droite (débattement), moteur, blocage ou patinage, chocs, crête. Valables si `hapticValid`. |
| 528 | char[32] | `vehicleId` | Identifiant de la voiture, UTF-8 terminé par 0. |
| 560 | char[32] | `stageId` | Identifiant de la spéciale, UTF-8 terminé par 0. |
| 592 | u32 | `reserved` | 0. |
| 596 | u32 | `sequenceEnd` | Compteur de séquence « après » : écrit en dernier, égal à `sequenceStart` quand le paquet est complet. |

### Bloc d'une roue (64 octets, à partir du décalage 160 + 64 × indice)

| Décalage dans la roue | Champ | Contenu |
|---|---|---|
| 0 | `suspensionCompressionM` | Compression de la suspension (m). |
| 4 | `suspensionSpeedMps` | Vitesse de débattement (m/s), signe conservé. |
| 8 | `normalLoadN` | Charge verticale (N). |
| 12 | `longitudinalSlipRatio` | Glissement longitudinal. |
| 16 | `slipAngleRad` | Angle de dérive (rad). |
| 20 | `tireSaturation` | Saturation du pneu : 1 quand toute l'empreinte glisse, au-dessus après le pic. |
| 24 | `tireTempC` | Température du pneu (°C) ; 0 si non publiée. |
| 28 | `tirePressureBar` | Pression du pneu (bar) ; 0 si non publiée. |
| 32 | `tireWear01` | Usure du pneu, 0 à 1 ; 0 si non publiée. |
| 36 | `brakeTempC` | Température du disque (°C) ; 0 si non publiée. |
| 40 | `wheelSpinRadPerS` | Vitesse de rotation de la roue (rad/s). |
| 44 | `slideSpeedMps` | Vitesse de glissement de la bande (m/s). |
| 48 | `lateralForceN` | Effort latéral (N). |
| 52 | `longitudinalForceN` | Effort longitudinal (N). |
| 56 | `surface` | i32 : 0 asphalte sec, 1 asphalte mouillé, 2 herbe, 3 gravier, 4 sable, 5 terre, 6 vibreur. |
| 60 | `wheelFlags` | u32 : bit 0 roue en contact. |

### Bits de `flags` (décalage 20)

| Bit | Nom | Sens |
|---|---|---|
| 0 | `onTrack` | Paquet d'une voiture en piste (toujours posé quand un paquet est écrit). |
| 1 | `paused` | Simulation en pause. |
| 2 | `engineRunning` | Moteur tournant. |
| 3 | `revLimiter` | Limiteur de régime agissant. |
| 4 | `absActive` | ABS en action. |
| 5 | `tcActive` | Antipatinage en action. |
| 6 | `pitLimiter` | Limiteur des stands engagé. |
| 7 | `stageRunning` | Chrono en cours. |
| 8 | `stageFinished` | Arrivée franchie. |
| 9 | `lapDeltaValid` | `lapDeltaSeconds` est une valeur (sinon 0). |
| 10 | `noDiagnostics` | Le solveur ne publie pas de diagnostics : régime, rapport, pédales et pose restent valables, le reste est 0. |
| 11 | `raceActive` | Un classement de course est reçu. |
| 12 | `hapticValid` | `hapticLevels` est calculé. |

## Lecture cohérente en mémoire partagée

Le rédacteur écrit `sequenceStart`, puis les données, puis `sequenceEnd`, avec une barrière mémoire entre les trois. Le lecteur lit `sequenceEnd`, **copie le paquet**, relit `sequenceStart` et ne garde la copie que si les deux valeurs sont égales (sinon il recommence). Les compteurs augmentent de 1 à chaque paquet, bouclent sur 32 bits en sautant 0. `magic` à 0 : le jeu n'a jamais écrit. Un lecteur refuse `version` autre que 1 ou `sizeBytes` inattendu. La zone fait une page (4 096 octets) ; les octets après `sizeBytes` sont nuls.

En UDP, `sequenceStart` et `sequenceEnd` sont égaux ; un paquet de 600 octets est toujours complet, le compteur sert à détecter les pertes et les doublons.

## Lecteur d'exemple

`tools/telemetry/read_telemetry.py` (Python 3, bibliothèque standard seulement) :

```
python -I tools/telemetry/read_telemetry.py shm
python -I tools/telemetry/read_telemetry.py udp 127.0.0.1 49444
python -I tools/telemetry/read_telemetry.py shm --json --hz 30
```

`decode(packet)` rend un dictionnaire des champs ; `--json` écrit une ligne JSON par échantillon, utilisable comme relais vers un autre outil. Le lecteur n'a pas été lancé contre le jeu : les décalages ont seulement été comparés à `TelemetryLayout.cs`.

## Brancher SimHub

SimHub ne connaît pas cette disposition et rien ici n'a été essayé avec lui : aucune compatibilité n'est promise. Deux pistes, à vérifier sur place :

1. **Relais par le lecteur d'exemple** : lancer `read_telemetry.py udp --json` (ou `shm --json`) et traiter la sortie avec l'outil que SimHub accepte comme source générique (entrée texte, UDP ou série, selon la version installée), en recopiant les champs voulus.
2. **Extension de SimHub** : une extension écrite avec le SDK de SimHub peut ouvrir la zone nommée `Local\RacingGame.Telemetry.V1` (`MemoryMappedFile.OpenExisting`), appliquer la lecture cohérente ci-dessus et exposer les champs comme propriétés ; les décalages de la table suffisent. À écrire et à tester.

Les niveaux `hapticLevels` permettent à un outil externe de produire lui-même des vibrations, avec ou sans périphérique tactile du jeu.

## Canal tactile (vibreurs d'assise)

Signal séparé du son du jeu, vers un périphérique audio choisi (`outputs.hapticDevice`, liste des pilotes vus par FMOD), à partir des mêmes grandeurs physiques que la vibration de caisse (`CabinVibrationSynth`) :

- **suspensions** : la force de suspension filtrée de chaque roue, à la cadence physique, passée dans une copie de `CabinVibrationSynth` réglée sur une bande basse (35, 70 et 110 Hz, passe-bas à 140 Hz). La session écrit le même échantillon dans une seconde file (`PhysicsSession.ConfigureHapticVibration`, une écriture de plus par pas), lue par le seul rendu du périphérique tactile ;
- **moteur** : grondement à la fréquence d'allumage (régime / 60 × `HapticEnginePulsesPerRevolution`, 2 par défaut, estimation), replié dans 25 à 90 Hz ;
- **blocage et patinage** : ton à 38 Hz et bruit grave, niveau issu de la saturation du pneu, de la vitesse de glissement et de la charge ;
- **chocs et passages de rapport** : salve à 55 Hz qui décroît en 150 ms.

Implémentation : second système FMOD Core (`FmodHapticOutput`, `setDriver` avant `init`), un générateur DSP stéréo, sans allocation ni verrou dans le rappel ; il n'existe que sous FMOD, avec la partie sur le moteur audio du jeu. Choisissez un périphérique **autre** que la sortie du jeu. Un périphérique introuvable ou une erreur FMOD désactive le canal avec un avertissement, sans arrêter le son du jeu.

**Non vérifié** : ni l'ouverture d'un second périphérique, ni le rendu sur un vibreur réel n'ont été essayés ; les fréquences et les gains sont des estimations. Les niveaux par canal sont aussi publiés dans la télémétrie (`hapticLevels`), calculés même sans périphérique.

## Contrôles

`tests/RacingGame.Host.Tests/Telemetrie/` : disposition, compteurs, valeurs, réglages. `tests/RacingGame.Audio.Tests/Son/DrivingSoundScenarios.cs` : niveaux tactiles et sons de conduite. Mesure à faire en jeu : coût du thread de télémétrie à 360 Hz et banc de la boucle temps réel (`./tools/test.ps1 -Palier bench`), la boucle physique ayant gagné une copie de pas facultative.
