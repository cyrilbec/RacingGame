# Enregistrement et rejeu de commandes

Un replay est un en-tête, l'état initial du véhicule et le flux des commandes de conduite (`DriverInputs`) indexées par pas du solveur. Il ne contient ni pose ni image clé : le rejeu **re-simule** les commandes dans une `PhysicsSession` réelle. Le noyau est dans `src/RacingGame.Session/Replay/` (namespace `RacingGame.Session.Replay`) et ne dépend pas de Godot. Le client Godot sait les rejouer (voir [Rejeu dans le client](#rejeu-dans-le-client)).

## Composants

| Type | Rôle |
| --- | --- |
| `ReplayFile` | Conteneur : `ReplayHeader`, `VehicleSpawn` initial, tableau de `DriverInputs` (la commande du pas `n` est `Commands[n - 1]`). `Write`/`Read` sur un flux, `Save`/`Load` sur un chemin. Au plus `MaxSteps` = 5 000 000 pas (plus d'une heure à 1 000 Hz). |
| `ReplayHeader` | Version du format, identifiants de véhicule et de circuit, empreintes SHA-256 de leur configuration, version du solveur, fréquence de physique, origine (`Player`, `VirtualDriver`, `Other`), mode de dégâts (`Off`, `VisualOnly`, `Full`, réappliqué au solveur au rejeu), paramètres libres du pilote (texte contre texte), résultat d'intégrité facultatif. |
| `ReplayIntegrity` | Résultat de la course d'origine : chrono, portes franchies, pose finale. `FromStep` le lit sur une `PublishedStep`. |
| `ReplayRecorder` | Décorateur d'`IDriverCommandSource` : relaie `GetCommand`, `Reset` (qui démarre un nouvel enregistrement), `UsesTarmacAssist`, `SteeringLockExcessRadians` et `SteeringReadTimestamp`, et mémorise la commande de chaque pas. `ToFile(header, spawn)` fige l'enregistrement. Une session qui n'en reçoit pas ne paie rien. |
| `ReplaySource` | `IDriverCommandSource` qui sert les commandes pas à pas (`StepNumber` 1 à N). Après la dernière : commande neutre (`Brake` = `NeutralBrake` = 0,2, sans gaz ni braquage, rapport, type d'embrayage et sélection de cockpit de la dernière commande) ; `IsFinished` vaut vrai dès que la dernière commande a été servie ; `Reset()` repart du pas 1. |
| `ReplayCompatibility` | `Check(header, ReplayEnvironment)` rend un `ReplayVerdict` : `Exact`, `Avertissement` ou `Refus`, avec un message en français. |
| `ReplayHash` | `Sha256Hex` (octets, flux, texte) et `OfFile(chemin)`, en hexadécimal minuscule (64 caractères). |
| `ReplayCommand` | `AreIdentical(a, b)` : égalité sur les bits exacts (NaN, -0 et champ de cockpit absent compris). |

L'appelant fournit les identifiants et les empreintes (le noyau ignore où sont les packages). Exemple d'usage : envelopper la source de la session par un `ReplayRecorder`, jouer le tour, puis `recorder.ToFile(header, spawn)` avec `Integrity = ReplayIntegrity.FromStep(dernierePublication)` ; au rejeu, `new ReplaySource(ReplayFile.Load(chemin))` dans une session neuve, `Reset(file.Spawn)`, puis autant de `Advance()` que `StepCount`.

## Format du fichier (version 9)

Tous les entiers sont en petit-boutiste.

```
conteneur (48 octets)  "RGRP" | version u16 (=4) | compression u16 (=1, Brotli)
                       | longueur du contenu u32 | longueur compressée u32 | SHA-256 du contenu (32 octets)
données                contenu compressé en Brotli (longueur compressée octets), rien ensuite
contenu                chaînes (longueur 7 bits + UTF-8) : véhicule, circuit, empreinte véhicule, empreinte circuit, version du solveur, signature du mode de calcul (version 4 et suivantes), livrée du joueur (version 6 seulement)
                       fréquence i32 | origine u8 | mode de dégâts u8 | nombre de paramètres i32 | (clé, valeur)* triés par clé
                       intégrité : présence u8, puis chrono f64, portes i32, position 3×f32, orientation 4×f32
                       état initial : position 3×f32, orientation 4×f32, rapport i32
                       commandes : pas i32 | plages i32 | longueurs (entiers 7 bits)
                       puis, par plans d'octets, l'écart XOR de chaque plage avec la précédente :
                       drapeaux (3 plans), puis 12 mots × 4 plans (11 en version 3 et 4)
```

Une commande est représentée par douze mots de 32 bits (volant, accélérateur, frein, frein à main, embrayage, rapport demandé, puis niveaux d'ABS et d'antipatinage, décalage de répartition de freinage, forme de pédale et cartographie moteur du cockpit, palette de récupération hybride) et un mot de drapeaux de 24 bits : les bits 0 à 17 sont attribués (sept booléens, la position de l'essuie-glace sur deux bits, l'impulsion de balayage, le feu de pluie, cinq indicateurs de présence des champs du cockpit, car `null` et `0` sont deux valeurs différentes, le bouton de push-to-pass au bit 16 et le déploiement hybride au bit 17) et les bits 18 à 23, réservés, sont refusés à la lecture. Un fichier de version 3 ou 4 se relit avec le mot de la palette à zéro et les deux drapeaux à faux (plan 112). Les flottants sont stockés en float32 exact, **sans perte**. Les commandes identiques consécutives forment une plage

- les plages sont ensuite écrites par plans d'octets sur l'écart avec la plage précédente, ce qui laisse à zéro les octets de poids fort d'un signal lisse avant la compression Brotli. L'écriture est reproductible octet pour octet (paramètres triés, aucun horodatage).

Tailles mesurées : un tour de l'ovale synthétique piloté par l'IA (13 924 pas) pèse environ 53 Ko, un tour d'Imola (63 082 pas, 157 s) environ 300 Ko. Un flux de 160 000 pas qui varient à chaque pas fait environ 0,9 Mo avec des signaux lisses et 2,8 Mo avec des flottants aléatoires (pire cas) ; le scénario impose moins de 4 Mo.

### Sections hybrides (version 7), corrections (version 8), objets mobiles et barrières (version 9)

La charge utile v7 est celle de la v6 suivie de quatre sections (cinq pour une course hybride), chacune précédée de sa longueur (entier 7 bits) ; vides pour une course solo (`ReplayFile.Hybrid` nul, aussi pour les v3 à v6). Entiers en LEB128, signés en zigzag.

- **Participants** : `ParticipantId`, `VehicleId`, `LiveryId`, empreinte du véhicule et `CarDescription` (octets bruts) de chaque voiture, joueur compris.
- **États** : pour le joueur, un échantillon tous les `round(Hz / 60)` pas (17 à 1 000 Hz) ; pour les autres voitures, selon leur mouvement (voir ci-dessous). En colonnes (une colonne par champ, écart avec l'échantillon précédent de la même voiture). Quantification (`HybridStateSample`) : position 1/1 024 m, prédite par les vitesses (seul le résidu est écrit) ; quaternion × 8 191, vitesse linéaire × 20, vitesse angulaire × 100, vitesse des roues × 2, braquage et suspension × 1 000, éclaboussures × 10, profondeur d'eau × 1 000, hors-piste × 255, écrasement × 1 000, plus drapeaux et masque des roues cassées. La pose relue est à moins de 1 mm de la pose publiée.
- **Contacts du joueur** : à chaque pas où l'attente de contact du joueur a changé, l'état absolu (`PendingContactState`, flottants bruts) après la résolution contre les fantômes (`VehicleSimulator.ReadPendingContact` / `WritePendingContact`).
- **Effets de piste** : à chaque application des lots d'effets des autres voitures, les cellules de gomme puis d'eau écrites, valeur brute lue après application (OU exclusif avec la dernière valeur de la même cellule, par plans d'octets). À l'écriture du fichier, seules les écritures que la voiture du joueur peut lire sont gardées (`HybridEffectFilter` : le joueur passe à moins de 15 m le long de la route entre cette écriture et la suivante de la cellule) ; les traces des autres voitures loin de sa trajectoire ne sont pas rejouées.
- **Sillage du joueur** (cinquième section, écrite seulement si une des quatre autres n'est pas vide) : le `AeroWake` (traînée, appui, déficits) que le joueur subit, à chaque pas où il change ; il agit sur la physique du joueur et ne se recalcule pas sans les voitures.

- **Objets mobiles touchés par les autres voitures** (version 9, toujours présente, vide sans contact) : à chaque pas où une autre voiture a changé l'état d'un objet mobile (`MobileObjectWorld`, un seul état partagé par toutes les voitures), l'état absolu de cet objet après les contacts de toutes les voitures et avant la mise à jour du monde (`mobiles.Advance()`) : nombre d'entrées, écarts de pas, indices, puis en colonnes de plans d'octets (OU exclusif avec l'entrée précédente) la vitesse linéaire, la vitesse angulaire et l'impulsion normale du pas, soit sept flottants bruts (28 octets avant compression) par entrée. Un contact ne change ni la pose, ni la fenêtre de force, ni la rupture, ni la grille des objets bougés : ce que `Advance` en relit se déduit de ces valeurs (l'objet est réveillé, son temps de repos remis à zéro, il rejoint la liste des objets bougés). Le rejeu les écrit au même endroit du pas, après le contact du joueur avec les objets.
- **Barrières de pneus où une autre voiture porte** (version 9, toujours présente, vide sans contact) : à chaque pas où une barrière est résolue avec le contact d'au moins une autre voiture, la compression et le pic résultants, et, si le joueur fait partie des appuis retenus, le point et l'impulsion qu'il a reçus : nombre d'entrées, écarts de pas, indices de barrière, indicateurs, puis huit flottants bruts en colonnes (33 octets avant compression par entrée). Les pas où aucune autre voiture ne charge la barrière, ou où la barrière ne fait que se détendre, ne sont pas écrits : le rejeu les recalcule avec le joueur seul et obtient les mêmes bits. Le rejeu applique ces valeurs, dans l'ordre de résolution des barrières, à la place de la résolution de cette barrière.

Le filtre spatial des effets ne s'applique qu'à la gomme : l'eau se propage d'environ une cellule par pas (flux non local), donc toutes ses écritures sont gardées, sinon le joueur diverge (constaté à 15 m et 30 m).

Le label d'un échantillon d'IA est `pas - retard` (le temps propre de la voiture, les IA tournent à une cadence propre) ; l'enregistreur compare chaque nouvel état à ce que le rejeu reconstruirait depuis le dernier échantillon (`RemoteCarBody.ReplayGives`, mêmes formules que `InterpolateTo`) et n'échantillonne l'état précédent que si un état intermédiaire s'en écarte de plus de 4 mm, 2,5 mrad, 0,1 m/s, 8 mm de débattement, 0,2 rad de braquage ou 30 rad/s de roue ; au plus tard un intervalle et demi (25 pas à 1 000 Hz) après le précédent, et un dernier à la fin de la tentative (`PhysicsSession.FlushHybridRecording`).

**Rejeu hybride** : `SessionComposer` compose `ReplayRaceConnection` (ni serveur ni IA). Le joueur est re-simulé depuis ses commandes ; les cellules de piste et le sillage sont réinjectés en début de pas, les attentes de contact (`WritePendingContact`) en fin de pas, aux pas enregistrés ; la résolution des contacts contre les fantômes est coupée. Les IA sont affichées depuis leurs états enregistrés, interpolés (Hermite en position, Slerp en orientation, extrapolation d'au plus un intervalle) par le mode rejeu de `RemoteCarBody` / `RemoteCarSet`. Mesuré (Sebring, 60 s, 8 IA, pluie et gomme) : état du joueur identique au bit à chaque pas ; erreur de pose des IA 4,1 mm sur les poses exactes (pas où l'IA a été simulée), 4,8 cm contre l'escalier publié à 550 Hz. Les objets mobiles et les barrières de pneus sur lesquels les IA ont agi sont réinjectés à leur pas (version 9) ; avant elle, ils n'étaient pas reproduits et le joueur divergeait s'il les heurtait ensuite. Le replay envoyé au serveur en réseau (`ReplayUpload`, `NetworkReplay`) passe par le même codec : il porte les mêmes sections.

L'enregistrement (`HybridReplayRecorder`, branché par `PhysicsSession.HybridRecorder`) est préalloué par blocs de 1 024 entrées, comme `ReplayRecorder` ; l'hôte le crée dès qu'il y a des adversaires. `ReplayCompatibility.Check` compare en avertissement l'empreinte de chaque participant.

### Lecture et fichiers invalides

Les versions 3 à 9 sont lues (la 9 ajoute deux sections toujours présentes, les objets mobiles et les barrières de pneus décrits plus haut, lues vides avant elle, ce qui garde le comportement d'avant ; la 8 ajoute une dernière section, toujours présente, les bascules du rollback du joueur (réseau simulé, plan 138) : nombre d'entrées, puis par entrée l'écart de pas, la longueur et l'état du solveur du joueur après la bascule, rechargé au début de ce pas à la lecture ; vide hors réseau simulé ; la 7 ajoute les sections hybrides décrites plus bas ; la 5 ajoute les commandes de push-to-pass et d'hybride, la 6 la livrée du joueur : `ReplayHeader.LiveryId`, présentation seulement, vide avant la 6, ce qui donne la livrée par défaut ; le rejeu la réapplique au véhicule). La version 3, d'avant le bloc `physicsModel` du manifeste, n'a pas de signature du mode de calcul : elle est lue avec la signature `legacy` (`ReplayHeader.FormatVersion` rend 3). Un rejeu `legacy` est refusé (`ReplayCompatibility`) : l'ancien mode de calcul n'existe plus. Un fichier écrit est toujours de version 9.

`ReplayFile.Read` valide la signature, la version, la méthode de compression, les tailles annoncées (contenu ≤ 256 Mo), la longueur exacte du contenu décompressé, la somme de contrôle SHA-256, les bornes de chaque champ (fréquence, nombre de pas et de plages, chaînes, drapeaux, valeurs finies pour les poses) et la cohérence des comptes (somme des longueurs de plages = nombre de pas ; aucun octet en trop). Les versions 1 et 2 ne sont plus lues : elles sont refusées avec une demande de régénération (la version 3 ajoute le mode de dégâts, voir [degats.md](degats.md)). Tout fichier tronqué, de signature ou de version inconnue, altéré ou incohérent lève `InvalidDataException` avec un message en français. Un octet altéré dans le flux Brotli sans effet sur le contenu décompressé (bit inutilisé) est lu à l'identique : la somme de contrôle porte sur le contenu.

## Garanties de déterminisme

Avec une grille de gomme, les paramètres `rubber.level` et `rubber.sha256` figurent dans l'en-tête ; la grille initiale est jointe au fichier sous le nom `<fichier>.rubber.bin` au format RRB1. L'empreinte est vérifiée au chargement : une annexe absente, invalide ou altérée entraîne un refus. La grille est quantifiée à la précision RRB1 au début de chaque essai pour permettre sa reproduction exacte. La version 2 de RRB1 enregistre aussi les débris de piste ; une annexe de version 1 reste lisible, avec une couche de débris initialement nulle, son empreinte étant vérifiée sur l'annexe d'origine, et une nouvelle sauvegarde l'écrit en version 2 avec une empreinte actualisée.

Un rejeu sans ces paramètres simule sans gomme, même si le circuit a une carte de référence.

Météo, état initial de la piste et composé de pneus (`ReplayConditionsCodec`, `ReplayConditions`) sont aussi des paramètres de l'en-tête, sans changer la version du format : `weather.scale` (accélération du temps météo), `weather.key.000`, `weather.key.001`… (une clé par ligne : temps météo en s, intensité, nuages, température de l'air, séparés par des points-virgules, flottants au format aller-retour), `water.initial` (`FromWeather`, `Dry`, `Damp`, `Wet`, `Soaked`) et `tire.compound` (nom du composé). Une session sèche, sur piste sèche et avec le composé par défaut n'ajoute aucun paramètre. Au rejeu, `SessionComposer` impose ces conditions au circuit, quelles que soient celles du menu : un rejeu sans ces champs se relit sec, sans erreur

- un champ illisible lève `InvalidDataException`, et un composé que le véhicule n'a pas est refusé (`ReplayConditionsCodec.ResolveCompound`, message avec la liste des composés). La chronologie est rejouée par le temps simulé : l'état du solveur et `TrackWaterState.ContentHash` sont identiques au bit près (scénario `météo et rejeu`).

L'heure de séance (`SkyStartUtcTicks`, `SkyRate`, `SkyMode`, plan 90) fait partie de `ReplayConditions` ; un fichier sans ces champs se rejoue en mode 0 (heure fixe, comportement actuel).

La simulation est déterministe à version identique : mêmes binaires, même véhicule, même circuit, même fréquence, mêmes commandes indexées par pas, même état initial donnent les mêmes états. Le scénario `Replay : un tour de l'ovale…` le vérifie : un tour de l'ovale piloté par l'IA est enregistré, écrit dans un flux mémoire, relu puis re-simulé dans une session et un `VehicleSimulator` neufs ; l'état publié (`VehicleState` complet et `StageStatus`) est identique **au bit près à chacun des pas**, ainsi que le chrono, les portes et la pose finale. Aucune tolérance n'est nécessaire.

Ce que le replay ne garantit pas :

- un autre solveur, un autre compilateur ou un autre processeur peut changer les arrondis (sinus, racines et fusions multiplication-addition des flottants dépendent du matériel et de la version du runtime) : le rejeu est alors seulement approximatif, ce que l'en-tête ne peut pas détecter ;
- la version du solveur est `SolverRevision.Current` (11) ; la révision qui suit le calcul est `PhysicsModelRevision.Current` (7), écrite dans `fingerprints/solver-m1.json` (`physicsModelRevision`) et incrémentée avec toute empreinte de référence modifiée. Une modification du code qui laisse ces empreintes inchangées ne change ni l'une ni l'autre ; Les empreintes SHA-256 des configurations du véhicule et du circuit sont le second garde-fou ;
- le replay rejoue les commandes, pas la décision du pilote : une commande appliquée à un état légèrement différent (autre solveur) ne se corrige pas en cours de route et l'écart peut croître d'un virage à l'autre ;
- la source rejouée ne reproduit ni `UsesTarmacAssist` ni `SteeringLockExcessRadians` (le retour de force de butée logicielle du volant), qui n'influencent pas le solveur.

Le replay ne conserve aucun réglage du client (caméra, FFB, rendu) : seuls comptent les commandes, l'état initial et la configuration du véhicule et du circuit identifiés dans l'en-tête.

## Compatibilité

`ReplayCompatibility.Check` compare l'en-tête à un `ReplayEnvironment` (`ReplayEnvironment.Current` pré-remplit la version du solveur) :

| Verdict | Cas |
| --- | --- |
| `Refus` | Véhicule différent, circuit différent, fréquence de physique différente (les commandes sont indexées par pas et n'auraient plus de sens), révision du solveur différente (`SolverRevision`, vérifié : `ReplayCompatibility`), ou mode de calcul différent (`PhysicsModelSignature`, plan 108 : `legacy` pour une grille entièrement historique, sinon `m<révision>|opp=550|<voiture>:<révision>,…` joueur d'abord ; un fichier d'avant la version 4 vaut `legacy`). Le message nomme toutes les causes, et les deux signatures. Changer un paramètre du bloc `physicsModel` ne change que l'empreinte du véhicule (avertissement) ; changer de mode refuse. |
| `Avertissement` | Empreinte de configuration du véhicule ou du circuit différente, ou empreinte non vérifiable (absente de l'en-tête ou de l'état courant). Le rejeu est possible, mais le résultat peut différer. |
| `Exact` | Tout concorde. |

Un changement de comportement qui ne modifie ni la révision du solveur ni le `vehicle.json` du véhicule n'est signalé par aucun verdict.

Le format lui-même n'est jamais accepté à moitié : une version inconnue est refusée à la lecture (`InvalidDataException`), avant toute comparaison.

## Ligne de commande (`RacingGame.DevTools`)

- `--ai-lap <véhicule> --stage <id> --record <fichier.rgreplay>` : l'`AiDriver` (rythme 85 %, ligne centrale) conduit un tour de la spéciale `<id>` avec le véhicule `<véhicule>` ; le replay est écrit (origine `VirtualDriver`, paramètres `driver` et `pace`, empreintes SHA-256 des fichiers `vehicle.json` et `stage.json` utilisés, résultat d'intégrité). Code de sortie 1 si le tour n'est pas terminé (le fichier est alors écrit quand même).
- `--ai-mode optimal` (avec `--ai-lap`) : le tour enregistré est celui de la recherche du chrono optimal (`OptimalLapSearch`, [README de l'IA](../src/RacingGame.AI/README.md)) au lieu du tour régulier. Le replay contient le tour d'échauffement (une boucle) puis le tour lancé
  - paramètres du pilote `mode=optimal`, `pace`, `warmupLaps`, `lapSeconds` (tour lancé) et `regularSeconds`. `Integrity.ElapsedSeconds` porte le temps du tour lancé, car le chrono de la session s'arrête à la première arrivée, c'est-à-dire à la fin de l'échauffement : en rejeu dans le client, le chrono affiché s'arrête donc là, et le tour lancé se poursuit à l'écran. Pas de replay écrit si aucun tour valide n'est trouvé (code de sortie 1). La recherche est bornée par un budget en durée réelle (120 s par défaut) : sur une machine plus lente, elle s'arrête plus tôt et le tour retenu peut être plus lent (mesuré à Imola : 129,96 s en 5 itérations ici, 128,13 s avec la recherche complète).
- `--replay-info <fichier>` : affiche l'en-tête, la durée, l'état initial et le résultat enregistré. Code de sortie 2 si le fichier est illisible.

## Enregistrement des tours du joueur

L'hôte enregistre les tours du joueur (`GameHost.Recording.cs`) ; ni un pilote injecté ni un rejeu ne produisent de tour du joueur :

- un essai est écrit s'il franchit l'arrivée ou, sinon, s'il dure au moins 30 s simulées (`MinimumRecordedSeconds`) ; à l'arrêt de l'hôte, l'essai en cours est traité comme s'il se terminait par un reset. L'écriture se fait en tâche de fond ; un échec est un avertissement du journal ;
- dossier `replays/` sous les données utilisateur ; chaque fichier s'appelle `<aaaammjj-hhmmss>_<véhicule>_<circuit>.rgreplay` (suffixe `-2`, `-3`… si le nom existe) et est visible dans le sélecteur **Rejouer un replay…** ; l'annexe de gomme est écrite à côté (`.rubber.bin`) ;
- le dossier garde au plus **50 fichiers horodatés** (`MaxTimestampedReplays`) : au-delà, les plus anciens sont supprimés (avec leur `.rubber.bin`) ;
- `last.rgreplay` est une copie du dernier tour enregistré (avec son annexe) ; la rotation ne le supprime jamais.

Le rejeu d'un fichier de révision différente est refusé (voir [Compatibilité](#compatibilité)).

## Rejeu dans le client

Le client refait le tour avec la vraie simulation (même `PhysicsSession` que pour conduire), en remplaçant les périphériques par un `ReplaySource`. Il profite donc du HUD, des caméras (suivi, capot, intérieur, libre), de l'audio et du chrono habituels. Aucune physique n'est ajoutée au client.

**Lancement.**

- En ligne de commande : `godot --path src/clients/RacingGame.Client.Godot -- --replay chemin/vers/tour.rgreplay` (ou l'exécutable exporté avec `-- --replay ...`). Le jeu lance le rejeu directement ; en cas de refus, le message est écrit dans le journal.
- Depuis le launcher : page **Partie**, choix d'un rejeu (sélecteur de fichier `*.rgreplay`). Le choix du véhicule, du circuit, de l'essence et du poids du pilote est ignoré : l'en-tête désigne le véhicule et le circuit, la masse du pilote et l'essence sont ceux du manifeste (le replay ne les enregistre pas).

**Chargement et compatibilité.** La résolution de la requête de démarrage (`IHostStartup.LoadSessionRequest`) délègue à `HostReplays.TryPrepare` (hôte), qui lit le fichier (`ReplayFile.Load`), vérifie que les identifiants de l'en-tête sont des identifiants de package valides, retrouve `vehicles/<véhicule>/vehicle.json` et `stages/<circuit>/stage.json` dans le contenu, calcule leurs empreintes SHA-256 sur les octets des fichiers (comme `--record` du headless) et appelle `ReplayCompatibility.Check`. Le rejeu tourne à la **fréquence du replay**, quel que soit le réglage de fréquence du jeu ; une fréquence que la simulation ne gère pas (`SimulationRate.SupportedFrequenciesHz`) est comparée à la fréquence par défaut, et le refus la nomme.

| Cas | Comportement |
| --- | --- |
| Fichier absent, tronqué, altéré, de version inconnue ; identifiant de véhicule ou de circuit illisible ; véhicule ou circuit non installé ; fréquence non gérée | Refus : message clair dans le launcher et dans le journal, aucun changement de scène, aucune exception non gérée. |
| Empreinte du véhicule ou du circuit différente, version du solveur différente | Avertissement : le bandeau orange reste affiché pendant tout le rejeu, et la lecture démarre **en pause** au premier pas (Espace pour la lancer). |
| Tout concorde | Lecture immédiate, sans bandeau d'avertissement. |

L'état initial est le `VehicleSpawn` enregistré dans le fichier, pas celui que le circuit calculerait aujourd'hui.

**Touches** (dédiées au rejeu, décidées par l'hôte (`InputRouter`) ; elles ne sont pas dans le catalogue de commandes de `RacingGame.Controls` car ce ne sont pas des actions de conduite reconfigurables) :

| Touche | Effet |
| --- | --- |
| Espace | Pause / reprise (après la fin du replay, recommence). |
| Page haut / Page bas | Vitesse suivante / précédente : 0,25×, 0,5×, 1×, 2×, 4×. |
| Retour arrière, ou la touche « Recommencer » du profil (R par défaut) | Redémarre au pas 1, en lecture. |
| Échap | Pause de l'hôte (`PauseArbiter`, décompte de reprise de 3 s) ; Maj+Échap quitte. |

Les actions de caméra du profil (vues, caméra libre, FOV, siège) fonctionnent comme en conduite.

**Vitesse variable.** `RealtimePhysicsLoop.TimeScale` (0,05 à 8, 1 par défaut) ne change que l'écart entre deux échéances de la boucle : le solveur garde son pas fixe, chaque pas est calculé dans l'ordre et la commande est indexée par numéro de pas, donc l'état au pas N est identique à toutes les vitesses (scénario `échelle de temps de la boucle…`). L'interpolation d'affichage suit l'horloge de simulation. Une vitesse que la machine ne peut pas tenir est absorbée comme une échéance tardive (le rejeu va simplement moins vite, sans changer le résultat). Le son suit le temps simulé : hors 1× il est déformé, ce n'est qu'un confort d'écoute.

**Fin.** Quand le dernier pas enregistré est publié, la simulation est mise en pause et le message « Replay terminé » s'affiche (Espace ou Retour arrière pour revoir). La pause est demandée à l'image suivante : quelques pas de commande neutre (frein léger) peuvent s'être exécutés après le dernier pas enregistré.

**Retour de force et périphériques.** Le retour de force est inactif en rejeu (l’hôte ne confie pas la boucle au FFB en rejeu) et aucun volant n'est requis. Les barres d'entrées du HUD montrent les pédales **enregistrées** ; le braquage affiché est l'angle réellement appliqué. Les réglages du cockpit (ABS, antipatinage, cartographie…) modifiés pendant le rejeu n'ont aucun effet : les commandes enregistrées font foi.

**Limites.** Un seul replay à la fois, pas de saut à une date (aller plus loin = re-simuler depuis le début, ou accélérer), pas de fantôme ni de comparaison, pas de ralenti sélectif par image. La remise en route après une pause peut exécuter quelques pas avant que la pause voulue soit réappliquée.

### Pas fixe hors ligne

`HostOptions.OfflineStep` (faux par défaut ; `offline_step` de `rg_host_options`, option `-rgofflinestep` du client Unreal) sert au rendu image par image, où la boucle temps réel donnerait des poses dépendantes de la durée de chaque image. Aucun thread de simulation n'est lancé (`RealtimePhysicsLoop.StartOffline`) : chaque `GameHost.Tick` avance la simulation, dans le thread appelant, de la durée reçue multipliée par la vitesse de lecture (`AdvanceOffline` : 16 ou 17 pas pour 1/60 s à 1 000 Hz, la fraction est reportée). Les pauses et le redémarrage se comportent comme avec la boucle. La même suite de durées donne les mêmes poses au bit près, quel que soit le temps passé entre deux images (scénario « natif : rejeu à pas fixe »). Une durée longue est calculée en entier avant le retour de l'appel. Refusé sans rejeu.

### Rendu en images

Même tâche et mêmes sorties dans les deux clients : `frame_%06d.png` dans `-Out` (défaut `captures/rejeu/<nom>-<moteur>`), puis `video.mp4` si ffmpeg est présent (`RACINGGAME_FFMPEG` ou PATH).

- Unreal : `tools/unreal/render-replay.ps1 -Replay <fichier.rgreplay>`, à pas fixe, en qualité `cinema` (Lumen poussé) ou `pathtracer`, avec les caméras TV, poursuite et embarquée. Paramètres, modes et limites : [README du client Unreal](../src/clients/RacingGame.Client.Unreal/README.md). Non essayé à ce jour : ni rendu ni script.
- Godot : `tools/godot/render-replay.ps1 -Replay <fichier.rgreplay> [-Fps] [-Duration] [-Resolution]`, qui lance la console Godot avec le Movie Maker (`--write-movie`, `--fixed-fps`) et les arguments `--replay <fichier> --offline-step --replay-cams` ; pas de mode `pathtracer`, pas de `-Start` (0 seulement).

## Limites

- Un seul véhicule par replay, une seule tentative (un `Reset` de l'enregistreur recommence l'enregistrement).
- Le rejeu complet se fait par re-simulation : aller à une date donnée coûte la simulation de tous les pas précédents.
- Pas de comparaison de tours ni de fantôme : le client rejoue un seul replay à la fois (voir les limites du rejeu dans le client plus haut).
- Version courante 4, version 3 encore lue (signature absente, lue `legacy`) : les fichiers d'une autre version sont refusés, sans migration. Les versions 1 et 2 ne sont plus lues : le message demande de régénérer le replay (`--ai-lap … --record`) ; `tools/verify.ps1` régénère ses replays à chaque lancement.

## Vérification

Le mode rejeu du client est vérifié par [`tests/godot/verify_stage_replay.gd`](../tests/godot/verify_stage_replay.gd), lancé par `tools/verify.ps1` sur des replays produits par `RacingGame.DevTools` avec `--ai-lap … --record` (un tour complet de Sebring, un tour d'un Sebring raccourci dont `stage.json` diffère, un circuit absent du jeu) : refus sans crash (fichier absent, tronqué, texte, circuit absent), véhicule et circuit de l'en-tête, progression sur l'axe de la piste, pause qui fige la simulation, reprise, vitesses 1× et 4×, redémarrage, avertissement avec départ en pause, fin en pause avec message. `verify.ps1` lance aussi le jeu normal avec `-- --replay` et contrôle la ligne `Replay playback:` du journal. Aucun chrono absolu n'est vérifié. Scénario `échelle de temps de la boucle…` : cadence proportionnelle et états identiques au pas près.

Tests `Replay : …` (`tests/`) ([`ReplayScenarios`](../src/RacingGame.Harness/ReplayScenarios.cs) ; l'enregistrement et la lecture d'en-tête sont dans [`ReplayScenariosTool`](../src/RacingGame.DevTools/ReplayScenariosTool.cs)) : aller-retour au bit près de tous les champs, taille bornée, transparence du décorateur, tour d'ovale re-simulé à l'identique, fichiers invalides refusés, compatibilité. Voir le [catalogue des contrôles](../tests/README.md).

## Signalements en jeu

Client Godot seulement. Le bouton **Signaler** (touche T par défaut, assignable à un bouton de volant) se maintient pour parler. L'hôte écrit sous `<données utilisateur communes>/retours/` un dossier par signalement, au format de [tools/retours/FORMAT.md](../tools/retours/FORMAT.md) : `retour.json` (contexte à l'appui, écrit en dernier), `voix.wav`, `essai.rgreplay` (essai du joueur du départ au relâchement, avec `essai.rgreplay.rubber.bin` si la piste a une gomme de départ) et `capture.png` (déposée par le client, `HostEventKind.ReportCapture`).

- Appui de moins de 0,4 s : pas de voix. Voix limitée à 60 s. Une pause, un reset ou l'arrêt du jeu bouton tenu terminent ou figent proprement le replay.
- Sans micro (`audio`), sans enregistrement local (réseau, pilote injecté : `replay`) le dossier est écrit avec `null`. Rien pendant un rejeu.
- `commit` : suffixe de la version informative de l'assemblage de l'hôte (commit au moment de la compilation ; les modifications non commitées n'y figurent pas).
- Après la session : `dotnet run --project src/RacingGame.DevTools -c Release -- --retour <dossier>` rejoue l'essai et en écrit la télémétrie ([tools/retours/README.md](../tools/retours/README.md)).
- Code : `RacingGame.Host/Report/`, `ReplayRecorder.TrySnapshot` (le replay est copié sans arrêter la simulation), `FmodVoiceRecorder`. Contrôles : « signalement : … » (`tests/RacingGame.Reference.Tests/Ports/SignalementTests.cs`, palier `reference`).
