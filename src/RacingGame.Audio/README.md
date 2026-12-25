# Couche audio

`RacingGame.Audio` ne référence ni Godot ni FMOD. `AudioRuntime` consomme le dernier `PublishedStep` et draine les transitoires produits par la session. Les commandes continues suivent la dernière publication du triple buffer; l'interpolation de présentation n'est pas utilisée comme télémétrie. L'hôte compose le backend et appelle `AudioRuntime.Update` à chaque image (`GameHost`, thread principal) ; le client n'a aucun accès à l'audio. Le listener est construit par l'hôte, depuis la pose de la vue transmise par le moteur (`HostCommands.SetViewer`) ou, à défaut, depuis la pose de la caméra de l'hôte, en ISO 8855. Quand la boucle physique est en pause, `AudioRuntime.Update` reçoit `paused` et `IAudioBackend.SetPaused` met tous les sons en pause, puis les reprend là où ils s'étaient arrêtés.

Le worker physique publie des événements `Attempt`/`Tick` dans une file SPSC de 256 entrées. Si elle est pleine, le nouvel événement est abandonné et `DroppedEventCount` le compte hors du thread physique. La capacité correspond à 640 ms à 400 Hz si aucun consommateur ne lit; elle ne garantit pas de conservation au-delà. Le backend FMOD n'a pas de seconde file : `Play` transmet l'événement directement à la couche Studio (appel de l'hôte sur son thread principal, jamais depuis le thread physique) et `DroppedEventCount` y vaut 0. Les resets ne déplacent jamais l'index de lecture depuis le producteur : le lecteur audio filtre les anciens `Attempt`. Le moteur à tubes a sa propre file, à un élément par pas (section [Moteur à tubes](#moteur-à-tubes-pipeengine)).

`IPhysicsTelemetrySource` est facultative. Le solveur publie sa télémétrie ; un simulateur qui ne l'implémente pas (solveur de test) reste utilisable. Les régimes viennent du `VehicleFrame`.

`EngineLoad01` est l'accélérateur vu par la combustion (`PhysicsTelemetry.EngineThrottle01`, [0,1]) : pédale après mise en forme, antipatinage et limiteur des stands, coup de gaz au rétrogradage, 0 pendant la coupure d'un passage. La pédale seule (`PedalThrottle01`) sert aux pétarades et à la décharge du turbo. le conditionneur (`AudioConditioner`) le lisse (`smoothingSeconds`, 20 ms par défaut, pour que les coupures de passage s'entendent) et transmet le drapeau limiteur : `ConditionedAudioState` ne contient que `EngineLoad01` et `LimiterActive`, les seules valeurs lues par `StudioAudioMapper`.

Le limiteur et l'état moteur viennent de `EngineTelemetry`. `AudioVehicleState` publie aussi boost et frein moteur (`clamp((AppliedCombustionTorqueNm - NetTorqueNm) / 60 Nm, 0, 1)` seulement si le moteur tourne, qu'un rapport est engagé, que la vitesse dépasse 1 m/s et que l'accélérateur est au plus à 8%), le boost alimente l'événement Studio du turbo quand la banque en a un, sinon le sifflement synthétisé (section [Sons de conduite synthétisés](#sons-de-conduite-synthétisés)) ; le frein moteur alimente le grondement synthétisé. Si le solveur ne fournit pas ces diagnostics, le régime et l'accélérateur restent exploitables, mais état moteur, boost, frein moteur et limiteur sont marqués absents.

Les roues natives fournissent contact, charge [N], saturation du pneu, vitesse de glissement [m/s], point de contact [m] et sept poids issus du patch du pneu. La saturation, la vitesse de glissement et la charge pilotent les boucles de crissement Studio (`skidExt`/`skidInt`, section [Crissement des pneus](#crissement-des-pneus)) ; le point de contact sert à la spatialisation des vibrations en vue extérieure. Les vibrations de caisse viennent de la force de suspension (section dédiée) ; le claquement des dents d'un vibreur est synthétisé à part, à la fréquence des dents (section [Sons de conduite synthétisés](#sons-de-conduite-synthétisés)).

Les voitures livrées sont entièrement synthétisées ([Voiture synthétisée](#voiture-synthétisée)). En repli sur la banque, les événements Studio produisent le crissement et les transitoires (passage de rapport, retour de flamme). Le DSP Core ajoute un roulement d'herbe, de gravier et de sable (boucles enregistrées de [`content/audio/surfaces/`](../../content/audio/surfaces/README.md), bruit synthétisé si le fichier manque) et un frottement synthétisé du fond plat sur sol meuble ; leurs niveaux suivent la vitesse, les poids et la charge des roues ou le contact de caisse.

## Backend FMOD réellement livré

`RacingGame.Audio.Fmod` est composé par l'hôte (`HostOptions.Audio = HostAudio.Fmod`, `GameHost.CreateAudioBackend`) ; le client ne le référence pas. Il compile les liaisons C# du SDK rangées dans son dossier `Bindings/` (fmod.cs, fmod_dsp.cs, fmod_errors.cs, fmod_studio.cs) et copie depuis `fmod/` les binaires natifs x64 `fmod.dll` et `fmodstudio.dll` quand ils existent. Les bindings identifient FMOD Core 2.04 (`VERSION.number = 0x00020400`); les DLL sont natives, pas des assemblies managés. Seul `RacingGame.Host` référence cet adaptateur; Headless référence seulement `RacingGame.Audio`.

Le backend crée un générateur FMOD Core DSP stéréo dans un groupe `RacingGame Core` fils du master. Le callback mélange les vibrations, les essuie-glaces, la pluie et les sons de sol, sans allocation managée, verrou ni I/O, puis borne la sortie à [-1, 1]. Avec `audio.pipeEngine`, et l'option « Sons de la voiture synthétisés », Studio n'est pas démarré et aucune banque n'est cherchée ni chargée. Sinon, sans banque Studio (`audio.bank` absent, `fmodstudio.dll` absente ou initialisation Studio en échec), le backend fonctionne en Core seul : **pas de son moteur**. Le limiteur FMOD du master est posé dans les deux cas où le moteur sonne.

Le backend dérive une atténuation et un panoramique stéréo equal-power pour chaque point de contact de roue depuis les positions et l'orientation du listener (`SetWheelSpatial`, vue extérieure des vibrations). L'atténuation suit `minDistanceMeters` et `maxDistanceMeters`. Ces sons de roue n'ont pas d'effet Doppler ; la voiture synthétisée en a un. Ce calcul est fait dans l'adaptateur ; ce n'est pas un objet de spatialisation 3D Core. Positions et listener arrivent en ISO 8855 `(X avant, Y gauche, Z haut)`, repère droit : l'hôte convertit depuis le repère du moteur, et l'initialisation choisit `FMOD_INIT_3D_RIGHTHANDED`.

Le profil générique n'a ni banque ni vibration ; les sons de sol restent disponibles. Les réglages restants du profil (`minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`) alimentent le conditionneur, le crissement Studio et la spatialisation. Un champ inconnu de `audio` dans un `vehicle.json` est refusé au chargement.

Si la DLL ou l'initialisation Core échoue, l'hôte journalise un avertissement et continue avec `NullAudioBackend`. Un échec pendant `System.Update` coupe également l'adaptateur et bascule en silence sans arrêter la conduite. `fmod.dll` et `fmodstudio.dll` sont copiées dans les sorties .NET build/publish (et dans celle de la DLL native, [`tools/native/README.md`](../../tools/native/README.md)). L'export packagé de la DLL n'est pas vérifié : ce contrôle reste à faire sur la cible x64.

## Vibrations des roues dans l'habitacle (vue intérieure)

Le son vient de la force de suspension de chaque roue (`WheelTelemetry.SuspensionForceNewtons`). Aucun échantillon, aucun test du matériau `Curb`, aucun profil de vibreur. C'est avec le moteur Studio le seul son produit par le backend à partir de la voiture.

### Chaîne du signal

1. **Thread physique** (`PhysicsSession.AdvanceCore`, à chaque pas, sous-pas de `AdvanceBatch` compris) :
   - `CabinVibrationFilter` applique un passe-haut Butterworth d'ordre 2 par roue (`highPassHz`, 18 Hz par défaut ; véhicules livrés : 70 Hz, pour ne garder que les chocs de vibreur). Le poids statique et les transferts de charge ne passent pas.
   - Une roue sans contact ramène son entrée vers 0 à 30 kN/s au plus (une roue de 3 kN met 100 ms, pic de sortie ~4 % d'un saut brut) ; la réception, elle, reste un saut réel.
   - Le résultat entre dans `CabinVibrationQueue` : anneau SPSC sans verrou ni allocation (4096 éléments à 400 Hz, `CapacityFor` garde environ 10 s aux autres fréquences ; tentative, numéro de pas, 4 forces `float`). Plus récents abandonnés et comptés (`DroppedCount`) en cas de débordement.
   - La file n'est alimentée que si `PhysicsSession.ConfigureCabinVibration` a été appelé : l'hôte le fait à la composition (`SessionComposer`) quand `audio.cabinVibration` du `vehicle.json` est présent et actif.
   - Elle est exposée par `PhysicsSession`/`RealtimePhysicsLoop.CabinVibration`, puis transmise par `AudioRuntime.Update` à `IAudioBackend.SetCabinVibration` (Null : ignoré ; Recording : mémorise file et gain de vue).
2. **Traitement temps réel FMOD** (`CabinVibrationSynth`, classe pure sans FMOD ni Godot, appelée depuis le callback DSP sans allocation ni verrou) :
   - Rééchantillonnage cubique (Catmull-Rom) de la fréquence physique (400, 800, 1 000 ou 2 000 Hz) vers la sortie FMOD.
   - FMOD rend par blocs (5 à 21 ms) en rafale : la mémoire tampon visée au début d'un bloc est donc `latencyMs` + durée du bloc, et la lecture démarre quand elle est atteinte.
   - Un écart de retard est corrigé par une variation du pas de lecture limitée à ±2 % ; au-delà de 120 ms de retard, l'excédent est abandonné.
   - File vide : dernières valeurs maintenues, porte fermée en 8 ms (pas de clic, pas de boucle), reprise avec une porte qui remonte en 8 ms. Les éléments d'une autre tentative sont ignorés et l'état est remis à zéro au `Reset`.
3. **Mise en forme** : gain `gainPerNewton` (N → amplitude), 1 à 3 résonances de caisse par roue (passe-bande à gain crête unitaire : `hz`, `q`, `level`), panoramique equal-power selon le côté de la roue (`stereoWidth`), limiteur doux `c × tanh(x / c)` (`limiterCeiling`, 0,6 par défaut), passe-bas optionnel (`lowPassHz`, Butterworth d'ordre 2, pour un timbre sourd), puis niveau de vue avant le limiteur.
4. **Vue** : l'hôte envoie à chaque image un mélange intérieur de 1 en vue Intérieure et de 0 en Chase, Hood et caméra libre ; il suit en rampe linéaire sur `fadeSeconds`.
   - Niveau = `exteriorGain + (1 − exteriorGain) × mélange` : `exteriorGain` 0 (défaut) rend les vues extérieures muettes.
   - **Vue intérieure** : panoramique gauche/droite selon le côté de la roue seulement (`stereoWidth`), pas de profondeur avant/arrière.
   - **Vues extérieures** : chaque roue est entendue là où elle est, panoramique equal-power et atténuation de distance (`minDistanceMeters`/`maxDistanceMeters` du profil) calculés par le backend FMOD à chaque image depuis les positions des roues et le listener (`SetWheelSpatial`), avec fondu entre les deux lois pendant un changement de vue. Pas d'effet Doppler sur cette couche.
   - Le résultat est la première source du mélange du callback (viennent ensuite essuie-glaces, pluie et sons de sol), sans changer les autres niveaux.

### Bande passante

Le signal source est échantillonné à la fréquence physique, donc limité à la moitié de celle-ci : 200 Hz à 400 Hz, 400 Hz à 800 Hz, 500 Hz à 1 000 Hz, 1 000 Hz à 2 000 Hz. Les résonances livrées (85, 150, 230 Hz) et le passe-bas à 380 Hz dépassent la limite de 200 Hz à 400 Hz : à cette fréquence la couche « bourdonnement » est vide, et il faut 800 Hz ou plus pour qu'elle s'entende. Aucun bruit synthétique n'ajoute d'aigus. À 400 Hz, l'image du rééchantillonneur cubique d'un sinus à 60 Hz se situe à 340 Hz, à environ −42 dB.

### Paramètres

`audio.cabinVibration` de `vehicle.json`, lu par `AudioProfile.FromVehicle` via `CabinVibrationSpec.Parse` ; section absente = fonction désactivée ; détail dans [`vehicles/README.md`](../../content/vehicles/README.md#vibrations-de-roues-en-vue-intérieure-cabinvibration) :

| Paramètre | Rôle | Unité / bornes | Défaut |
|---|---|---|---|
| `enabled` | `false` désactive la section | booléen | `true` |
| `gainPerNewton` | N → amplitude | [0, 0,001] | 1,2e-4 (véhicules livrés : 6,5e-4) |
| `highPassHz` | Coupure du passe-haut côté physique | Hz, [2, 100] | 18 |
| `resonances[]` | `hz` [10, 400], `q` [0,5, 30], `level` [0, 4] ; 1 à 3 entrées | Hz / – / – | 45·2,5·1 ; 110·3·0,8 ; 260·4·0,45 |
| `lowPassHz` | Passe-bas final (son plus sourd), 0 = aucun | Hz, 0 ou [40, 1000] | 0 |
| `exteriorGain` | Niveau dans les vues extérieures (Chase, Hood, caméra libre ; 0 = muet), multiplié par l'atténuation de distance | [0, 4] | 0 |
| `limiterCeiling` | Plafond du limiteur doux de la couche | [0,1, 1,5] | 0,6 |
| `stereoWidth` | 0 : centré, 1 : roues gauches entièrement à gauche (vue intérieure) | [0, 1] | 0,6 |
| `latencyMs` | Tampon de latence (hors durée du bloc) | ms, [1, 50] | 6 |
| `fadeSeconds` | Fondu du gain de vue | s, [0,01, 2] | 0,15 |

Contrôles : scénario de vibrations de l’habitacle (voir [`tests/RacingGame.Reference.Tests/Invariants`](../../tests/RacingGame.Reference.Tests/Invariants/CabinVibrationScenarios.cs)). Le rendu et le synchronisme avec le retour de force restent à écouter en jeu.

## Essuie-glaces : moteur et frottement

Même principe que les vibreurs : **tout le son vient de la physique**, à pas fixe, sur le thread physique ; le DSP ne fait que mettre en forme. La physique publie des grandeurs, jamais un timbre. Chaîne du signal :

1. **Thread physique** (`PhysicsSession.AdvanceCore`, à chaque pas, sous-pas compris, seulement si le véhicule déclare `audio.wipers` : `ConfigureWipers(specs, audio: true)`) :
   - Le `WiperSystem` (moteur CC chargé par le frottement, tringlerie, voir [Physics](../RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement)) avance, puis `WiperAudioSample.From` écrit **un élément par pas** dans la `WiperAudioQueue` (`src/RacingGame.Session/WiperAudio.cs`).
   - La file est un anneau SPSC sans verrou ni allocation : 4 096 éléments à 400 Hz, `CapacityFor` garde environ 10 s aux autres fréquences ; élément le plus récent abandonné et compté quand elle est pleine ; numéro de tentative, numéro de pas.
   - Un élément = **bloc moteur** (vitesse du rotor en tr/min, courant en A, état arrêt/marche/freinage, événements démarrage / parking / inversion) puis **un bloc par balai**, jusqu'à 4 (vitesse de glissement en m/s, force normale en N, intensité d'adhérence-glissement 0 à 1). La file des vibreurs n'est pas touchée.
2. **Traitement temps réel FMOD** (`WiperAudioSynth`, classe pure sans FMOD ni Godot, appelée depuis le callback DSP après les vibrations des roues, sans allocation ni verrou) :
   - Mêmes règles que `CabinVibrationSynth` : tampon de latence (`latencyMs` + durée du bloc), correction de cadence ±2 %, rattrapage au-delà de 120 ms, porte de 8 ms quand la file se vide (aucun clic), éléments d'une autre tentative ignorés, `Reset(attempt)`.
   - Le rééchantillonnage est linéaire : les grandeurs sont lentes et les timbres sont **générés dans le DSP à la fréquence de sortie** (sinon la bande passante serait limitée à la moitié de la fréquence physique).
3. **Timbre.**
   - *Frottement* (par balai) : bruit blanc de graine fixe filtré par un passe-bande (`bandHz`, `bandQ`), amplitude = `gain` × force normale / `referenceNewtons` × (1 − e^(−vitesse / `referenceSpeedMps`)) × (1 + 2 × adhérence-glissement), plus un grincement (sinusoïde autour de 1,8 kHz qui dérive, amplitude ∝ adhérence-glissement² × force normale × `squeakGain`). Un balai décollé (force normale nulle) ou immobile est muet.
   - *Moteur* : sifflement du rotor et de l'engrenage à la fréquence vitesse du rotor × `teeth` (avec ses 2ᵉ et 3ᵉ harmoniques ; il baisse donc sous la charge du frottement), bourdonnement dont le niveau suit le courant (`humGainPerAmp` × A), clacs sur les événements (un choc sourd bref : fort au parking `clackLevel`, 35 % au démarrage, 12 % à chaque inversion du balai), le tout passé dans un passe-bas Butterworth (`lowPassHz`, son sourd derrière la baie).
4. **Mixage et espace** :
   - Chaque source (0 = moteur, 1 à 4 = balais) est panoramiquée **selon sa position réelle** par rapport à l'auditeur et atténuée par la même loi de distance que les roues en vue extérieure. La position monde vient de la position du moteur et des pivots (repère carrosserie) et de la pose du véhicule : `AudioRuntime.ConfigureWipers` puis `Update`.
   - Niveau = `exteriorGain` + (1 − `exteriorGain`) × mélange de vue (1 en vue Intérieure, 0 en Chase, Hood et caméra libre, rampe de `fadeSeconds`) : `exteriorGain` 0 (défaut) rend les vues extérieures muettes.
   - Limiteur doux propre `c × tanh(x / c)` (`limiterCeiling`), puis somme avec le signal des vibreurs dans le callback.

#### Vitre mouillée

`WiperSystem.Step` accepte l'humidité sous chaque balai (`WindscreenWater.WetnessUnderBlade`). Le frottement μ glisse de la vitre sèche vers la vitre mouillée (0,25 / 0,15), donc force normale × μ et le couple moteur baissent, et `StickSlip01` tombe à 0 : plus de crissement ni de broutement sur vitre mouillée. Le son de la pluie elle-même est décrit à la section [Pluie](#pluie).

**Déterminisme** : générateurs xorshift à graine fixe, réinitialisés par `Reset` (le fondu de vue repart aussi de 0).

**Replay** : le mode du levier et l'impulsion « un balayage » sont dans `DriverInputs` ; le replay les enregistre (deux bits de mode et un bit d'impulsion dans le mot de drapeaux de `ReplayCommand`, `KnownFlags` = `0xFFFF`) donc le mouvement **et** le son se reproduisent sans autre donnée.

#### Paramètres

`audio.wipers` de `vehicle.json`, lu par `AudioProfile.FromVehicle` via `WiperAudioSpec.Parse` ; section absente = silence ; champs inconnus rejetés :

| Paramètre | Rôle | Unité / bornes | Défaut (véhicules livrés) |
|---|---|---|---|
| `enabled` | `false` désactive la section | booléen | `true` |
| `friction.gain` | Gain du bruit de frottement | [0, 4] | 0,5 (0,12) |
| `friction.bandHz` / `bandQ` | Centre et facteur de qualité de la bande du bruit | Hz [200, 8 000] / [0,3, 10] | 2 000 / 1,5 |
| `friction.squeakGain` | Gain du grincement d’adhérence-glissement | [0, 4] | 0,25 (0,08) |
| `friction.referenceNewtons` | Force normale qui donne l’amplitude unité | N, [1, 50] | 10 |
| `friction.referenceSpeedMps` | Vitesse de glissement à 63 % de l’amplitude | m/s, [0,05, 3] | 0,4 |
| `motor.gain` | Gain du sifflement | [0, 4] | 0,35 (0,12) |
| `motor.teeth` | Dents (ou lames) : sifflement = vitesse rotor × dents | entier [1, 40] | 9 |
| `motor.humGainPerAmp` | Gain du bourdonnement par ampère | [0, 0,2] | 0,012 (0,004) |
| `motor.lowPassHz` | Passe-bas du moteur (son sourd) | Hz, [100, 4 000] | 900 (800) |
| `motor.clackLevel` | Niveau du clac de parking | [0, 4] | 0,8 (0,3) |
| `exteriorGain` | Niveau dans les vues extérieures (Chase, Hood, caméra libre ; 0 = muet), × distance | [0, 4] | 0 |
| `limiterCeiling` | Plafond du limiteur doux | [0,1, 1,5] | 0,5 (0,3) |
| `latencyMs` | Tampon de latence | ms, [1, 50] | 6 |
| `fadeSeconds` | Fondu du gain de vue | s, [0,01, 2] | 0,15 |

Les paramètres physiques (précharge, rayon, coefficients de frottement, couple) ne sont **jamais** redéclarés ici : ils sont dans `visual.wipers`. Les niveaux des véhicules livrés sont des **réglages de départ à valider à l’écoute** (sous le moteur thermique en vue intérieure).

Contrôles : `tests/RacingGame.Audio.Tests/Son/WiperAudioScenarios.cs` et `WiperSystemScenarios` (`src/RacingGame.Harness/`) (voir [Headless](../../tests/README.md)). Les niveaux, les timbres et l’équilibre avec le moteur thermique restent à écouter en jeu.

## Voiture synthétisée

Avec `audio.pipeEngine` dans `vehicle.json`, tous les sons de la voiture sont synthétisés échantillon par échantillon, sans banque ni enregistrement : le moteur ([`PipeEngineVoice`](#moteur-à-tubes-pipeengine)) et le reste (`audio.carSynth`, défauts si absent). Les quatre voitures livrées le déclarent. L'option « Sons de la voiture synthétisés » (`audio.json`, `SynthEngine`, activée par défaut) désactivée revient à la banque. Conduite et écoute hors du jeu : le simulateur de [`tools/engine_sound`](../../tools/engine_sound/README.md). Le coût du moteur à tubes conduit par la physique n'est pas mesuré.

### Boîte, pneus, air et caisse

`CarSoundCore`, joué par `CarSynth`. Les 31 clés, leurs bornes et leurs libellés sont dans la table `CarSynthSpec.Fields`, que le schéma reprend.

- **Boîte** (`TransmissionSynth`) : chant grave du pont (`finalWhine`, fréquence = arbre de sortie × `finalTeeth`) et sifflement aigu des pignons (`gearWhine`, arbre d'entrée × dents déduites de `gearTeeth`), plus forts avec le couple. Le contact des dents tremble, souffle et bat avec les arbres : jamais une note pure. Repère mesuré sur keir.is/revving : chant du pont environ 15 dB sous l'ensemble, dedans comme dehors. S'y ajoutent claquement au passage, air des palettes et cliquetis à vide. Avec `pipeEngine.gearWhine` > 0 (les quatre voitures livrées), `PipeEngine` joue le chant avec ses propres dents : il reste ici le claquement au passage, l'air des palettes, le choc du jeu et le coup de l'arbre ; chant et cliquetis à vide sont coupés. Ce chant-là n'est que dans la prise de son embarquée : il ne s'entend pas en vue extérieure.
- **Transmission** : la boîte lit dans la file de la physique le régime de l'entrée de boîte, le couple des arbres et le choc du jeu (`IDrivelineSound` du moteur à tubes), sans rien ajouter : élasticité, jeu et embrayage sont ceux de la physique. Le couple des arbres fait le chant de la boîte et secoue la caisse (`shiftJolt`).
- **Pneus** (`TireSynth`) : roulement (étouffé au-dessus de deux fois `rollHz`, pour laisser les aigus au moteur), gomme qui racle, crissement par roue (mêmes seuils que le [crissement](#crissement-des-pneus)). Le crissement naît du frottement (`StickSlip`) : trois pavés collent et glissent sur une route rugueuse, sa hauteur suit la charge.
- **Vibreurs et méplats** (`KerbSynth`, `kerb`) : chaque dent frappe le pneu, à la fréquence vitesse / pas. Pas et hauteur viennent des bandes du circuit (`KerbTeethField.TryTeethAt`, 0,30 m partout), relief faible sur un vibreur sans dents. Le méplat publié par la physique frappe une fois par tour.
- **Sols meubles** (`LooseGroundSynth`, `loose`) : cailloux tirés un à un, herbe, sable, bosses qui font talonner la caisse.
- **Freins** (`BrakeSynth`, `brakes`) : plaquettes, disque qui chante à basse vitesse, grognement avant l'arrêt. Pression = pédale × modulation de l'ABS.
- Ces voix remplacent, pour une voiture synthétisée, le vibreur de `DrivingAuxSynth` et les sols de `SurfaceAudioSynth` ; `kerb` ou `loose` à 0 rend l'ancien son. Avec une vibration de caisse, la part transmise par la coque est réduite à 35 %.
- **Air et caisse** (`AirBodySynth`) : vent, sifflement en dérive, `openCockpit` ; cliquetis des panneaux et coups de suspension (`ModalBank`).

### Contacts calculés

`Contact/ContactVoice` calcule les pneus et la carrosserie depuis les efforts de la physique, sans enregistrement ni événement. Elle joue dans le jeu pour toute voiture synthétisée (`AudioProfile.ComputedContacts`) et dans le [simulateur](../../tools/engine_sound/README.md#contacts-calculés). `TireSynth`, `KerbSynth`, `LooseGroundSynth`, `ImpactSynth`, `ScrapeSynth` et les échantillons se taisent alors ; ils restent ceux des voitures à banque FMOD. Les réglages gardent leur rôle : volume de conduite pour les pneus, volume des chocs et leurs deux interrupteurs pour les roues et la caisse. **Jamais écoutée en jeu.**

**Chaîne.** Le solveur publie un `ContactSample` par pas (`IContactSource`) : charge, efforts, glisse, part de l'empreinte qui glisse, température et sol de chaque roue ; impulsion, vitesse d'approche, glissement et zone de chaque contact de caisse. `ContactQueue` le porte au rendu, où `StepReader` le lit comme la file du moteur. Le solveur ne relit jamais ces données.

| Son | Calcul |
|---|---|
| Crissement | La gomme est une couche élastique qui accroche et glisse. Son frottement baisse quand elle glisse plus vite, ce qui entretient la vibration. Hauteur = quart d'onde de cisaillement, tirée de la raideur de brosse de `physics`, de l'épaisseur de gomme et de la température |
| Raclement, roulement, colonne d'air | Bruit dont le niveau suit la puissance dissipée, la charge et la vitesse |
| Vibreurs, bosses, réceptions | Variations de la charge sur les modes du pneu et de la jante. La physique lisse la route sur l'empreinte : un claquement bref par montée de charge rend le coin de la dent |
| Écrasement | L'énergie de l'impulsion est rendue à la force d'écrasement de la zone (loi de dégâts de la voiture) : un choc plus violent dure plus longtemps. Chaque rupture frappe le panneau ; tailles en loi de puissance |
| Panneaux et obstacles | Modes d'une plaque mince calculés depuis dimensions, module, masse et pertes (`ModalPanel`), rayonnement compris |
| Raclement de caisse | Aspérités, poteaux et joints franchis à la vitesse de glissement ; hurlement entretenu sur le métal |
| Pièces desserrées, débris | Masses entre deux butées secouées par la coque ; morceaux en chute libre qui rebondissent |

**Place (vue extérieure).** `ContactPlaces` donne sa source à chaque pneu, à chacun des six côtés de la caisse, au point touché (obstacle et débris) et à la coque. Chacune a cinq trajets : direct, deux murs, toit et, pour la caisse, reflet du sol. La caisse assourdit ce qui est de l'autre côté, et un son latéral arrive aux deux voies avec un léger décalage (points d'écoute à 20 cm). `SetListener` reçoit la voiture, l'auditeur et les murs. Une source qui apparaît est placée d'un coup, puis glisse de 4 m/s au plus le long de la caisse. Au bord de la piste, le même calcul donne le passage : Doppler, montée et retombée du niveau.

**Place (habitacle).** `CockpitSound` part de la position de chaque source autour de la tête du pilote ; tourner la tête la déplace. La coque arrête les aigus selon sa masse, le reste passe par les ouvertures (`openCockpit` : tout, pour une monoplace). Dedans, quatre retards aux dimensions de la cabine (empattement et voie de la voiture) rendent ses résonances. L'écho des murs longés entre aussi, atténué.

**Niveau.** La pression est calculée en pascals à un mètre et rapportée à `FullScalePa`. `LookAheadLimiter` retarde le son de 4 ms pour baisser le niveau avant la crête : l'attaque garde sa forme. Sous la moitié de l'échelle, rien ne change ; au-dessus, le niveau monte lentement jusqu'à 0,95, atteint 58 dB plus haut. Un choc violent reste ainsi plus fort qu'un moyen.

**Estimé, non mesuré** (constantes commentées dans `Contact/`) : épaisseur et pertes de la gomme, matériaux des panneaux et des obstacles, part de la coque dans un choc, rendement acoustique du frottement. **Limites** : la vitesse de glissement entre deux voitures est inconnue du contact, donc pas de raclement entre elles ; le détail des ruptures et des débris est tiré au hasard. Fuites, absorption et hauteur de la cabine sont estimées. Contrôles : `ContactVoiceTests`, `ContactPlacesTests`, `HeadphoneTests`, `ContactSampleTests`, `ContactSamplesTests`.

### Moteur à tubes (`PipeEngine`)

Voix du moteur des voitures qui déclarent `audio.pipeEngine` (`PipeEngineVoice`). Le modèle est commun à toutes : cylindres, tubes et micro calculés échantillon par échantillon, au régime et avec les allumages que donne la physique (`PipeEngine.Follow`, `PipeDrive`). Il transpose le simulateur keir.is/revving de @probabletrain, avec l'accord de l'auteur. `PipeEngineTests` compare ses niveaux, avec les blocs des quatre voitures, à `Son/pipe-drive.json`.

**Chaîne du signal**

1. **Thread physique** : à chaque pas, le solveur publie un `DrivelineSample` (`IDrivelineSource`), avec le couple cylindre par cylindre et les arbres élastiques à jeu ([Physics](../RacingGame.Physics/README.md)).
2. **Session** : `PhysicsSession` y porte le numéro de tentative et l'écrit dans `DrivelineQueue`, anneau SPSC sans verrou ni allocation d'environ 1 s de pas. Pleine, l'échantillon le plus récent est abandonné et compté (`DroppedCount`). La file n'existe que si `SessionCompositionRequest.Driveline` est demandé, ce que fait l'hôte quand le profil donné au backend porte un `PipeEngine`. `AudioRuntime.Update` la transmet à `IAudioBackend.SetDriveline` (ignoré par défaut).
3. **Rendu** : `DrivelineFeed` interpole entre deux pas à la cadence audio. Le retard visé au début d'un bloc est la durée du bloc plus 4 ms. Un écart est corrigé en variant la vitesse de lecture de 0,5 % au plus ; au-delà de 50 ms de trop, l'excédent est abandonné. File vide : le dernier état est tenu, puis, après 0,1 s, le moteur s'éteint en fondu. Deux tentatives ne sont jamais interpolées entre elles.
4. **Vilebrequin** : le modèle suit l'angle de la physique avec 10° de retard, pour connaître la force d'un allumage avant de le jouer. Il rattrape un écart en variant son régime de 0,4 % au plus.

**Qui fournit quoi**

| Source | Grandeurs |
|---|---|
| Physique, pas par pas | Régime, angle du vilebrequin, couple de combustion demandé, accélérateur (aides et coups de gaz compris), suralimentation, régime de l'entrée de boîte, couple des arbres, choc du jeu, vitesse, rapport, force de chaque allumage, moteur en marche, coupure (rupteur ou passage) |
| `physics` du `vehicle.json`, par `AudioProfile` | Ralenti, régime maximal, rapports, pont, couple maximal (plus grand point de `torqueCurve`) |
| `audio.pipeEngine` | Allumages et bancs, longueurs des tubes, silencieux, détonations, sifflements (pignons, turbo, machine électrique), prise de son et habitacle ([champs](../../content/vehicles/README.md#moteur-à-tubes-audiopipeengine)) |

La voix coupe le vent du modèle si `carSynth.wind` > 0. La force du n-ième cylindre de la physique va au n-ième allumage du bloc par angle croissant : les deux nombres doivent être égaux, ce que le chargeur ne vérifie pas. Sans `physics.engine.cylinders`, les allumages sont égaux (nuls pendant une coupure) et le modèle garde sa propre phase.

**Écoute.** Dedans : la prise de son embarquée stéréo du modèle, plus les échos de l'échappement sur les murs, réduits à 30 %. Dehors : l'échappement et le compartiment moteur (avec le sifflement des pignons), placés autour de l'auditeur. Les gains sont mesurés à la création de la voix (pleine charge à 85 % du régime maximal) : toutes les voitures ont le même niveau de crête. Le modèle tire lui-même les détonations au lever de pied ; le retour de flamme de la simulation en déclenche une de plus. **La voix conduite par la physique n'a pas été écoutée en jeu**.

`PipeRealism` ajoute au modèle sept effets, nuls par défaut (le son reste alors celui d'origine) : ondes raidies en charge, gaz chauds, cylindres inégaux, bruits mécaniques, souffle à la sortie, garnitures qui vibrent, retard entre les oreilles. Dosages estimés, à juger à l'oreille. Le schéma de `vehicle.json` ne les expose pas.

### Casque ou haut-parleurs

Le réglage `output` choisit ; `Auto` prend le casque quand le nom du périphérique Windows le dit (`HeadphoneNames`), lu au démarrage : changer de périphérique en cours de jeu ne change pas l'écoute.

- **Casque** : `EarPair` rend chaque trajet à chaque oreille. Le son contourne la tête (jusqu'à 0,66 ms de retard), y perd ses aigus du côté opposé, et devient plus sourd derrière. Moteur, échappement, boîte et contacts passent par là. Ce qui n'a que deux voies (cabine du moteur, pluie, vent, essuie-glaces) passe par `Crossfeed`, deux enceintes virtuelles à 30°.
- **Haut-parleurs** : gauche et droite par le niveau, avec un léger décalage pour les contacts.

Tête sphérique moyenne : pas de hauteur (au-dessus, au-dessous) ni d'oreille personnelle. Les banques FMOD et les adversaires gardent la spatialisation de FMOD. Contrôle : `HeadphoneTests`.

### Place dans l'espace

L'échappement, l'admission et la boîte ont chacun leur place (`exhaustX`, `intakeX`, `gearboxX`… en mètres depuis le centre, vers l'avant). `SpatialModel` calcule le trajet direct, assourdi quand l'auditeur est devant l'échappement (`directivity`), puis un écho par mur et par toit (`echo`). `SpatialSource` lit chaque trajet dans une même ligne à retard : Doppler et passage « en peigne » le long d'un muret en découlent.

`SurroundingsProbe` cherche les murs à 22 m au plus et le toit dans le champ acoustique du circuit, à chaque image (moins de 10 µs). La distance suivie change de 8 m/s au plus et l'écho s'éteint avant de changer de mur, pour ne pas faire glisser sa hauteur. Sans champ acoustique, pas d'écho.

**Rien de cela n'a été écouté en jeu.** Les valeurs de `carSynth` sont des estimations, à régler à l'oreille.

## Sons de conduite synthétisés

`DrivingAuxSynth` (`DrivingSoundSpec` pour les réglages) ajoute au bus Core quatre sons qui manquaient. Code pur, appelé depuis le rappel DSP (une poignée de plus dans `Context`), sans allocation ni verrou ; l'état arrive à chaque image par `SetVehicle`. **Rien de cela n'a été écouté** : toutes les valeurs de `DrivingSoundSpec` sont des estimations de départ (hors manifeste, aucune clé de `vehicle.json`), à régler à l'oreille. Volume : `audio.json`, `drivingSoundVolumeDb` (-24 à +6 dB, option `outputs.drivingSoundVolume` du launcher), appliqué par `IAudioBackend.SetDrivingSoundGain`.

| Son | Source | Synthèse |
|---|---|---|
| Vibreur (voiture sans synthèse ; sinon `KerbSynth`) | Poids de surface « vibreur » de chaque roue (`SurfaceWeights4To6.Z`), charge de la roue, vitesse | Une impulsion par dent à la fréquence `vitesse / pas` (pas estimé à 0,12 m, borné à 0,4 fois la fréquence d'échantillonnage), filtrée par un passe-bande à 900 Hz ; amplitude selon la charge ; panoramique et distance par roue en vue extérieure. |
| Turbo | Suralimentation (`BoostBar`), pédale | Sifflement de 1,8 à 5,2 kHz avec la suralimentation, plus soufflement de soupape à la levée de pied au-dessus de 20 % de suralimentation. Seulement si la voiture a un turbo (`AudioProfile.HasTurbo`, posé par l'hôte depuis `Turbo.MaximumBoostAbsoluteBar > 1`), sans `audio.pipeEngine`, et que la banque Studio ne joue pas déjà l'événement turbo. |
| Frein moteur | `EngineBrake01`, régime | Grondement grave (passe-bas à 220 Hz) modulé aux explosions (régime / 60 × 2, estimation neutre) ; niveau selon le frein moteur et le régime. |
| Buffeting | Vitesse de l'air relative et sillage estimé (`AeroTelemetry`), dérive, décrochage | Souffle de bruit passe-bas à 55 Hz, niveau en carré de la vitesse de l'air (plein à 70 m/s), irrégularité (rafales de 1,5 Hz) d'autant plus profonde que le sillage, la dérive ou le décrochage sont grands. Le sillage est estimé par `1 - vitesse de l'air / vitesse sol` au-delà de 20 m/s : un vent de face ou de dos le fausse. Entendu en vue extérieure pour 15 %. |

**Pas de double compte avec la vibration de caisse.** La vibration de caisse (`CabinVibrationSynth`) vient de la force de suspension à la cadence physique : elle ne dépasse pas la moitié de cette cadence (200 Hz à 400 Hz) et sa chaîne livrée reste sous 380 Hz. Le claquement des dents est synthétisé à la fréquence des dents, sans dépendre de la cadence physique (400 Hz compris), dans une bande plus haute (900 Hz) ; en vue intérieure il ne compte que pour 35 % (`RumbleInteriorShare`). Les deux se superposent donc sans se recouvrir, mais le dosage est à régler à l'oreille.

## Canal tactile

`HapticModel` (niveaux par canal, pur) et `HapticSynth` (signal) alimentent une sortie `IHapticOutput` : `FmodHapticOutput` (`RacingGame.Audio.Fmod`) ouvre un second système FMOD Core sur le périphérique choisi, sans toucher au système du jeu. Le signal combine la force de suspension de chaque roue (seconde file `PhysicsSession.HapticVibration`, copie de `CabinVibration`), le régime moteur, le blocage ou le patinage et les chocs. Les niveaux (`HapticLevels`) sont aussi publiés dans la télémétrie sortante. Réglages, hypothèses et limites : [telemetrie-sortante.md](../../docs/telemetrie-sortante.md). Désactivé par défaut ; jamais essayé sur un second périphérique ni sur un vibreur.

## Pluie

`RainAudioSynth` (synthèse gérée, sans FMOD, sans allocation, graines fixes, `Reset(tentative)`), montée sur le DSP Core à côté des essuie-glaces ; `RainAudioSpec` (défauts dans `AudioProfile.Rain`, valeurs de départ à régler à l’écoute) :

- **Pluie** : bruit rose passe-bas dont la coupure (1,5 à 7,5 kHz, plus basse en vue intérieure) et le niveau suivent l’intensité de pluie lissée de la météo de l’hôte (`WeatherInputs.Rain`, relayée par `AudioRuntime.Update(..., rain01)` puis `IAudioBackend.SetRain`). Sortie exactement nulle sans pluie ni gerbe.
- **Toit (vue intérieure)** : impulsions aléatoires, cadence `RoofImpactsPerSecond · intensité · (1 + vitesse / RoofSpeedReferenceMps)`, plus un fond étouffé (`InteriorBedGain`). La vue extérieure entend le fond seul.
- **Pneus** : un souffle large bande (500 Hz à 6 kHz) par roue, niveau `1 - exp(-gerbe / SprayReferenceKgPerS)` avec la gerbe `WheelTelemetry.Emission.WaterSprayKgPerS`, placé à la roue (pan et distance en vue extérieure, gain unité en vue intérieure).
- **Crissement** : le niveau de [`StudioAudioMapper.RawSkid`](#crissement-des-pneus) est atténué de `AudioProfile.WetSquealAttenuation` (0,6) selon `AudioWheelState.Wet01` (poids « mouillé » de l’empreinte ou profondeur d’eau / 1 mm) ; inchangé au sec.
- **Essuie-glaces** : le broutement disparaît avec le frottement mouillé ([Vitre mouillée](#vitre-mouillée)).
- **Manifeste** : `audio.studioParameters.rainIntensity` (« rain_intensity ») et `tireSpray` (« tire_spray ») sont réservés aux événements d’une future banque Studio ; la couche synthétisée ne les lit pas.

Contrôles : course `a-pluie-essuie-glace-gt3r` (plan 127). À écouter en jeu : niveau relatif pluie / moteur, impacts du toit en vue intérieure, souffle des pneus, tous les réglages de `RainAudioSpec`.

## Crissement des pneus

Un pneu crisse quand sa bande de roulement glisse sur la route, pas quand il travaille fort : une GT3 en appui à la limite reste silencieuse, un blocage, un patinage ou une dérive s'entendent. `StudioAudioMapper.RawSkid` calcule par roue un niveau de 0 à 1, produit de quatre facteurs :

- **Saturation** : rampe de `onsetSaturation` à `fullSaturation` sur `WheelTelemetry.TireSaturation`, la saturation du modèle à brosses (1 = toute l'empreinte glisse, soit l'angle de dérive ou le taux de glissement de pic du pneu lui-même, à sa charge et sur sa surface). Sous le départ, silence quelle que soit l'adhérence utilisée.
- **Vitesse de glissement** : rampe de `onsetSlideSpeedMps` à `fullSlideSpeedMps` sur `WheelTelemetry.SlideSpeedMps` (vitesse de la gomme par rapport à la route). Une manœuvre lente ne crisse pas ; un patinage à l'arrêt crisse.
- **Charge** : `Fz / TireReferenceLoadNewtons`, borné à 1. La référence est la charge statique d'une roue (masse de la voiture × g / 4, `AudioProfile.WithTires`) : une roue délestée crisse moins fort. Sous `minTireLoadNewtons` (150 N), silence.
- **Revêtement** : part de l'empreinte sur asphalte sec, mouillé ou vibreur (`AudioWheelState.Paved01`). Pas de crissement dans l'herbe, le gravier, le sable ou la terre. L'eau atténue ensuite le niveau (section [Pluie](#pluie)).

Les quatre seuils sont une caractéristique de la gomme : bloc `squeal` de chaque entrée de `physics.tires.compounds.list`, lu pour le composé monté (`VehicleConfigLoader.TireSqueal`, défauts dans `TireSquealSpecs.Default`).

| Champ | Rôle | Unité, bornes | Défaut |
|---|---|---|---|
| `onsetSaturation` | saturation où le crissement commence | sans unité, 0,2 à 5 | 1,15 |
| `fullSaturation` | saturation du plein niveau | au-dessus du départ, 10 au plus | 2,5 |
| `onsetSlideSpeedMps` | vitesse de glissement où le crissement commence | m/s, 0 à 20 | 1,5 |
| `fullSlideSpeedMps` | vitesse de glissement du plein niveau | m/s, au-dessus du départ, 60 au plus | 8 |

Les défauts sont ceux d'un slick de course, dont la bande lisse et la gomme tendre ne crissent qu'une fois toute l'empreinte en glissement. Un pneu sculpté ou plus dur commence plus tôt : les pneus pluie livrés déclarent 0,9 et 2,0. Valeurs estimées, à régler à l'écoute.

Mesure sur la Porsche 992 GT3 R en slicks, virage de 100 m de rayon : saturation maximale 0,81 à 94 % de la vitesse limite et 1,11 à 97,5 %, niveau nul dans les deux cas ; plein niveau quand la voiture sort large. Contrôles : `tests/RacingGame.Audio.Tests/Son/TireSquealScenarios.cs` (appui tenu et sortie large sur la simulation, composés livrés, mappage, valeurs refusées).

## Chocs, frottement et réverbération

- **Chocs de roue** (`ImpactCause` : butée, atterrissage, bosse de bordure) : transitoire de la synthèse modale (`ImpactSynth`), joué sur les vibreurs. Désactivable par `WheelImpactsEnabled`.
- **Chocs de carrosserie** : synthèse (`ImpactSynth`) dominée par le bruit : claquement large bande de quelques millisecondes, bruit filtré par matière (grésillement pour le béton, la glissière et les panneaux ; souffle sourd pour les pneus), modes inharmoniques courts pour la couleur seulement, fréquences et amplitudes tirées de la graine à chaque choc (±12 %, ±35 %). Un mode long et fixe sonne comme une cloche : la glissière, la plus résonante, tombe sous −20 dB en 0,25 s. Plus, si des échantillons sont déposés, la couche « froissement » lue par l'hôte (`content/audio/impacts/`, voir son README et `impacts.json`). Sans échantillons, la couche reste muette ; les fichiers présents viennent d'Assetto Corsa (usage personnel seulement). Désactivable par `BodyImpactsEnabled`.
- **Frottement de caisse** (`ScrapeSynth`) : bruit filtré dont le niveau suit la charge de glissement et la fréquence suit la vitesse de glissement ; s'arrête en quittant le contact.
- **Réverbération** (`ReverbModel`) : niveau de la partie humide et durée de traîne selon l'enveloppe acoustique ; sous un pont ou une passerelle, la traîne se défait en 0,5 à 1 s. Désactivable par `ReverbEnabled`.

### `audio.json` (réglages utilisateur)

Fichier `audio.json` dans le dossier de réglages de l'hôte, lu à la première lecture ; absent ou invalide, les valeurs par défaut s'appliquent (tout actif, 0 dB).

| Clé | Défaut | Effet |
|---|---|---|
| `reverbEnabled` | `true` | Réverbération |
| `wheelImpactsEnabled` | `true` | Chocs de roue |
| `bodyImpactsEnabled` | `true` | Chocs et frottement de carrosserie |
| `impactVolumeDb` | `0` | Volume des chocs, borné à −24 / +6 dB |
| `output` | `Auto` | Écoute : `Auto`, `Headphones` ou `Speakers`, prise au prochain démarrage ([détail](#casque-ou-haut-parleurs)) |
| `drivingSoundVolumeDb` | `0` | Volume des sons de conduite synthétisés (vibreur, turbo, frein moteur, buffeting ; boîte, pneus, air et caisse de la voiture synthétisée), borné à −24 / +6 dB |

### `content/audio/acoustics-tuning.json`

Réglage de `ReverbTuning`, sans code : `wetMinDb` (−30), `wetMaxDb` (−9), `interiorWetOffsetDb` (−6, décalage en vue intérieure), `decayMinMs` (300), `decayMaxMs` (1600), `smoothingSeconds` (0,5). Bornes lues à l'exécution ; une valeur hors bornes est ramenée dans l'intervalle permis.

## FMOD Studio et manifeste véhicule

Repli facultatif : cette section ne vaut que pour une voiture sans `audio.pipeEngine`, ou si l'option « Sons de la voiture synthétisés » est désactivée.

`FmodCoreAudioBackend` encapsule un seul système Core. Si le manifeste véhicule déclare `audio.bank`, il crée à la place un système Studio (seule source du son moteur) (`fmodstudio.dll` 2.04, `src/RacingGame.Audio.Fmod/Bindings/fmod_studio.cs`) qui possède ce même système Core, puis charge les banques maîtres en mode normal et la banque du véhicule **sans bloquer** (`LOAD_BANK_FLAGS.NONBLOCKING`, `ALLOW_MISSING_PLUGINS` à l'initialisation car les banques Assetto Corsa citent des plugins absents).

- L'hôte résout les banques par le magasin de contenu (`StudioBankLocator`) : un fichier réel est streamé par FMOD, sinon les octets sont copiés depuis le magasin et chargés en mémoire (export PCK : `StudioBankSource`).
- Une **Master bank 2.04 est nécessaire pour entendre quoi que ce soit** : sans le bus master qu'elle définit, les événements passent de `STARTING` à `STOPPED` sans son (constaté avec `fmod_bank_inspect --play`). La banque voiture seule se charge et s'instancie, mais reste muette.
- Si le moteur Studio s'arrête 30 images de suite, la couche se désactive avec un message dans le journal (plus de son moteur ; les vibrations continuent). Les banques maîtres se déclarent dans `studioMasterBanks` (strings bank d'abord). Les événements sont résolus par GUID (`{…}`), les chemins `event:/…` ne marchent qu'avec une strings bank.
- `StudioAudioMapper` (pur, sans FMOD ni allocation, testé en headless) convertit l'état véhicule en `StudioFrame` (paramètres bornés selon l'inventaire de la banque) et les `AudioDiscreteEvent` en `StudioOneShot`. `FmodStudioLayer` applique ces valeurs (identifiants de paramètres résolus une fois ; chaque source 3D est orientée comme la caisse, car les banques modulent le son selon cet angle) depuis `Update()`, appelé par l'hôte ; la boucle physique n'appelle jamais FMOD.
### Rôles branchés

- Rôles branchés : `engineExt`/`engineInt` (`rpms` borné à 20000 / 15000, `throttle` = charge), `limiter` (démarre sur le rupteur réel, `decay` 0 puis 1 à l'arrêt), `gearExt`/`gearInt` (un déclenchement par passage, même à travers le point mort ; `state` = `gearUpState` 1 ou `gearDownState` 0 — correspondance supposée, à confirmer à l'écoute), `backfireExt`/`backfireInt` (`throttle`), `transmission` (`drivetrain_speed` en km/h 0–350, `throttle`), `skidExt`/`skidInt` (une instance par roue, volume = niveau de [crissement](#crissement-des-pneus) lissé, seuil avec hystérésis), `wind` (`speed` km/h 0–500, `air_pressure` fixé à 1).
- Autres boucles : `wheel` (une instance par roue, `speed` en km/h, `inflation` 1 — 0 est le son d'un pneu à plat —, muette sans contact), `bodywork` (`susp_travel_speed` = plus grande vitesse d'amortisseur / `suspensionFullSpeedMps`), `tractionControlExt`/`Int` (`decay` 0 tant que l'antipatinage laisse moins de 97 % du couple, puis 1), `turbo` (voitures suralimentées : `boost` = pression au-dessus de l'atmosphère / `turboFullBoostBar`, `bov` et `bov_decay` au lever de pied).
- Pétarades (`audio.backfire`, `BackfireScheduler`) : rafale au lever de pied et un coup au passage montant pédale enfoncée, à haut régime. Son seul : la physique et les flammes des clients ne changent pas ; l'anti-lag de la simulation reste joué à part. Une voiture avec `audio.pipeEngine` n'a pas ce planificateur, même quand l'option ramène à la banque.
### Vues, rupteur et manifeste

- Intérieur/extérieur : la vue intérieure (gain de vue déjà fourni à `SetCabinVibration`) pilote un fondu equal-power de 80 ms entre variantes `_int` et `_ext`; les boucles tournent en continu, sans redémarrage. Les variantes `_int` sont placées au listener, les `_ext` sur le moteur ou la roue.
- Studio est la seule source moteur, passages, retours de flamme et crissements. La vibration d'habitacle (`CabinVibrationSynth`) reste active et reçoit `studioCabinVibrationGain` tant que la banque est prête. Banque absente, DLL absente, chargement en erreur ou aucun événement résolu : message dans le journal de l'hôte, pas de son moteur, vibrations seules.
- Rupteur : l'événement `limiter` de la banque est muet sous FMOD 2.04 (constaté avec `fmod_bank_inspect --play`, quels que soient `decay` et l'angle). Le rupteur se traduit donc par un léger frémissement du volume des boucles moteur (`StudioFrame.LimiterChop`, ≈ 10 Hz, facteur 0,8–1 : jamais de silence, la coupure et le rebond de régime de la simulation font le reste) tant que `LimiterActive` est vrai. Un limiteur FMOD (plafond −1,5 dB) est posé sur le master quand Studio est actif : moteur Studio et vibration d'habitacle cumulés saturaient.
- Non branchés : `gear_grind` (aucun passage raté dans la physique), `door` et `horn` (pas de commande), `transmission_ext` de la Cup (hors des événements standard d'Assetto Corsa) ; `wheel` reçoit `brake` et `suspension_damage` à 0. Bus et VCA : la banque n'en contient aucun.

Manifeste (`audio`, tous optionnels) : `bank` (chemin relatif au package, défaut aucun = pas de son moteur), `studioMasterBanks`, `studioEvents` (objet rôle → `{guid}` ou `event:/chemin`, défaut aucun ; rôles ci-dessus), `backfire`, `studioParameters` (noms et bornes des paramètres Studio, ci-dessous), `studioCabinVibrationGain` ([1, 8], défaut 1), `cabinVibration` (section ci-dessus), `minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`. `audio.studioParameters` (optionnel ; chaque champ absent garde le défaut de la banque Porsche 992 GT3 R, qui ne déclare que `engineRpmScale`) :

- noms `rpm` ("rpms"), `throttle` ("throttle"), `state` ("state"), `windSpeed` ("speed"), `drivetrainSpeed` ("drivetrain_speed"), `airPressure` ("air_pressure", fixé à 1), `decay` ("decay")

- bornes `engineExtMaxRpm` (tr/min, 20000), `engineIntMaxRpm` (tr/min, 15000), `transmissionMaxKmh` (km/h, 350), `windMaxKmh` (km/h, 500)
- `turboFullBoostBar` (bar, 1), `suspensionFullSpeedMps` (m/s, 0,5), `gearUpState` (1), `gearDownState` (0), `engineRpmScale` (facteur appliqué au régime simulé avant les bornes moteur, ]0, 2], défaut 1) ramène la plage de régime de la voiture dans celle où la banque a été enregistrée (au-delà, les boucles moteur d'une banque sont muettes). Noms non vides, bornes positives et finies, `engineRpmScale` dans ]0, 2], sinon `InvalidDataException`. Les noms et bornes sont résolus une fois à la construction du mapper (aucune allocation par image). Un rôle d'événement absent de `studioEvents` reste muet sans erreur. Scénario : `tests/RacingGame.Audio.Tests/Son/StudioAudioScenarios.cs` (`tests/RacingGame.Audio.Tests/Son/`). Inventaire de la banque Porsche : `tools/fmod_bank_inspect` (`artifacts/porsche-fmod-bank/inventory.json`). La licence de redistribution des binaires FMOD, y compris `fmodstudio.dll`, doit être confirmée avant toute distribution.
