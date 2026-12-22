# Moteur physique de RacingGame

`RacingGame.Physics` fournit un solveur de véhicule en C# indépendant de Godot. Il fait évoluer un châssis rigide, le débattement des quatre roues et leur vitesse de rotation. Le client et le programme headless peuvent le piloter avec la même session à pas fixe. [Schémas de l’architecture](../../README.md#architecture)

La direction du solveur reçoit l’angle de colonne en radians. `VehicleSpecs.MaximumRoadWheelAngleRadians` fixe l’angle maximal central des roues avant (0 à 0,75 rad ; 0,52 rad si la valeur est absente ou nulle). `SteeringRatio` transforme cet angle en angle de colonne ; le solveur borne l’entrée à cette limite avant de calculer les angles de roue individuels et l’Ackermann.

## Repères et pas de simulation

Le solveur utilise le repère ISO 8855 et les unités SI. **+X** pointe vers l’avant, **+Y** vers la gauche et **+Z** vers le haut. La pose publiée suit le point de référence du véhicule au centre de masse nominal du manifeste. Les positions des composants et des sphères dans le manifeste sont données dans le repère géométrique de la voiture, dont l’origine se trouve au sol nominal, à mi-distance entre les deux essieux. Le sol nominal sert de référence avant l’affaissement des ressorts.

La session appelle le solveur au pas fixe de la fréquence choisie (`SimulationRate`) : 2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz et 0,5 ms à 2 000 Hz. Le jeu démarre à 1 000 Hz (`SimulationRate.DefaultFrequencyHz`) ; 400 Hz est la cadence de référence des scénarios, de l’IA et de `default(SimulationRate)` (`PhysicsSession.ReferenceFrequencyHz`). Les commandes regroupent l’angle du volant, l’accélérateur, les freins, le frein à main, l’embrayage et le rapport demandé. Le solveur retourne un `VehicleFrame` avec la pose, les vitesses, le régime et des mesures facultatives, dont les compressions et la rotation des roues. `PhysicsSession` évalue les franchissements de la spéciale à partir des états bruts consécutifs et publie le véhicule et le statut de la spéciale dans un même `PublishedStep`. [Contrat](Contracts/IVehicleSimulation.cs) · [Session](../RacingGame.Session/PhysicsSession.cs)

`RealtimePhysicsLoop` cadence la session à la fréquence choisie (1 000 Hz par défaut ; 400, 800 ou 2 000 Hz selon le réglage global) sur un thread dédié et transmet le dernier état complet via `TripleBuffer<PublishedStep>`. À 2 000 Hz, une échéance de 1 ms regroupe deux pas du solveur. Les pas sont fixes et les échéances monotones ; la boucle borne les rafales de rattrapage (`RealtimeLoopOptions.MaxCatchUpBatches`, 4 par défaut) et filtre les publications des anciens essais dès la demande de reset. La boucle temps réel (`RealtimePhysicsLoop`) est créée et arrêtée par `GameHost` (`RacingGame.Host`). Le headless peut aussi appeler la session directement. [Boucle temps réel](../RacingGame.Session/RealtimePhysicsLoop.cs)

`VehiclePresentationInterpolator` conserve les deux dernières publications reçues pour l’essai courant et calcule la pose selon leur écart de temps simulé. Son horloge reste dans les deux pas de simulation précédant la publication la plus récente et repart de la première publication du nouvel essai. Godot applique la pose interpolée à la voiture et à la caméra. Le chrono du HUD provient du `StageStatus` brut du dernier `PublishedStep`. [Interpolation](../RacingGame.Session/VehiclePresentationInterpolator.cs)

`SimulationSetup` fournit les réglages du véhicule (`Specs`), la surface (`Surface`) et, en option, la requête de collision latérale (`Barriers`), l’atmosphère, la limite de stand (`PitLimitKph`), le modèle de force des pneus, les états de gomme (`Rubber`) et d’eau (`Water`), le mode de dégâts (`Damage`) et `AdvancesTrackState` (faux pour une voiture adverse qui partage l’état de piste). Le thread propriétaire appelle `Reset` puis `Step`. Les vitesses de roue sont signées en rad/s, les compressions sont en mètres et les températures de disque et de pneu en °C. La présentation du pneu inclut les moyennes, la pression, l’usure et un instantané valeur des 96 cellules thermiques/usure. Les mesures groupées suivent l’ordre avant gauche, avant droite, arrière gauche, arrière droite. Une mesure facultative vaut `null` lorsqu’elle est absente. [État du véhicule](Contracts/IVehicleSimulation.cs) · [Modèle et réglages des pneus](../../docs/tire-model.md)

À chaque pas, le solveur traite la demande de rapport, calcule le couple moteur et évalue les charges aérodynamiques et les quatre contacts. Le couple transmis du pas précédent sert de prédiction au modèle d’adhérence à basse vitesse. Le solveur de transmission utilise les nouveaux efforts longitudinaux et les freins pour calculer ensemble le couple transmis et la rotation des roues. Le solveur avance ensuite la caisse et traite les impacts. [Implémentation](VehicleSimulator.cs)

## Aérodynamique

Le bloc facultatif `physics.aerodynamics` associe une polaire de carrosserie, des appendices et une carte d’appui, et `SimulationSetup.Atmosphere` règle la densité et le vent monde. Les efforts rejoignent le bilan continu de la masse suspendue avant le balayage de collision. Un manifeste sans bloc aéro utilise le seul terme de traînée `aerodynamicDragKgPerMeter`. `PhysicsTelemetry.Aero` donne le dernier état calculé et le HUD reçoit les ouvertures de l’aéro active dans le `VehicleFrame`. [Architecture, signes et calibration](../../docs/aerodynamics.md)

## Châssis et répartition des masses

Quand le manifeste fournit `massComponents`, le chargeur somme les masses et calcule le centre de gravité comme la moyenne des positions pondérée par les masses. Chaque inertie propre est donnée autour du centre du composant, selon des axes parallèles à ceux du châssis. Le théorème des axes parallèles transporte ces inerties au centre de gravité total. Le solveur utilise les trois termes diagonaux et les trois termes hors diagonale, ainsi que le terme gyroscopique `ω × (Iω)` dans le calcul de l’accélération angulaire, avec l’inertie effective (roues comprises) de `BuildBodyResponse`, comme la résolution.

Les rotors portés par la caisse y ajoutent leur moment cinétique (`VehicleSimulator.Gyro.cs`) : pour chaque roue `L = I_roue·ω_roue·axe` donne `ω × L` et, aux roues avant, `I_roue·ω_roue·(vitesse de braquage)·(pivot × axe)` ; le vilebrequin (axe longitudinal, rotation DIN 1940 soit vers l’arrière, `I_e` du moteur) donne `ω × L_e + I_e·α_e·axe`. Avec un différentiel monté sur la caisse, la réaction du couple moteur autour de X s’annule avec celle du renvoi d’angle : seuls ces termes d’inertie restent. La précession des roues avant a une composante sur l’axe de pivot, ajoutée au couple de direction (`WheelTelemetry.GyroscopicPivotMomentNm`, comprise dans `SteeringPivotMomentNm`) ; le terme de braquage lui est orthogonal. L’inertie de rotation des roues en accélération (`I_roue·α_roue`) n’est pas ajoutée. [Calcul des propriétés de masse](Configuration/MassAndCollisionConfiguration.cs)

Sur terrain plat, la fraction statique à l’avant vaut `0.5 + xCG / empattement`. Déplacer le moteur dans le manifeste change cette fraction et l’inertie. Une différence d’inertie de lacet peut donc subsister entre deux voitures de même masse et de même répartition statique. Le solveur place les roues et les volumes de caisse par rapport au centre calculé, y compris en cas de décalage latéral.

## Terrain, empreinte des pneus et suspension

Le terrain fournit une hauteur, une normale et une surface sous chaque point d’interrogation. Une requête peut renvoyer une deuxième surface accompagnée de sa fraction. Herbe, gravier, sable et terre utilisent le catalogue global `surfaces.json`. [Interface de terrain](Track/ITrackQuery.cs) · [Terrain de la spéciale](Track/ImportedTrack.cs)

La géométrie du pneu utilise le rayon et la largeur configurée par essieu (`tires.frontModel.widthMeters` / `rearModel.widthMeters`) ainsi que l’orientation de l’axe de roue, braquage compris. Le solveur place la sonde au point d’appui d’un pneu à bords arrondis dans la direction du sol. La pénétration et la vitesse normale à cet appui déterminent la charge du pneu. Selon l’orientation de la roue par rapport à la normale de la piste, les efforts de bande de roulement diminuent progressivement sur l’épaule. Un appui sur le flanc transmet uniquement une charge normale.

Quand l’empreinte est configurée, le solveur échantillonne le point d’appui et jusqu’à quatre points, devant, derrière et sur les côtés. Il corrige la hauteur des sondes par la courbure du pneu et retient la hauteur de support la plus élevée. Les sondes situées à moins de 4 cm de cette hauteur contribuent à la normale et à la part de chaque surface, avec une pondération double au centre. Le solveur calcule les efforts pour chaque profil présent et les moyenne selon ces parts. Deux demi-dimensions nulles activent l’échantillonnage ponctuel. L’appui sur le flanc utilise une seule sonde.

Sur sol meuble, chaque roue s'enfonce progressivement selon sa charge, sa vitesse et son glissement. Le compactage et la poussée du sol produisent des forces supplémentaires au contact, indépendamment de la limite d'adhérence du pneu ; le fond plat peut toucher la surface et y frotter. La rugosité des surfaces, asphalte compris, est un profil de hauteur de route déterministe (trois ondes, phase tirée de la position, amplitude `rugosité × écrasement statique du pneu`) ajouté à l'écrasement du pneu, nul sur les vibreurs : elle n'injecte aucune force propre et la réponse ne dépend pas de la cadence du pas. [Modèle et paramètres](../../docs/PHYSICS.md#sol-meuble)

Avec `unsprungWheel` configuré sur les deux essieux, chaque roue a sa propre masse et se déplace le long de l’axe vertical du châssis. La déformation radiale et l’amortissement du pneu fournissent la charge normale. Le ressort, l’amortisseur et la barre antiroulis transmettent des efforts axiaux au châssis, auquel les guides transmettent aussi les efforts et l’inertie transversaux des roues. Les butées hydrauliques agissent en fin de compression et des impulsions de contrainte limitent le débattement aux deux extrémités. Le solveur extrait la masse et l’inertie des roues des propriétés totales du manifeste. L’assiette initiale tient compte de la compression des ressorts et de l’écrasement des pneus. [Suspension du solveur](VehicleSimulator.Suspension.cs)

Un manifeste sans `unsprungWheel` utilise la compression géométrique déduite directement de la piste. Pour un appel à `Step` plus long que 2,5 ms (jusqu’à 10 ms, borne du pas), le solveur utilise des sous-pas de 2,5 ms au maximum. [Paramètres de suspension](Contracts/VehicleComponentSpecs.cs)

## Cinématique de suspension

Cette section décrit le modèle livré : la cinématique de suspension par points d'ancrage.

### Référence de la Porsche 992 GT3 R en roue coulissante

Modèle à roue coulissante, celui des essieux sans bloc `kinematics` : la roue coulisse sur l'axe vertical du châssis, la géométrie de direction est en pentes (carrossage, pincement, levier, chasse, déport, Ackermann). Les scénarios de cinématique le prennent pour référence (`LegacyPorsche`). Mesures à 400 Hz sur sol plat sec, sans rugosité (angles du châssis tirés de l'orientation de la caisse, tangage négatif = nez bas).

| Mesure | Valeur |
| --- | --- |
| Roulis en virage établi, rayon 60 m à 80 km/h | 0,96 deg à 0,84 g (1,15 deg/g) |
| Roulis en virage établi, rayon 150 m à 150 km/h | 1,02 deg à 1,18 g (0,87 deg/g) |
| Plongée au freinage ABS de 250 à 80 km/h (118 m en 2,61 s) | tangage de 0,04 à -0,81 deg (environ 0,85 deg de plongée) |
| Cabrage en accélération pleine charge (0 à 150 km/h) | tangage de 0,17 deg à l'arrêt à 0,5-0,6 deg dès 10 m/s, soit environ 0,4 deg de cabrage |
| Valeur absolue du couple au volant, virage lent (60 m, 80 km/h) | 30,8 N·m |
| Valeur absolue du couple au volant, virage rapide (150 m, 150 km/h) | 44,9 N·m |
| Vibreur (arête 7 cm, 9 m/s), pic de variation du couple de colonne | 4,04 N·m (3,13 N·m sans mécanique de direction), voir [force-feedback.md](../../docs/force-feedback.md#référence-physique-seule) |
| Braquage induit sur vibreur | nul par construction : l'angle de roue vient de la colonne et de l'Ackermann, la suspension ne braque pas la roue |

Les scénarios « cinématique » comparent le double triangle à ce modèle, avec la tolérance annoncée dans chaque contrôle.

### Spécification du modèle

- Cinématique précalculée au chargement (double triangle, biellettes sans masse, rotules parfaites) en tables sur la grille débattement × course de crémaillère ; interpolation bilinéaire en pas de simulation, sans allocation.
- Efforts par les travaux virtuels : l'effort sur le débattement et sur la crémaillère est la transposée de la jacobienne de la pose appliquée aux efforts et au moment du contact. Le couple au volant est l'effort de crémaillère ramené par le rapport de direction.
- Convention : repère géométrique du véhicule, côté gauche renseigné, droit par symétrie ; raideurs de ressort et de barre au combiné.
- Limites : masse des roues portée par le degré de liberté de débattement, inertie des bras négligée ; un essieu multibras est approché par un double triangle équivalent ; pas de souplesse des bras ni des rotules.
- Sans bloc `kinematics`, résultat identique au bit près.

### Intégration au solveur

Un essieu avec `physics.suspension.front|rear.kinematics` (`type` : `doubleWishbone` par défaut, `macPherson` avec `strutTop` et un point de jambe en `upperOuter`, `multiLink` à cinq biellettes avec `upperOuter1` et `lowerOuter1` ; `rocker` ajoute un pushrod ou un pullrod, le combiné allant de `springInner` à `rocker.springEnd` ; essieu à roue non suspendue `unsprungWheel` obligatoire) suit les tables ; l'autre garde la roue qui coulisse sur l'axe du châssis. [Intégration](VehicleSimulator.Kinematics.cs) ; tables et lois du combiné : [AxleKinematics](Suspension/AxleKinematics.cs).

- **Débattement** : la compression du solveur (0 en détente complète) vaut la compression statique de référence plus le débattement des tables ; cette référence se déduit de l'équilibre du ressort au combiné. Le centre de roue suit la trajectoire des tables (déport latéral et longitudinal compris), la roue prend leur orientation (carrossage et pincement statiques par `wheelAxis`, défaut l'axe latéral).
- **Efforts** : raideurs de ressort, d'amortisseur (butées hydrauliques comprises) et de barre au combiné et à la biellette, ramenées à la roue par les rapports de levier (travaux virtuels). La roue est une particule sur sa trajectoire : sa dérivée `D` donne l'équation du mouvement (efforts du sol, poids, ressort, moment de contact par la rotation du pivot) et l'effort transmis au châssis (sol plus poids moins inertie de la roue, effort vertical corrigé par l'inertie latérale le long de la pente de `D`). Soulèvement, anti-plongée et anti-cabrage en découlent : la force du pneu sur la trajectoire charge les ressorts de `F·D` de plus ou de moins.
- **Trains indépendants** (plan 109, prompt 02) : le basculeur et la jambe MacPherson ne contraignent pas la roue autrement que par la tringle (portée par le triangle inférieur ou le porte-moyeu) et la droite de jambe ; `KinematicPose` publie le rapport de levier, l'anti-plongée et l'anti-cabrage (frein ou arbre intérieur retranchés, `AntiDive`) et l'effort de levage (`JackingForce`, travail virtuel du patin). L'amortisseur à quatre pentes s'active avec `reboundFastNsPerMeter` et `kneeSpeedMetersPerSecond` dans `hydraulicDampers` (loi historique sinon). Scénarios « parc : trains » ([`ParcTrains`](../RacingGame.Harness/ParcTrains.cs)).
- **Amortisseurs à quatre pentes et butées** : `hydraulicDampers` se lit par essieu (`suspension.front|rear`, qui remplace le bloc commun) et, avec `kinematics`, s'exprime au combiné (pentes et vitesse du combiné, effort ramené à la roue par le rapport de levier au carré). Avec `reboundFastNsPerMeter` et `kneeSpeedMetersPerSecond` la loi est : `F = c_lent · min(|v|, v_g) + c_rapide · max(0, |v| − v_g)`, continue au genou, compression et détente distinctes (la loi historique sans genou reste si l'une des deux clés manque). La butée de compression est progressive : elle s'engage à `bumpStopEngagementTravelFraction` de la course du combiné (depuis la détente complète), son effort monte en `bumpStopForceN · ((x/course − e) / (1 − e))^bumpStopExponent` et s'ajoute au ressort. Elle ne doit agir ni à l'assiette statique ni sous la charge quasi statique maximale (appui maximal, freinage) : `EstimateStaticCompressionMeters` et `EstimateStaticRideHeight` l'incluent mais l'engagement se mesure sur la course totale, d'où la marge à garder.
- **Troisième ressort (« heave »)** : `suspension.<essieu>.heaveSpring` (`rateNPerMeter` > 0, `dampingNsPerMeter` ≥ 0, `gapMeters` 0 à 0,5 m), facultatif, voie cinématique seulement (le chargeur le refuse sans `kinematics`, message `heaveSpring requires … kinematics`). Il agit sur la moyenne `z = (c_G + c_D) / 2` des deux compressions de roue (m depuis la détente complète, comme les ressorts) : effort d'essieu `k (z − jeu) + c ż` dès que `z` dépasse le jeu, la moitié sur chaque roue (travail virtuel, comme la barre antiroulis), donc nul en roulis pur et sans effet sur le roulis. Raideur et amortissement sont à la roue (total d'essieu par mètre de débattement moyen). Dans `AxleKinematics.TravelForce` l'effort s'ajoute au ressort et à la barre, `TravelTangent` ajoute `k/4` de raideur et `c/4` d'amortissement à la roue (le couplage reste explicite, comme la barre), la roue opposée est vue par `_wheelCompressionSpeeds` (vitesses échantillonnées avant tout effort), l'équilibre statique (`AxleKinematics.Create`, `SeedKinematicWheel`, `EstimateStaticCompressionMeters`) en tient compte et `MechanicalEnergyJoules` compte `½ k (z − jeu)²`. Sans la clé : aucun terme, résultat identique au bit près, aucune allocation. Le gain linéaire est nul à raideurs de pompage et de roulis conservées (la matrice de raideur d'un essieu symétrique n'a que ces deux degrés) : il vient du jeu, de l'amortisseur de pompage découplé du roulis ou d'un réglage.
- **Trains liés** (plan 109, prompt 11) : `LinkedAxle` (bloc `kinematics.linked`, interne) porte la poutre de torsion (effort `k_t (q_G − q_D) / t²` par roue, énergie, butée de torsion par impulsion `LimitTwist` qui conserve le pompage) et le pont rigide (matrice de masse 2×2 en coordonnées de roue, centre de roulis et déplacement latéral du Panhard, Watt ou quatre barres). `AxleKinematics.TravelForce`/`TravelTangent` ajoutent la torsion comme la barre antiroulis ; le producteur `linkage` du manifeste (`physicsModel.suspension.producer`) est accepté avec au moins un essieu lié (`tables` refuse un essieu lié, `PhysicsModelSuspensionProducer.Linkage`). Le pont rigide s'intègre comme la roue non suspendue : l'effort généralisé et la tangente de chaque roue sont mis en attente, la roue droite déclenche la résolution 2×2 de la matrice de masse d'essieu `[[m/4 + I/t², m/4 − I/t²], …]` sur les vitesses absolues des deux moyeux (`VerticalDynamics.ImplicitCoupledPairSpeedChange`, Cramer, sans itération ; Euler explicite hors mode nouveau), qui remplace les deux masses de roue ; les butées de course appliquent l'impulsion par l'inverse de cette matrice et l'énergie mécanique la compte. La masse d'essieu comprend les roues, la masse suspendue reste celle du manifeste.
- **Validité** : `kinematics` sans `unsprungWheel`, avec un centre de roue à plus de 5 cm de la demi-voie, un type inconnu ou une géométrie que la tringlerie ne suit pas est refusé au chargement. Avec `physics.steering`, la crémaillère pilote l'essieu avant : `rackTravelPerSteeringRadian` et `rackTravelLimitMeters` sont requis (> 0, la limite ne dépasse pas 0,3 m), et la géométrie de pivot (`front`, `frontLeft`, `frontRight`) comme `ackermannFraction` doivent rester à leur défaut (refusés sinon). Le sens de la crémaillère se déduit de la biellette (angle de volant positif = braquage à gauche), le couple au volant est le travail virtuel sur la course de crémaillère (partition en composantes inchangée). Sans `physics.steering`, l'angle de braquage tourne la roue autour de l'axe vertical du châssis.
- **Écarts connus** : inertie des bras négligée ; effort latéral de la roue (`m D ẗ`) et courbure de la trajectoire (`D'`) négligés ; l'inertie latérale de la roue utilise l'accélération du châssis du pas précédent. Le solveur garde par ailleurs ses approximations de roue solidaire du châssis dans le plan, d'où un résidu vertical de quelques dizaines de newtons en virage établi, déjà présent sur la voie coulissante.
- **Contrôles** (scénarios « cinématique intégrée ») : guide vertical (bras de 50 m) égal à la voie coulissante à 1 % (roulis, transferts, tangage, assiette) ; transfert de charge géométrique `tan(θ) (Fy − 2 m ay)` à 6 % pour des centres de roulis de 0,10 m et 0,20 m ; effort au ressort et tangage d'anti-plongée à 6 % et 15 % ; énergie conservée à 10 % de l'énergie de l'oscillation (autant que la voie coulissante) à 400 et 2 000 Hz ; 0 octet alloué par pas.

## Réglages du garage

`RacingGame.Physics.Setup` : `VehicleSetup` (valeur par identifiant de réglage, vide = origine), `SetupCatalog` (les réglages connus, avec la façon dont chacun se lit et s'écrit dans le bloc `physics`), `VehicleSetupOffers` (ce que la voiture propose : bloc `setup` de son manifeste croisé avec sa physique) et `VehicleSetupApplier` (fonction pure : copie du manifeste dont `physics` porte le réglage). `VehicleConfigLoader.LoadPackage(flux, réglage, diagnostics)` l'applique **avant** `VehicleConfiguration.ToVehicleSpecs`, comme l'essence, la masse du pilote et le composé ; réglage nul ou vide : le chargement habituel, résultat identique au bit près. L'application travaille sur le JSON du manifeste : un réglage dont la donnée physique est absente (amortisseurs à quatre pentes, troisième ressort) n'est pas proposé, sans dépendre d'un type C#. Valeur hors bornes : ramenée à la borne, une ligne de diagnostic ; réglage égal à son origine : rien n'est écrit. Les réglages et leurs données d'origine sont décrits dans `content/vehicles/README.md`, « Réglages du garage ». Le magasin des réglages nommés (`vehicle-setups.json`) est dans `RacingGame.Controls`, la page dans le launcher.

## Gomme sur la piste

La couche **débris** est comprise entre 0 et 1. Le format RRB1 version 2 conserve les trois couches sur 16 bits ; les cartes version 1 restent lisibles avec des débris nuls. Les pneus déposent sur l’asphalte et les vibreurs la contamination qu’ils perdent : facteur `DebrisPerContamination` 1 et rayon `DebrisSplatRadiusMeters` 0,3 m par défaut. Sous une roue chargée, le balayage vaut 0,08 par mètre ; la pluie lessive les débris touchés à 0,06 par seconde. La projection depuis le gravier est réglable par `DebrisThrowPerJoule`, nul par défaut. Ces valeurs sont des estimations à calibrer. Les débris retirent 0,40 × quantité de l’adhérence sur asphalte et 0,45 sur vibreur, au sec comme sous la pluie ; le facteur total est borné à [0,5 ; 1,2].

Une grille en coordonnées route boucle en station, avec des cellules de 0,5 m longitudinalement et 0,125 m latéralement. Elle stocke gomme, billes et débris entre 0 et 1 ; les valeurs sont interpolées bilinéairement et valent zéro hors de la bande. Le format `RRB1` compresse ces champs avec Brotli. Chaque état de session copie sa grille de référence et publie périodiquement un instantané RG8 de gomme et de billes.

L'adhérence est multipliée par `clamp(1 + gainSec × gomme × (1 − humidité) − perteMouillé × gomme × humidité − perteBilles × billes − perteDébris × débris, 0,5, 1,2)` sur asphalte et vibreur. L'humidité vaut 1 sur asphalte mouillé ; sinon elle est continue (`1 − exp(−h / H0)`, voir « Adhérence mouillée et aquaplanage ») quand un état d'eau est branché, et vaut 1 pour une profondeur d'eau positive, sinon 0, quand il n'y en a pas. Les coefficients par défaut (gain sec / perte mouillé / perte billes / perte débris, `RubberSettings`) sont 0,04 / 0,10 / 0,35 / 0,40 sur asphalte et 0,01 / 0,20 / 0,35 / 0,45 sur vibreur. Les autres matériaux sont inchangés. Sans état de gomme, le solveur ignore la gomme.

`DepositPerJoule` et `MarblesPerJoule` valent zéro par défaut. Le dépôt dépend du travail de glissement ; au-delà de 15 000 W (`MarblesThresholdWatts`), les billes sont projetées à 1,2 m (± 0,4 m). Sous une roue chargée à plus de 500 N, elles diminuent de 0,05 par mètre parcouru ; la pluie réduit les billes touchées de 0,02 par seconde. L'intervalle de publication vaut 1 s (instantané lu seulement par l'affichage).

**Écritures différées (plan 136).** Les écritures des voitures du serveur dans la gomme et l'eau ne sont pas faites au pas : `TrackRubberState.JournalOnThisThread` et `TrackWaterState.JournalOnThisThread` (`[ThreadStatic]`) les font enregistrer dans un `RubberDepositJournal` (dépôts de roue, débris posés et projetés) et un `WheelVolumeJournal` à passes (`new WheelVolumeJournal(capacité)`), à capacité fixe, le débordement compté dans `Overflow`. `ReplayJournal` les rejoue dans l'ordre par le code des écritures directes, identiques au bit près à ordre égal, et renseigne un `TouchedCells` (cellules écrites, sans doublon). `ReadCell` et `WriteCells` copient les champs persistants d'une cellule (`RubberCell`, `WaterCell`). Sans journal, rien ne change.
## Météo

`WeatherTimeline` (`Weather/`) est une chronologie pure et déterministe de clés `(temps météo, intensité, nuages, température de l'air)` ; `Evaluate` lisse (smoothstep) entre deux clés, reste constant hors bornes et n'alloue rien. Temps météo = temps simulé × `TimeScale` (1, 5 ou 20 dans les réglages de l’hôte). Les clés sont validées : au moins une clé, valeurs finies, intensité dans [0, 100], nuages dans [0, 1], temps strictement croissants, `TimeScale` > 0.

Échelle d'intensité : 0 donne 0 mm/h ; I dans ]0, 100] donne 0,2 + 79,8 · (I / 100)² mm/h (1 : 0,2 ; 50 : 20,15 ; 100 : 80). Préréglages (`WeatherPresets.Create`) : `Dry`, `Constant` (1 à 100), `PassingShower` (sec 5 min, pic 60, retour à 0 à 20 min), `SettlingRain` (10 à 70 en 20 min), `Drying` (40 à 0 en 2 min), `Random` (épisodes secs ~12 min et pluvieux ~8 min, pics de 15 à 90, 2 h ; xorshift32 interne, même graine donne mêmes clés). Température de l’air : 18 °C moins 0,06 °C par point d’intensité. Valeurs initiales, à calibrer. La pluie et l’air de la chronologie alimentent l’eau sur la piste (section suivante).

## Eau sur la piste

`TrackWaterState` (`Track/`) stocke la profondeur d'eau (m) sur la grille de `TrackDrainageMap` (cellules de 0,5 m en station, environ 0,25 m en travers, bouclage en station). Le pas du solveur est son seul écrivain ; les roues écrivent par `ApplyWheelPass` seulement.

- **Pas par tranches.** `Step(t, dt)` met à jour une tranche de stations (indice = `round(t / dt) mod n`, n = `SliceSeconds / dt`) : toute la grille l'est en `SliceSeconds` (0,25 s). Tableaux préalloués, aucune allocation ; calcul vectorisé (`Vector<float>`), les pas partiels et le reste scalaire font les mêmes opérations. Mesure : environ 18 µs par pas à 400 Hz sur 9 800 x 96 cellules.
- **Pluie.** `h += r · dtw` avec `dtw = dt · TimeScale` et `r` en m/s (mm/h / 3,6e6).
- **Ruissellement.** Eau libre `h_f = max(0, h − capacité)` ; la capacité est la cuvette de la carte plus `TextureRetentionMeters`. Vitesse de Manning `h_f^(2/3) · √max(|∇z|, Smin) / n` le long de la pente de la surface remplie, schéma amont, flux calculés dans un tampon puis appliqués (indépendant de l'ordre de parcours), sous-pas si plus de 0,5 cellule est franchie. L'eau qui sort par les bords de la bande est comptée (`Budget`).
- **Évaporation.** `E20 · (1 + 1,5 · (1 − nuages)) · 2^((T − 20)/10)` mm/h, nulle dès que la pluie atteint `EvaporationRainSuppressionMmPerHour` (air saturé), décroissance linéaire en dessous. La température T vient de l'option `weather.temperature` (air de la chronologie).
- **Roues.** `ApplyWheelPass(station, offset, largeur, vitesse, dt)` retire `h · WheelClearFraction · min(1, v/30) · v·dt/cellule` des cellules sous la largeur ; `WheelLateralShare` de la masse enlevée va aux cellules voisines, le reste est chassé (retour en kg/s, pour les gerbes). Hors bande ou à l'arrêt : 0.
- **Hors bande.** `OffRoadDepthMeters` suit pluie − évaporation − infiltration, borné à `OffRoadHoldMeters`.
- **États.** `Reset` : Dry 0 ; Damp 0,05 mm ; Wet 0,5 mm et cuvettes à moitié ; Soaked 1,5 mm et cuvettes pleines ; FromWeather = 30 min de la première clé sans roue (au chargement, environ 1,4 s sur Imola ; piste sèche si la première clé est sèche).
- **Lecture.** `DepthMeters` (bilinéaire), `Wetness(h, H0) = 1 − exp(−h/H0)`, `PublishIfDue` : instantané R8 (255 · √(h / 5 mm)) toutes les 0,25 s par échange de référence `volatile`, `ContentHash`.

Valeurs initiales à calibrer : `ManningN` 0,015, `EvaporationMmPerHourAt20C` 0,6, `EvaporationRainSuppressionMmPerHour` 1, `WheelClearFraction` 0,6, `WheelLateralShare` 0,3, `OffRoadHoldMeters` 2 mm, `OffRoadInfiltrationMmPerHour` 3, `TextureRetentionMeters` 0,13 mm (macrotexture : l'eau en dessous ne ruisselle pas, elle s'évapore ; sans elle le film sèche en 3 min au lieu de 10 à 40), `MinHydraulicSlope` 0,003 (une cuvette pleine déborde par son seuil), `WetnessReferenceMeters` (H0) 0,28 mm.

### Adhérence mouillée et aquaplanage

`SimulationSetup.Water` (défaut `null`) branche l’état d’eau au solveur ; sans lui, le solveur ignore l’eau. Avec lui, `StepCore` appelle `Step` et `PublishIfDue` une fois par pas, et `StageSetup.CreateWater()` fabrique l'état si `Weather` n'est pas sec.

- **Une projection par roue et par pas** (`Road.Project`, au point de sonde de l'empreinte) : elle donne la hauteur d'eau (`DepthMeters`, ou `OffRoadDepthMeters` hors bande) affectée aux cinq échantillons, la gomme (`GripFactor(matériau, w, ...)`) et le passage de la roue (`ApplyWheelPass`, largeur du pneu, vitesse au sol).
- **Humidité continue** `w = 1 − exp(−h / H0)`, calculée en un seul endroit (`VehicleSimulator.WetnessOf`). L'asphalte partage le poids de l'échantillon entre `TarmacDry` (1 − w) et `TarmacWet` (w) ; les deux entrées portent la hauteur d'eau (émissions et refroidissement inchangés). Vibreur : facteur de catalogue `lerp(sec, mouillé, w)` ; le profil d'asphalte du vibreur passe au mouillé à w ≥ 0,5. Herbe, gravier, sable, terre : `lerp(1, WetFrictionFactor, w)`.
- **Aquaplanage** (`Aquaplaning.Lift`, contrat pneus). Avec un état d'eau, il remplace la rampe de vitesse des profils de surface (`waterDepthMeters`/`aquaplaningSpeedMps`), qui ne s'applique que sans état d'eau : `λ = smoothstep(0,75 v_on ; 1,1 v_on ; v) · (1 − exp(−h_eff / 1,9 mm))`, `v_on = 1,76 √p[kPa] · clamp((3 mm / h_eff)^0,3 ; 1 ; 2,5)`. Adhérence × `(1 − 0,85 λ)` sur les entrées d'asphalte et de vibreur seulement ; la brosse discrétisée tronque son empreinte à `ξ_W = 1 − 2λ` pondéré par la part d'asphalte, sans facteur sur la chasse. `WheelTelemetry.AquaplaningLift01` et `WaterDepthMeters`.
- `TrackWaterState.Fill(h)` impose une hauteur uniforme (scénarios, outils) ; `Road` expose la route de la grille.

## Forces des pneus

La vitesse au point de contact inclut la translation de la voiture et la rotation du châssis. Sa projection dans les axes du pneu donne le glissement longitudinal et l’angle de dérive. Un glissement longitudinal positif signifie que le pneu tourne plus vite que son déplacement longitudinal dans le repère de la roue. Un angle de dérive positif indique un déplacement vers la gauche de la roue.

#### Modèle à brosses

Les efforts de glissement viennent d’un **modèle à brosses** à glissement combiné et pression parabolique dans l’empreinte ([`BrushTireModel`](BrushTireModel.cs)).

- Chaque axe est normalisé par son glissement de saturation : `ux = κ / κ*` et `uy = tan(α) / tan(α*)`.
- La saturation `λ = √(ux² + uy²)` vaut 1 quand toute l’empreinte glisse.
- Sous la saturation, l’effort vaut `μFz · (3λ − 3λ² + λ³)` dans la direction de `(ux, uy)`.
- La raideur initiale vaut donc `3μ / tan(α*)` par unité de charge en dérive et `3μ / κ*` en glissement longitudinal.
- Freiner ou accélérer en virage augmente `λ` et réduit directement l’effort latéral, sans ellipse ajoutée.
- Au-delà de la saturation, le frottement baisse vers sa valeur de glissement selon la vitesse de glissement excédentaire `v_g · (1 − 1/λ)` : `μ = μ_glisse + (μ_pic − μ_glisse) · exp(−v_exc / slidingVelocityScaleMps)`.
- La fraction de glisse se mélange entre l’axe latéral (`lateralSlidingGripFraction`) et l’axe longitudinal (`lockedGripFraction` au freinage, `spinningGripFraction` en motricité) selon la direction du glissement.
- Sur terrain meuble, le profil peut aussi modifier la motricité lors du patinage et ajouter de la résistance au glissement latéral.
- **Résistance au roulement.** Le profil de surface (`rollingResistance`, sans unité, surfaces revêtues, au-dessus de 0,15 m/s) donne un moment `Crr · Fz · r` appliqué à la roue contre sa rotation, jamais un effort retiré de `Fx` : la roue le subit puis la brosse le transmet au sol (en roulement libre `Fx = −Crr · Fz`). Il est dissipatif (il ramène la vitesse de roue vers zéro sans l'inverser, comme le frein), s'estompe sous 1 rad/s et entre aussi dans la prédiction de vitesse de roue du couplage de transmission.
- **Rayon de roulement effectif.** La vitesse de bande (`ω · r_e`) et donc le glissement utilisent `r_e = R − δ/3` ; le rayon chargé `R − δ` reste le bras de levier de `Fx`. La vitesse de roue est bornée par le plus grand de 260 rad/s et de 1,15 fois la vitesse de roue à la coupure moteur sur le rapport le plus long.
- **Approximations de la brosse discrétisée.** Le glissement de base de la carcasse se résout par six itérations de Newton à nombre fixe, sans test de convergence. Les éléments sont classés en adhérence ou en glissement une seule fois par pas, d'après la vitesse de glissement globale du pneu (et non celle de chaque élément) ; cette classe reste fixe pendant les itérations.

#### Frontière du modèle d’efforts

`VehicleSimulator.Tires.cs` appelle directement le modèle à brosses `BrushTireModel` (pentes initiales, `Evaluate`) pour les pentes du solveur et `DiscreteBrushModel` pour l'effort et le moment de chaque roue, sans interface. Il n'existe plus d'ITireForceModel ni d'ancien mode de calcul : une seule voie de calcul, le bloc `physicsModel` est obligatoire.

- **Sensibilité à la charge.** Le coefficient d’adhérence est multiplié par `max(Fz / Fz0, 0.05)^(-loadSensitivity)`, où `Fz0` est la charge nominale du pneu de l’essieu (`nominalLoadNewtons`, à défaut `mg/4`). Une sensibilité positive augmente l’effort maximal moins vite que la charge. Les profils de gravier et d’asphalte se règlent indépendamment.
- **Saturation et glisse.** `peakSlipAngleDegrees` fixe l’angle `α*` où l’empreinte glisse entièrement. `peakSlipAngleLoadExponent` (retiré des manifestes au plan 123, toujours 0) faisait croître cet angle avec la charge relative : `α* = α*0 · clamp(Fz/Fz0, 0.2, 3)^n`, borné à 1,2 rad pour un exposant non nul. L’effort latéral atteint 95 % de `μFz` vers 0,63 `α*`. `lateralSlidingGripFraction` (0 à 1, 0,7 par défaut) est la fraction conservée en glisse rapide. `slidingVelocityScaleMps` (m/s, 4 par défaut) règle la vitesse de cette baisse. La télémétrie publie par roue la saturation combinée (`WheelTelemetry.TireSaturation`, 1 = toute l’empreinte glisse) et la vitesse de la gomme sur la route (`SlideSpeedMps`, m/s).
- **Carcasse et relaxation latérale.** L’angle de dérive utilisé pour produire l’effort tend vers l’angle instantané au fil de la distance parcourue. La longueur vaut `lateralRelaxationLengthMeters × √(Fz/Fz0)` (`Fz/Fz0` borné à 0,2–3), multipliée par `max(0,35 ; 1 − 0,65 λ)` selon la saturation du pas précédent. Une carcasse plus chargée répond donc plus lentement, et la réponse se raccourcit quand la zone de glissement envahit l’empreinte. La valeur zéro donne une réponse immédiate. Le solveur remet la mémoire et la saturation à zéro en l’absence d’appui.
- **Freinage et motricité.** `brakeSlip.peakSlipRatio` et `tractionSlip.peakSlipRatio` fixent le glissement de saturation `κ*`. `lockedGripFraction` et `spinningGripFraction` donnent la fraction conservée à roue bloquée ou en patinage. Sans courbe, `κ* = 3μ / longitudinalSlipStiffness`. La courbe s’applique également en marche arrière. Le frein limite le couple de réaction à l’arrêt et peut maintenir la roue immobile quand le couple disponible suffit.
- **Adhérence statique.** Le solveur accumule la déformation tangentielle de l’empreinte quand la roue se déplace très lentement. Cette déformation permet de porter une force à vitesse nulle, dans la limite fixée par `staticGripMultiplier`. La contribution statique décroît entre 0,25 et 0,75 m/s, selon la vitesse du contact et celle de la bande de roulement, puis le modèle de glissement prend le relais. La perte d’appui remet la déformation à zéro.
- **Température, pression et usure du pneu.** Chaque roue garde une température de carcasse et 24 cellules de bande réparties sur trois bandes latérales et huit secteurs circonférentiels.
  - Le travail de glissement (longitudinal, freinage et blocage compris, et latéral), la charge et la flexion de carcasse chauffent la bande. La puissance dissipée par le frein chauffe uniquement le disque et ne compte pas dans l’échauffement du pneu.
  - La vitesse et l’eau accélèrent le refroidissement vers l’ambiante fixe de 20 °C. La chaleur diffuse entre secteurs et bandes. Le secteur au contact change avec la rotation de la roue.
  - La température de carcasse évolue plus lentement et fait varier la pression estimée par la loi des gaz parfaits autour de la pression de référence du manifeste. La fenêtre d’adhérence, le plancher à froid (`coldGripFloor`, montée linéaire ou courbe lisse par `coldGripCurveExponent`) et la perte en surchauffe sont réglés par essieu ; la pression chaude agit sur μ par les termes `pressureGrip*` de `physicsModel` (optimum vers 2,0 bar sur les GT3). Le couple de carrossage facultatif (`camberAligningMomentArmMeters`) s'ajoute au moment d'auto-alignement de la brosse discrétisée : `Mz = ∓ k γ Fz (1 − saturation)`.
  - L’usure augmente par cellule avec glissement, charge, température et surface, puis réduit l’adhérence.
  - Bornes : bande 20–220 °C, carcasse 10–180 °C, usure 0–100 %, pression 0,5–5 bar. Le reset remet ces états à leur niveau initial.
  - L’instantané est publié avec le `VehicleFrame`. Les valeurs et les coefficients restent estimatifs, non calibrés sur LMU ou sur des données constructeur. [Modèle, paramètres, sources et HUD](../../docs/tire-model.md)

#### Carrossage, carcasse et rendu

- **Carrossage du pneu.** Le carrossage par rapport au sol (suspension, roulis, dévers) alimente, par essieu et sans effet par défaut, une poussée latérale, un μ latéral à optimum et un déport de charge entre les trois bandes (`TireModelSettings`, plus `staticCamberRadians` pour l’arrière). Tous à 0, le solveur est inchangé au bit près. Paramètres, formules : [Carrossage](../../docs/tire-model.md#carrossage) ; course `a-cercle-35m-gt3r` (plan 127).
- **Carcasse du pneu.** `TireCarcass` règle la réponse transitoire, par essieu et sans effet par défaut (`longitudinalRelaxationLengthMeters`, `carcassLateralDampingRatio`). Paramètres, formules : [Carcasse](../../docs/tire-model.md#carcasse).
- **Déformation publiée pour le rendu.** `BrushTireDeformation.Estimate` (interne, pur, sans allocation) convertit l’état du pneu en contrat neutre `TireDeformation` (radial, déport latéral et longitudinal de l’empreinte, inclinaison du sol ; repère de roue ISO 8855). Déports `Δy = Fy / k_y` avec `k_y = Cα / σy` (repli `σy` = 0,25 m) et `Δx = Fx / k_x` avec `k_x = Cκ / σx` (`σx` = demi-longueur d’empreinte, au moins 0,05 m), bornés à ±0,05 m ; inclinaison `−asin(n·Y)` bornée à ±0,3 rad. Le solveur publie le résultat dans `VehicleRenderSnapshot.TireDeformations` (`HasTireDeformations`) ; ces calculs lisent les pentes des brosses mais n’influencent aucun effort, aucun état ni `TireDeflectionMeters`. C’est le seul code qui connaît le modèle à brosses pour cette fonction : un autre modèle de pneus publie le même contrat. Usage visuel : [Déformation visuelle](../../docs/tire-model.md#déformation-visuelle).
- **Émissions des pneus.** `TireEmissionModel` (`Components/Tires/`), remis à zéro au `Reset`, calcule par roue les débits de fumée de gomme, vapeur, gerbe, poussière et projections selon la surface et la puissance de glissement ; sortie seule, publiée en `WheelTelemetry.Emission`. Équations et table : [docs/tire-model.md](../../docs/tire-model.md#émissions--fumée-vapeur-projections).
- **Plat de pneu.** Voir la section « Plats de pneu » ci-dessous.

#### Caoutchouc

Le caoutchouc (grip de pic, réponse au glissement, traînée, glisse) est décrit par un composé par essieu, `physics.tires.compound.front/rear`. Les profils d’asphalte du véhicule le mettent à l’échelle ; les surfaces hors piste utilisent le catalogue global. Les vibreurs utilisent provisoirement le profil d’asphalte sec ou mouillé. Détail des champs : [vehicles/README](../../content/vehicles/README.md). Plusieurs composés (slick, pneu pluie) se déclarent dans `physics.tires.compounds` ; le nom se passe à `VehicleConfiguration.ToVehicleSpecs(tireCompound:)`.

#### Plats de pneu

[`TireFlatSpotState`](TireFlatSpotState.cs), remis à zéro au `Reset` du simulateur, tient, par roue, un profil circonférentiel de 64 cases de matière enlevée (partie non uniforme seulement) et une table de sommes cumulées qui rend `MeanDeficitMeters` en O(1). Formules, calibrage et limites : [docs/tire-model.md#plats](../../docs/tire-model.md#plats).

- Paramètres par essieu dans `TireModelSettings` (`FlatSpotDepthMmPerMJ`, `FlatSpotMaxDepthMm`, défaut 0 = aucun plat, sans lecture et au bit près). La Porsche livre 4,5 mm/MJ et 3 mm (estimation).
- Le solveur dépose l'énergie de glissement du pneu (`tireSlipHeating × dt`, sans la chaleur de carcasse) sur l'intervalle du pas précédent. `Deposit` la répartit sur l'intervalle matériel balayé, élargi de la demi-empreinte, et dilue le dépôt de `2 × demi-empreinte / largeur` : une roue bloquée creuse toute la profondeur (énergie × `FlatSpotDepthMmPerMJ` × 1e-9, mise à l'échelle de l'aire d'empreinte, borné par `FlatSpotMaxDepthMm`), une roue qui roule ne crée aucun motif, quel que soit le pas.
- La normalisation du profil (minimum ramené à 0, plafond, table cumulée) n'est refaite qu'après 0,0001 mm de dépôt cumulé : un roulement sans blocage ne la déclenche presque jamais.
- Sur la roue non suspendue dynamique seulement (`SampleWheel`), le déficit moyen de rayon sous l'empreinte réduit la déflexion du pneu : la charge normale et le rayon sous charge varient une fois par tour de roue (publié en `WheelTelemetry.FlatSpotDeficitMeters`). Une roue sans roue non suspendue ne lit pas le plat.
- Affichage : `VehicleRenderSnapshot.TireFlatSpotDepthMm` (`Vector4?`, mm, AVG/AVD/ARG/ARD) reprend `TireFlatSpotState.DepthMeters` × 1 000 à chaque pas, zéro sans plat. `VehiclePresentation.TireFlatSpotDepthMm` le transmet sans interpolation (dernier échantillon) ; le HUD et le tableau de bord le lisent, rien ne le lit dans le solveur.

## Transmission

La carte moteur donne le couple net à pleine charge. Le solveur calcule le couple de combustion demandé à partir du régime, de l’accélérateur et de la suralimentation. Le frein moteur et la correction de ralenti agissent séparément. Le rupteur réduit progressivement le couple de combustion, puis le suspend jusqu’à la fin de la temporisation et au retour sous le seuil de réarmement. La phase de boîte partage cette commande de combustion. Le régime résulte de l’inertie et des couples aux arbres, y compris lorsque les roues dépassent le seuil de coupure en entraînant le moteur. [Moteur et rupteur](Components/Drivetrain/PowertrainModel.cs)

`engine.idleRpm` reste la consigne moyenne. Si le profil définit `idleCombustionFluctuation`, le couple de combustion appliqué reçoit près du ralenti une modulation périodique liée à la phase de rotation et une variation déterministe d’intensité d’un cycle au suivant. La phase avance avec le régime et le pas d’intégration; l’inertie moteur et les couples transmis aux arbres produisent les variations visibles dans la télémétrie brute. La modulation s’atténue progressivement à plus de 500 tr/min de la consigne et disparaît dès qu’une coupure de combustion est active. Aucun bruit n’est injecté directement dans le régime ni dans le compte-tours. Sans le bloc, aucune modulation n’est appliquée.

L’embrayage relie le volant moteur au côté boîte. En patinage, le couple s’oppose à l’écart de vitesse. Une fois les arbres synchronisés, la contrainte les solidarise tant que le couple nécessaire reste sous la capacité statique. Le calcul tient compte de l’inertie ramenée des roues motrices, de leur résistance et du couple de frein. Le travail de glissement chauffe le disque. La capacité baisse avec la température et se reconstitue en refroidissant. Le convertisseur ajoute un transfert hydraulique, un rapport de multiplication lié aux vitesses de pompe et de turbine et un embrayage de verrouillage progressif. [Solveur et pertes](Components/Drivetrain/PowertrainModel.Drivetrain.cs)

La boîte distingue la demande du rapport engagé, réduit puis rétablit le couple et organise la synchronisation selon le type de boîte. Les rapports assistés sont vérifiés avant le passage et à l’engagement en comparant les régimes qui résulteraient de la vitesse mesurée des roues et de la vitesse longitudinale. La boîte en H à pédale analogique autorise l’accord de régime par le conducteur. La séquentielle à crabots commande la coupure à la montée et le coup de gaz à la descente. [Phases et contrôles de la boîte](Components/Drivetrain/GearboxModel.cs)

Dans un différentiel actif, la précharge est disponible même quand le couple d’entrée est nul. Le verrouillage freine le côté qui tourne le plus vite et applique le couple opposé à l’autre côté. Le couple est borné pour que le verrouillage seul ne puisse inverser leur différence de vitesse en un pas. Le couplage visqueux central transmet `c·Δω` (écart de vitesse entre essieux), quel que soit le couple d’entrée ; seule la limite anti-inversion du pas le borne. Sans `rampLsd`, l’embrayage d’essieu suit la même convention que les rampes : le couple de blocage (gauche moins droite) vaut `préchargeNm + |T|·verrouillage·clutchRampLockFraction` (défaut 0,3), chaque côté portant la moitié.

Les constantes de pilotage des différentiels, de la boîte et du turbo se lisent du [manifeste](../../content/vehicles/README.md) (défauts historiques). La boîte calcule le régime de route à l’engagement avec le rayon des roues motrices (avant en traction, arrière en propulsion, moyenne harmonique en quatre roues motrices).

L’autobloquant à rampes (bloc `rampLsd` du manifeste) borne la différence de couple entre les deux roues d’un essieu : |ΔT| ≤ ½·(ΔT_précharge + L·|T_essieu|). La précharge ΔT_précharge (`preloadNm`) est toujours disponible, même à couple nul. Le taux de blocage L vaut min(1, μ·n·r_f / (r_r·tan θ)), avec θ la pente de rampe en traction (`powerRampDeg`) ou en frein moteur (`coastRampDeg`), μ le coefficient de friction (`frictionCoefficient`), n le nombre de faces (`frictionFaces`), r_f le rayon de friction (`frictionRadiusMeters`) et r_r le rayon de rampe (`rampRadiusMeters`). Le plafond à 1 borne L.

La loi de répartition d'un différentiel d'essieu se choisit par `differentials.<essieu>.kind` (minuscules, défaut `clutch` : autobloquant à lames ou à rampes, calcul de `DifferentialModel`) ; une valeur inconnue est refusée au chargement et le différentiel central ignore la clé ; `spool` est un pont bloqué (`SpoolDifferential`) qui impose l'égalité des vitesses des deux roues à la fin de chaque pas, couple de résistance des pneus compris.

Le couple de frein et la température des quatre disques sont calculés par `BrakeModel` (`Components/Brakes/`). Le frein à main (roues arrière) se règle par `brakes.handbrakeTorqueNm` (N·m, fini, >= 0, défaut 2 400) ; le bloc `brakes.thermal` reste optionnel.

- Les bornes du manifeste sont dans `RampLimitedSlipSpecs`.
- Valeurs de référence (μ·n·r_f/r_r = 1 avec les valeurs des manifestes, donc L = 1/tan θ) : 992 GT3 R, précharge 110 N·m, L ≈ 0,18 en traction et 0,11 au frein moteur ; 992 GT3 Cup, précharge 196 N·m, L ≈ 0,20 et 0,14 ; AMG GT3, précharge 160 N·m, L ≈ 0,16 et 0,10.
- `RampLimitedSlip.Limit` est un calcul pur sans état, appelé par `VehicleSimulator.WheelDrive.cs` quand le différentiel porte `RampLsd`.
- Sans ce bloc, le différentiel reste celui du manifeste, au bit près.

La boîte est choisie une fois par `GearboxBehavior.From(kind)` (`GearboxKind` n’est lu qu’à cet endroit) : chaque effet de passage (blocage des rapports, couple de synchroniseur, rétablissement du couple, crabots) est un booléen ou un facteur nommé, et `GearboxModel.Configure(in specs)` applique le comportement de la boîte du véhicule. Le comportement par défaut est celui de la boîte synchronisée.

`ReadTelemetry()` expose les régimes moteur et arbre, le glissement signé, le couple transmis, la température et les énergies dissipées depuis le reset. Il publie aussi le rapport demandé, le rapport engagé, la phase, le motif de refus, l’état du rupteur, les causes de coupure, les couples de combustion demandé et appliqué et le surrégime mécanique. Le HUD lit le rapport engagé dans la dernière publication. [Télémétrie](Contracts/PhysicsTelemetry.cs) · [Champs et calibrations](../../content/vehicles/README.md#moteur-embrayage-et-boîte)

## Essuie-glaces : moteur, tringlerie et frottement

`Presentation/WiperSystem` (pur, sans Godot, sans allocation par pas) est le système complet ; la session le fait avancer à chaque pas physique (`PhysicsSession.ConfigureWipers`), à partir de la vitesse de l’air et de la force spécifique du véhicule (corps, filtrée à 25 Hz) et du mode de `DriverInputs.Wipers` (`Off` → `Intermittent` → `Low` → `High`) et `WiperSweep` (impulsion « un balayage »). Les durées ne dépendent pas de la fréquence physique (la manivelle avance de ω·dt). La configuration est `visual.wipers` ([manifeste](../../content/vehicles/README.md#essuie-glaces-visualwipers)).

- **Moteur CC** à droite couple-vitesse ω = ω₀·(1 − τ/τs). Les cadences du manifeste sont nominales sous charge nominale (frottement dynamique à la précharge, vitre sèche, sans soulèvement) : le calibrage en déduit τs (`stallTorqueRatio` × couple maximal nominal) et ω₀ de chaque vitesse, tels que le cycle dure exactement 60/cadence (contrôle à ≤ 2 % à 400, 800, 1 000 et 4 000 Hz). Charge plus forte = cycle plus lent ; balai sans appui = plus rapide (vitesse à vide). La vitesse de la manivelle suit la cible avec une pente bornée (`spinUpSeconds`, `brakeSeconds`) ; plancher 5 % de ω₀ (pas de calage franc). Rotor (tr/min) = ω × rapport de réducteur (fixé par `noLoadRotorRpmHigh`). Courant = `noLoadCurrentAmps` + (`stallCurrentAmps` − `noLoadCurrentAmps`) × τ/τs.
- **Tringlerie** : θ(φ) = ½·A·(1 − cos(φ + p)), vitesse nulle aux extrémités ; amplitude signée, phase (0 tandem, π opposition) par balai. Le couple de frottement d’un balai remonte à la manivelle multiplié par |dθ/dφ| ; les couples des balais sont sommés.
- **Commande** : contacteur de parking (`Off` en cours de cycle : le moteur finit le cycle, freine en court-circuit à décélération constante calculée pour s’arrêter exactement sur le parking, puis s’arrête ; événement `Park` une fois par arrêt), `Intermittent` (un cycle à vitesse Low, puis pause `intermittentPauseSeconds` au repos), « un balayage » (un cycle depuis le repos, même en `Off`), changement de vitesse sans discontinuité d’angle (la manivelle est continue).
- **Frottement** par balai et par pas : vitesse de glissement = |dθ/dφ|·ω·rayon ; force normale = précharge × `WiperDynamics.ContactLoadFraction` (précharge moins soulèvement, bornée ≥ 0 ; avec les réglages par défaut le balai ne décolle jamais, la portance ne fait qu’alléger le contact) ; coefficient de Stribeck μ = μd + (μs − μd)·e^(−v/vs) (statique > dynamique) ; intensité d’adhérence-glissement = 1 − v/vs pendant que le moteur tourne (pic aux inversions). Au repos : aucune excitation.
- **Image** : angle commandé de chaque balai + lacet passif réduit (`drivenYawFactor` pendant que le moteur entraîne, lissé sur 0,1 s) ; soulèvement et buffeting inchangés. **Mode `Off` au repos = passif strictement inchangé** (même `WiperDynamics`, mêmes valeurs ; contrôlé).
- **Reset** : balais au repos ; le mode du levier est conservé (il est tenu par `ControlsHost`, comme dans une voiture).
- **Ce que le replay enregistre** : le mode et l’impulsion sont dans `DriverInputs`, donc dans `ReplayCommand` (bits 12 à 14 des drapeaux) : rien d’autre à enregistrer.
- **Sorties** : `VehiclePresentation.Wipers` (`WiperPresentation` : angles, lacets, soulèvements, état du moteur) et, si `audio.wipers`, `WiperAudioSample` dans `WiperAudioQueue` (voir [Audio](../RacingGame.Audio/README.md#essuie-glaces--moteur-et-frottement)). Le terme aérodynamique sur le couple du moteur n’est pas modélisé (seule la portance, via la force normale).
- **Vitre mouillée** : `Host/Presentation/WindscreenWater` (pur, sans allocation ; specs et lois : `WindscreenWaterSpecs`) suit la couverture de chaque secteur angulaire de chaque balai (pluie reçue × (1 + |vₓ|/15) × `CoveragePerMm`, séchage `DryingSeconds` hors pluie) et la vitre hors zone balayée.
  - Un balai qui traverse un secteur entre deux pas l'essuie (reste `ResidualAfterWipe`, film de frottement). Au-delà de `BlowOffSpeedMps`, l'air vide la vitre hors zone balayée et `FlowDirectionGlass` pointe vers le haut.
  - `WiperSystem.Step` reçoit en option l'humidité sous chaque balai (`WetnessUnderBlade`) : μ interpolé vers `WetStaticFriction` 0,25 / `WetDynamicFriction` 0,15 (`visual.wipers.friction.wetStaticCoefficient` / `wetDynamicCoefficient`, facultatifs), adhérence-glissement et grincement éteints. Humidité 0 ou absente : pas d'effet, au bit près.
  - Gouttes : deux tailles de gouttes glissent sur la vitre. La surcharge `Step(dt, rain, air, specificForce, angles, sweepMin, sweepMax, spray)` applique la gravité apparente (`InclinationRad` réglé par la pente des bornes), le cisaillement de l'air et l'accrochage (`PinningMps2`, mobilité `MobilitySeconds`, vitesse plafonnée `MaxDropSpeedMps`).
  - Lectures : `DropVelocityGlass`, `SmallDropVelocityGlass`, `DropOffsetGlass`, `SmallDropOffsetGlass`, `RenewPhase`, `FlowDirectionGlass` (dérivé de la vitesse des grosses gouttes). Par balai : `BladeLoad(int)` (charge de la lame, eau portée), dépôt en fin de course, `EdgeWater(int, bool)` (bord net côté max ou min), `BladeDirection(int)`, `SinceWipe(int)` (temps depuis le passage du balai), remplissage entre balayages.
  - Contrôles : `WindscreenScenarios.VerifyDrops` et `VerifyBlades`. Le branchement client et le shader sont décrits dans [Client, Pluie et pare-brise](../clients/RacingGame.Client.Godot/Track/README.md#pluie-et-pare-brise).

Contrôles : tests unitaires « essuie-glaces » (`tests/RacingGame.Physics.Tests/Essuie-glaces/`).

## Essuie-glace passif

`Presentation/VehicleBodyMotion` dérive depuis les états présentés la vitesse et la force spécifique de la caisse dans son repère ISO 8855 (X avant, Y gauche, Z haut). La gravité de repos, la dérivée entre deux trames et la conversion vers les axes du modèle conservent leur comportement. Le client l’utilise pour les effets visuels ; `tests/RacingGame.Physics.Tests/Vehicule/VehicleBodyMotionScenarios.cs` vérifie le repos, l’accélération constante, la conversion d’axes et le reset.

`Presentation/WiperDynamics` (pur, sans Godot) modélise le balai à l’arrêt du moteur d’essuyage : deux oscillateurs amortis, le lacet (jeu d’engrenage, ±0,17 rad, rappel vers l’axe de l’écoulement par la pression dynamique) et le soulèvement (portance contre précharge, butée sur la vitre). Entrées : vitesse de l’air relative et force spécifique dans le repère de la vitre (+X droite, +Y normale, +Z le long du bras) ; sorties : `YawRad` et `LiftRad`. Il est piloté par le client (`VehicleWiper`) ; les paramètres sont ceux de `WiperSettings`, détaillés dans `content/vehicles/README.md`. Scénario : `tests/RacingGame.Physics.Tests/Essuie-glaces/WiperScenarios.cs`.

`Host/Presentation/DriverBodyDynamics` suit le même principe pour la tête du pilote retenue par le harnais (ressorts amortis latéral, longitudinal et vertical sur la force spécifique privée de la gravité de repos, déplacement borné à 12 cm). Il pilote la caméra intérieure et les sangles d’épaule ; l’intensité utilisateur est appliquée en aval, dans le client.
`Host/Presentation/WindowNetDynamics` applique le même schéma au filet de vitre : ressorts peu amortis (filet tendu : 4 / 5 / 6 Hz, ζ = 0,25, `Compliance` = 0,3 : part du déplacement libre atteinte, 0,5 avant, déplacement borné à 2 cm au centre) et une ondulation de 12 Hz excitée par la variation d’accélération (≤ 6 mm). Il pilote le shader de `VehicleWindowNet` côté client.

`Host/Presentation/KeychainPendulumDynamics` (+ `KeychainPendulumSettings`) anime la peluche suspendue au rétroviseur : pendule sphérique à fil unilatéral dans le repère du modèle (+X droite, +Y haut, +Z arrière), pivot à l'origine, gravité apparente `−specificForce`. Intégration à sous-pas ≤ 1 ms (dt d'affichage découpé, au plus 120 sous-pas).

- Fil tendu (distance = L) : le mouvement est pendulaire.
- Force de rappel nulle ou inversée : la masse suit une trajectoire libre (`Slackness` > 0), puis un à-coup partiellement inélastique la rattrape (`StringRestitution`, sans rebond sous `StringBounceThresholdMps`).
- Vrille autour du fil (`TwistRad`) : ressort de torsion (période 4,5 s, ζ = 0,04) excité par la force spécifique tangentielle et la vitesse angulaire du balancement, centre de masse décalé de l'axe.
- Contacts mous (`KeychainPlane` : pare-brise, `KeychainBox` : rétroviseur, déduits des bornes des maillages) : pénalité ressort-amortisseur, jamais attractive, plus un recalage de secours contre la traversée.
- `Squash` (0 à `MaxSquash`) sert de mise à l'échelle visuelle.
- Les termes d'entraînement de la vitesse de lacet ne sont pas ajoutés : la force spécifique porte déjà la charge latérale et le pivot est proche du centre de rotation.
- Une entrée non finie réinitialise la peluche. Configuration : `VehicleKeychainConfiguration` (`visual.keychain`, voir `content/vehicles/README.md`).

Réglages de `KeychainPendulumSettings` (rôle, unité, défaut) :

- `LengthMeters` (m) 0,09
- `MassKg` (kg) 0,02
- `DampingNsPerM` (N·s/m) 0,018 (≈ 8 oscillations avant < 10 %)
- `StringRestitution` 0,1
- `StringBounceThresholdMps` (m/s) 0,15
- `TwistPeriodSeconds` (s) 4,5
- `TwistDampingRatio` 0,04
- `TwistForceGain` 0,5
- `TwistSwingGain` 0,15
- `TwistOffsetPhaseRad` (rad) 0,6 : direction du décalage du centre de masse autour du fil à torsion nulle
- `MaxTwistRad` (rad) 2π
- `ContactStiffnessNPerM` (N/m) 50
- `ContactDampingNsPerM` (N·s/m) 2
- `ContactRadiusMeters` (m) 0,025
- `MaxSquash` 0,3
- `MaxAccelerationMps2` (m/s²) 60
- `SubstepSeconds` (s) 0,001

`Presentation/TireHudProfile` dessine pour le HUD les contours du pneu (vue de côté de 9 points, coupe arrière de 9 points, profondeur du sol) en passant chaque point par `TireDeformationVisualizer.Displace` : le HUD montre ainsi la forme du pneu 3D, multipliée par `Magnification` (6, affichage seulement) et bornée à 60 % du flanc et ±0,35 rad. `DefaultGeometry` (R 0,35 m, Rb 0,23 m, demi-largeur 0,15 m) sert tant que le maillage n’est pas mesuré.

`Presentation/TireDeformationVisualizer` (+ `TireDeformationVisualSettings`, `TireVisualGeometry`, `TireShapeParameters`) est le moteur visuel de la déformation des pneus, sans Godot et indépendant du modèle de pneus : il ne connaît que le contrat `TireDeformation`.

- `TireVisualGeometry.TryMeasure` retrouve le rayon extérieur R, le rayon de jante Rb et la demi-largeur depuis les sommets du pneu (échec sous 16 points, valeurs non finies ou Rb ≥ 0,95 R).
- `Update(roue, publié, géométrie, dt)` applique les gains, borne chaque déplacement à `maxDeflectionFraction × (R − Rb)` (inclinaison à 0,2 rad), puis lisse par un filtre exponentiel par roue (`smoothingSeconds`). Une publication absente ramène les pneus au repos.
- `Displace` est le jumeau CPU du shader `TireDeformation.gdshader` (mêmes étapes, mêmes noms) : il sert de référence aux scénarios. État préalloué, aucune allocation.
- Configuration : `VehicleTireDeformationConfiguration` (`visual.tireDeformation`, voir `content/vehicles/README.md`).

## Pare-brise : gouttes simulées

La présentation du pare-brise (gouttes, film, balai) est calculée par l’hôte : voir [Host, § Pare-brise : gouttes simulées](../RacingGame.Host/README.md#pare-brise--gouttes-simulées).

## Systèmes du tableau de bord

Le dossier `Dashboard/` (sans dépendance Godot) contient le registre des signaux (`DashboardSignal`, identifiants stables), leur conteneur par valeur (`DashboardSignals`, avec masque de disponibilité) et la configuration `dashboardLights`. Les voyants (`DashboardLightsEngine`) sont calculés par l’hôte, voir [Host, § Présentation](../RacingGame.Host/README.md#présentation-hostpresentation). `VehicleSimulator.Systems.cs` remplit les signaux à chaque pas ; ils sortent par `VehicleRenderSnapshot.Dashboard` → `VehicleFrame.Presentation.Dashboard`, puis par l’interpolateur de la session jusqu’au client. Les gabarits d’écran (`generic`, `gt3`, `amg`, `lapTimer`) et leurs pages sont déclarés dans `DashboardDisplayConfiguration.cs` ; chaque gabarit est dessiné côté client par une classe dérivée de `DashboardScreen`.

- **Point de passage** (section `physics.upshift`) : `UpshiftRpmCalculator` donne, par rapport, le premier régime où la poussée du rapport suivant dépasse celle du rapport courant, plafonné à `softRpm`. `overrides` remplace un rapport, `marginRpm` retranche une marge à tous.
- **Limiteur de stand** (`physics.pitLimiter`) : `DriverInputs.PitLimiter` plafonne le papillon (comme l’antipatinage, avant le couple moteur) : proportionnel sous la consigne, descente en 80 ms, retour progressif en `releaseSeconds`. `SimulationSetup.PitLimitKph` ou `VehicleSimulator.PitLimitKphOverride` remplace la consigne.
- **Carburant** (`physics.fuel`) : débit selon la puissance de combustion et la consommation spécifique, plancher au ralenti, coupure en décélération. La masse consommée est cumulée en double précision. La charge de départ (`VehicleSpecs.FuelLoadKg`) vient du composant `fuel` ou du menu et reste la charge de départ.
  - `FuelTankSpecs.At(charge)` donne la masse, le centre et l’inertie (théorème des axes parallèles, mêmes signes que le chargeur).
  - À 0 kg, la combustion est coupée (`FuelStarvation`) et le moteur ne redémarre pas. `PhysicsTelemetry.FuelLevelKg` donne le niveau et `VehicleMassKg` la masse totale.
  - En roulant, `VehicleSimulator.Fuel.cs` applique `FuelTankSpecs.At(niveau)` par paliers de 0,25 kg (`FuelMassUpdateStepKg`), au début d’un pas : masse, répartition, centre de gravité et inerties sont remplacés, le milieu des essieux est conservé dans le monde (position du centre de masse suspendu et vitesse corrigées de `ω × Δposition`), et les bras de l’aérodynamique et la compression de référence de la direction sont recalculés sans toucher à l’état.
  - `ResetVehicle` restaure les propriétés de masse du départ. Le centre de masse courant est publié (`VehiclePresentation.CenterOfMassFromAxleMidpointMeters`, interpolé) pour que `VehicleView` déplace la carrosserie, les roues et les caméras.
- **Température moteur** (`physics.engineThermal`) : eau et huile du premier ordre (voir `vehicles/README.md`), sans effet sur la puissance.

**Réglages du cockpit.** `DriverInputs.Cockpit` (`CockpitSelection`, champs nuls = valeur par défaut de la voiture) choisit le niveau d’ABS et de TC (0 coupe l’aide), le décalage de répartition de freinage, le niveau de cartographie de pédale (`ThrottleShapeSpecs`, courbe en S mélangée à la pédale, 0 = linéaire) et la cartographie moteur, dans les limites de `VehicleSpecs.Cockpit` (`CockpitSpecs`, section `physics.cockpit`, voir `vehicles/README.md`). Sans la section, ou sans l’aide correspondante, le réglage est fixe et le choix ignoré.

- Les niveaux échelonnent le glissement cible et la vitesse de relâchement ou de coupure (échelle 1 au niveau par défaut).
- La répartition déplace la part avant du couple de freinage total.
- La cartographie multiplie le couple net, l’exposant du papillon et le débit de carburant.
- Les signaux `absLevel`, `tcLevel`, `brakeBiasFrontPercent`, `throttleShape` et `engineMap` publient les valeurs appliquées. Le registre compte 29 signaux (64 au plus : le masque de disponibilité est un `ulong`).
- `DashboardDisplayConfiguration` (`dashboardDisplay`, `lapTimerDisplay`) décrit un écran de bord entier (nœud, taille, UV, palette, pages, calques, éléments, conditions) et le valide au chargement ; `DashboardSource` est le catalogue des sources nommées, `DashboardTextTemplate` analyse les modèles de texte. L’hôte évalue, le client dessine : [Écrans de bord](../../docs/ARCHITECTURE.md#écrans-de-bord).

Les interventions ABS, TC et du limiteur de régime sont mémorisées 0,12 s dans le solveur (`DashboardEventLatchSeconds`). Une voiture sans ces sections se comporte exactement comme avant ; `DriverInputs.PitLimiter` est alors ignoré.

## Direction et retour de force

Le bloc facultatif `physics.steering` active le calcul du couple au volant. `front` définit le réglage commun des roues avant et `frontLeft` ou `frontRight` peut remplacer le réglage complet d’un côté. Le solveur applique la part d’Ackermann `ackermannFraction`, la chasse, l’inclinaison des pivots, le déport au sol, le carrossage, le pincement et le rapport de levier. Les trois pentes de débattement utilisent la compression relative à la position statique estimée. L’axe de roue qui en résulte oriente l’empreinte et la base des efforts tangentiels. Les angles de braquage et de carrossage par roue sont également publiés pour l’affichage. [Paramètres de direction](Contracts/SteeringSpecs.cs) · [Géométrie et couple de direction](VehicleSimulator.Steering.cs)

#### Repères et projection

Les repères suivent ISO 8855, avec X vers l’avant, Y vers la gauche et Z vers le haut. Un angle de braquage positif tourne à gauche. Un carrossage positif incline le haut du pneu vers l’extérieur sur les deux côtés. Une chasse positive incline le haut du pivot vers l’arrière. Une inclinaison de pivot positive incline son haut vers l’intérieur. Un déport au sol positif place le centre nominal du pneu à l’extérieur du point d’intersection entre le pivot et le sol nominal. Les angles se règlent en radians, les distances en mètres, les pentes angulaires en radians par mètre et la pente de levier en m⁻¹.

La projection par pivot se calcule avec l’axe unitaire orienté vers le haut, soit `axe · ((contact − pivot) × force_sol + Mz * normale_sol)`. Le bras de levier tient compte du point d’appui déformé du pneu. Le terme `Mz` est le couple propre du pneu autour de la normale au sol. Le rapport cinématique instantané de chaque roue `d(angle_pivot) / d(angle_volant)` transforme son moment de pivot en contribution à la colonne. Les contributions s’additionnent, puis `roadTorqueRetention` représente la part ressentie après assistance et `columnFrictionNm` soustrait le frottement selon le sens de rotation. Les couples sont en N·m et le signe positif tend à braquer à gauche. Le moment propre `Mz` agit aussi une fois sur le châssis. [Calcul au contact](VehicleSimulator.cs) · [Contrats de télémétrie](Contracts/PhysicsTelemetry.cs)

#### Chasse pneumatique

Il n'y a plus de forme de chasse paramétrée : `pneumaticTrail` et ses champs sont refusés au chargement. La chasse et le moment d'auto-alignement `Mz` émergent des éléments de la brosse discrétisée (`DiscreteBrushModel`) : `Mz` culmine avant l'effort latéral, puis s'allège à l'approche de la limite, ce qui annonce la perte d'adhérence ; le freinage augmente aussi la saturation et allège la direction. La chasse signée suit le sens de roulage, et le `Mz` roulant se calcule à partir de l’effort latéral combiné. La torsion à l’arrêt oppose la rotation du pivot dans la limite d’adhérence disponible. Elle se dissipe avec le déplacement du pneu et s’efface progressivement de 0,25 à 0,75 m/s, en marche avant comme en marche arrière. Le reset purge le déplacement de torsion. [Calcul des pneus](VehicleSimulator.Tires.cs) · [Paramètres par surface](Contracts/VehicleComponentSpecs.cs)

#### Retour de force

Pour la direction configurable, le calcul du glissement longitudinal à basse vitesse tient compte de la raideur locale du pneu, de l’inertie de la roue et du pas de simulation. La déformation longitudinale de l’empreinte à l’arrêt utilise une résolution implicite avec les couples moteur et frein. Ces corrections stabilisent les efforts de contact transmis à la direction au démarrage et au passage en marche arrière. [Calcul du glissement](VehicleSimulator.Tires.cs)

`VehicleFrame.ForceFeedback` fournit le couple brut, les deux moments aux pivots et un indicateur de validité. Le reset publie une valeur invalide, puis le premier pas calculé publie la valeur courante. Les véhicules sans bloc `steering` tournent la roue autour de l’axe vertical du châssis et publient `null`. Le solveur calcule ces valeurs indépendamment du client et du périphérique. [Contrat du solveur](Contracts/IVehicleSimulation.cs) · [Guide du retour de force](../../docs/force-feedback.md)

#### Couple publié et composantes

**Colonne neutre.** `SteeringWheelTorqueNm` est le couple d’alignement pur : la somme des moments aux pivots pondérés par le rapport cinématique. Le poids, l’amortissement, l’inertie et le frottement de colonne se règlent dans le processeur FFB. Pics du couple physique de la Porsche : 38 N·m en virage rapide, 41 N·m au tour d’Imola.

**Composantes publiées.** `ForceFeedbackOutput` publie le couple physique `T` et sa partition exacte par source d'effort, en N·m au volant, positif vers la gauche. Calculées à chaque pas du solveur (y compris à 4 000 Hz), moyennées par lot de 1 ms par la session. Aucune composante synthétique : tout vient des efforts du pneu et de la géométrie de direction.

| Composante | Définition | Valeur nulle |
| --- | --- | --- |
| `LateralNm` | `T − VerticalNm − LongitudinalNm` : forces latérales, Mz du pneu, chasse, torsion statique (poids, transfert de charge, allègement à la limite, rappel au décrochage) | Voiture droite et sans effort |
| `VerticalNm` | `Σ NormalForcePivotMomentNm × WheelPerColumn` : charge, relief, vibreurs, plat de pneu | Charge constante, voiture droite |
| `LongitudinalNm` | `Σ LongitudinalForcePivotMomentNm × WheelPerColumn` : freinage, motricité, blocage, ABS, antipatinage | Ni frein ni motricité |

`LateralNm + VerticalNm + LongitudinalNm = SteeringWheelTorqueNm` à 1e-4 N·m (scénario `partition exacte du couple`). La vitesse (`SpeedMps`) accompagne le couple pour la télémétrie, le processeur ne la lit jamais. Aucune porte de vitesse n’intervient : la somme des composantes est le couple physique.

**Plat de pneu.** À la fréquence de roue, un plat avant de 1,4 mm donne au volant environ 0,0036 N·m de `VerticalNm` (15 fois le signal sans plat) ; le reste de l'ondulation passe par `LongitudinalNm` et `LateralNm` (la composante verticale en porte 42 %). Un plat arrière est au moins 5 fois plus faible au volant ; le signal est physique, rendu plus perceptible par le curseur « Charge et route » de l'utilisateur.

**Clé `physics.steering.cues` refusée.** Le chargeur refuse tout bloc `physics.steering.cues` (clés de couple synthétique telles que `frontSaturation*`, `rearSlip*`, `absPulse*`, `roadCornerHertz`, `roadFlatSpot*`, `*PhysicalShare`) avec un message renvoyant à [`docs/force-feedback.md`](../../docs/force-feedback.md) (« Principe : physique pure »). Scénario : `manifeste : la clé physics.steering.cues supprimée est refusée avec un renvoi à la spécification`.

#### Mécanique et pas de calcul

**Assistance.** `steering.assist` (`kneeNm`, `lowSlope`, `highSlope`, facultatif) donne la courbe d'assistance `A` de `SteeringDynamics.Assist` : le couple colonne `T_col` se répartit en `T_barre + A(T_barre) = T_col` (Newton, `SolveAssist`), le couple publié est `T_barre` et la partition verticale et longitudinale est mise à l'échelle `T_barre / T_col`. Absent : direction sans assistance. Avec `highSlope` 0 la courbe est une assistance linéaire à saturation : part `s = lowSlope / (1 + lowSlope)` de l’effort, assistance maximale `lowSlope × kneeNm` ; la résolution est alors exacte en une itération. Elle ne lit aucun indicateur d’état. Renseignée (estimation) sur la 992 GT3 R et l’AMG GT3 ; la Cup et l’IndyCar n’en ont pas.

**Mécanique de direction.** `steering.system` (`SteeringSystemSpecs`, facultatif) : `inertiaKgM2` (inertie ramenée au volant moins la jante de la base, kg·m², 0 à 1, défaut 0), `frictionNm` (Coulomb au volant, N·m, 0 à 5, défaut 0), `dampingNmsPerRad` (visqueux, N·m·s/rad, 0 à 20, défaut 0), `rackStopRampRadians` (rad, 0 à 1, défaut 0,06 ; 0 = pas de butée) et `rackStopDampingNmsPerRad` (N·m·s/rad, 0 à 20, défaut 2). Le solveur ne les utilise pas : la session les transmet au processeur de retour de force, qui calcule `SteeringSystemNm` avec l'angle de la base ([force-feedback.md](../../docs/force-feedback.md)).

**Garde de pureté.** Le solveur ne publie que `T` et sa partition ; le processeur en déduit la consigne `NominalGain × T + SteeringSystemGain × SteeringSystemNm` (mécanique de direction hors du poids, à gains 1 et lissage 0). `FfbPurityScenarios` du projet headless l'exige à 1e-3 N·m, vérifie la partition, la consigne nulle volant immobile sans couple physique et la linéarité de chaque curseur ([catalogue](../../tests/README.md)).

**Pas de calcul.** `Step` borne le pas entre 1/8 000 et 1/100 s. À partir de 400 Hz, il n’y a qu’un sous-pas d’intégration par appel (les sous-pas de 2,5 ms ne servent qu’aux appels plus longs). Les dépendances au pas (glissement implicite à basse vitesse, relaxation, torsion statique, thermique des pneus, aides, carburant) sont indépendantes de la cadence ; les scénarios d’aérodynamique, de pneu spatial, de relief, de traitement FFB et de composantes vérifient la cohérence entre 400, 800 et 4 000 Hz.

#### Validation et références

Les trois véhicules livrés disposent d’un modèle de direction estimé, décrit dans le bloc `steering` de leur manifeste. Les manœuvres de validation FFB utilisent la Porsche sur asphalte sec et mouillé. Sur ces profils, les sollicitations dues au relief proviennent de l’empreinte et des masses non suspendues. Le pivot suit le guide du moyeu et la liaison de direction est rigide. Les mesures de géométrie en fonction du débattement, les courbes de forces et de moments du pneu sous charge et la cartographie d’assistance permettraient d’affiner ce modèle. [Manifeste de référence](../../content/vehicles/2024_porsche_992_gt3_r/vehicle.json) · [Essais headless](../../tests/README.md)

La documentation Simscape décrit la chasse pneumatique comme le bras de levier de la résultante latérale et détaille le couplage entre l’inertie de roue et la raideur longitudinale. Ces références décrivent les mécanismes physiques. Les coefficients du manifeste proviennent des estimations du prototype. [Chasse pneumatique et moment de pneu](https://www.mathworks.com/help/sm/ref/magicformulatireforceandtorque.html) · [Interaction longitudinale pneu–roue](https://www.mathworks.com/help/sdl/ref/tiremagicformula.html)

## Dégâts

Dégâts permanents issus de l’énergie absorbée aux contacts de caisse : mode (`DamageMode`), zones de caisse et section `physics.damage` du manifeste. Le principe et le contrat sont dans [../../docs/degats.md](../../docs/degats.md).

`DamageModel` (`Components/Systems/DamageModel.cs`, instancié seulement si le mode n’est pas `Off` et si le véhicule a une section `physics.damage`) mesure l’énergie absorbée par zone. À chaque résolution de vitesses, `RecordDamage` répartit l’énergie dissipée par les impulsions normales du collecteur sur les contacts, au prorata de leur impulsion normale, et les enregistre par zone ; `EndStep` regroupe ensuite les contacts d’une zone en événements (`eventGapSeconds`) et cumule l’écrasement. L’état est publié par `VehicleRenderSnapshot.Damage` sans effet sur le solveur. [Modèle](Components/Systems/DamageModel.cs) · [Capture](VehicleSimulator.Chassis.cs)

## Contacts de caisse

### De la spéciale au solveur

Le client et les essais chargent le même manifeste avec `StagePackage`. `ImportedTrack` fournit les requêtes sur les triangles de contact et transmet les boîtes orientées importées à `StageCollisionQuery`. Les axes et les demi-dimensions des boîtes sont exprimés en coordonnées physiques. Les pieds d’arche et les parapets du pont ont leurs propres boîtes, ce qui laisse le passage central libre. [Assemblage partagé](../RacingGame.Session/StageSetup.cs) · [Piste importée](Track/ImportedTrack.cs) · [Guide d’import](../../content/stages/README.md)

`SessionComposer` transmet le même `ImportedTrack` comme `Surface` et `Barriers` dans `SimulationSetup`. `PhysicsSession.Advance` appelle `VehicleSimulator.Step`, qui passe par `Advance` puis `AdvanceChassis` et `ResolveChassisContacts`. Les scénarios ciblés utilisent le même `VehicleSimulator` et les mêmes obstacles de la spéciale. Certains remplacent la surface pour isoler le travail des impulsions sur la caisse. [Assemblage de la session](../RacingGame.Session/Hosting/SessionComposer.cs) · [Session](../RacingGame.Session/PhysicsSession.cs) · [Point d’entrée de la caisse](VehicleSimulator.Chassis.cs)

### Contrats des fournisseurs

| Entrée | Comportement |
|---|---|
| `SimulationSetup.Surface` | `ITrackQuery.TryQuery` échantillonne le sol en X/Y. Parmi les triangles qui contiennent (X, Y), il retient la surface la plus haute ne dépassant pas Z + 1 m (le point est un moyeu ou une sonde au-dessus du sol), sinon la plus basse au-dessus : un pont se lit à deux niveaux (scénario « surfaces : requête de sol à plusieurs niveaux »). Deux surfaces à moins de 25 cm l’une de l’autre (vibreur posé sur l’asphalte) restent départagées comme avant (plus petit indice, sinon premier trouvé). Pour chaque sphère du manifeste, la profondeur est `rayon - (centre.Z - hauteur) × normale.Z`. Le terrain est traité par recouvrement à la pose évaluée. Sur un vibreur (`Curb`), la caisse utilise la hauteur échantillonnée et une normale verticale. |
| `SimulationSetup.Barriers` | `ITrackCollisionQuery.TryQueryCollision` fournit un recouvrement discret par sphère. Le constructeur `VehicleSimulator(SimulationSetup)` utilise ce champ même lorsque `Surface` implémente aussi l’interface. Avec la méthode `SetTrackQuery`, le solveur découvre la capacité de collision sur l’objet transmis. |
| `ITrackChassisCollisionQuery` | Cette extension de `ITrackCollisionQuery` ajoute le premier impact sur la trajectoire et la collecte de plusieurs contacts à une pose. `TrySweepChassisSphere` renvoie une fraction dans `[0,1]`, avec zéro pour un recouvrement initial si demandé. `CollectChassisContacts` écrit des normales unitaires de séparation et des profondeurs positives, dans un ordre stable, dans le `Span` de l’appelant. Le solveur fournit six places par sphère. |
| `chassisCollisionSpheres` | Obligatoire : de 1 à 12 sphères dans le manifeste. Les profils fournis couvrent le soubassement, les pare-chocs, les flancs et les bords du toit. Leur centre local est converti en bras de levier par rapport au centre de masse suspendu, puis en repère monde. |
| `chassisGroundProbes` | Jusqu’à 128 points de carrosserie générés depuis le GLB (voir « Sondes de sol de la caisse » ci-dessous). |

`VehicleSimulator` utilise la capacité de balayage si elle est disponible, y compris quand les fournisseurs de sol et d’obstacles sont deux objets distincts. Les requêtes de piste sont conçues pour la lecture concurrente et utilisent les buffers de l’appelant. [Interfaces de piste](Track/ITrackQuery.cs) · [Constructeur du solveur](VehicleSimulator.Contract.cs) · [Validation des sphères](Contracts/VehicleSpecs.cs)

Sur un flanc de vibreur raide, le plan du triangle peut atteindre une sphère de caisse qui passe au-dessus du relief. La normale verticale garantit que le contact se déclenche lorsque le bas de la sphère descend sous la hauteur locale. Le test de dégagement à la pose précédente utilise la même règle pour décider de la restitution. Les pneus utilisent la normale du maillage et réagissent au relief. [Contact de caisse](VehicleSimulator.Chassis.cs) · [Appui des pneus](VehicleSimulator.Tires.cs)

### Sondes de sol de la caisse

- Les points sont donnés dans le repère des sphères. Lorsqu’ils sont présents, ils remplacent les sphères pour le contact avec le sol et les sphères ne traitent plus que les obstacles.
- Un point touche quand il passe sous la hauteur locale ; la profondeur vaut `(hauteur − z) · nz`, avec la normale verticale sur les vibreurs. Le bras de levier est le point lui-même. Friction et restitution sont communes à tous les points.
- Une seule requête sous le centre de masse donne le plan local : les points à plus de 0,35 m au-dessus (`ProbeCullMeters`) sont ignorés.
- Sur une `ImportedTrack`, les requêtes de caisse lisent la géométrie sans les fondus de surface. Un parcours du BVH par pas rassemble les triangles sous l’emprise des points et majore leur hauteur : les points au-dessus du majorant sont ignorés, les autres ne testent que ces triangles, au bit près comme la requête complète (scénario « terrain : requête par emprise »).

### Déroulement d’un pas

1. **Calculer les variations de vitesse.** `Advance` évalue les forces, les moments et les butées de suspension sur le pas fixe. Avec un fournisseur de balayage, `AdvanceChassis` retire les variations linéaire et angulaire dues aux forces et moments de caisse, puis les réapplique au prorata du temps écoulé avant et après chaque impact. La boîte, les pneus et la suspension sont évalués une fois par pas d’intégration. [Intégration du véhicule](VehicleSimulator.cs)
2. **Chercher le premier impact.** Sur la durée restante, `ChassisSphereSweep.CenterAt` évalue une translation et un vecteur de rotation quadratiques à partir de la pose courante. La rotation déplace chaque centre selon son bras de levier. `FindChassisImpact` prend la plus petite fraction des sphères. Un obstacle qui recouvre une sphère au début du pas peut déclencher une résolution à la fraction zéro. Les balayages suivants ignorent un obstacle déjà recouvert au début de leur intervalle. Après quatre événements, le solveur avance le temps restant et applique la résolution discrète à la pose finale. Avec un fournisseur sans capacité de balayage, il avance directement à la pose finale. [Trajectoire de la sphère](Track/ITrackQuery.cs) · [Avancement au contact](VehicleSimulator.Chassis.cs)
3. **Collecter les contraintes à la même pose.** `ResolveChassisContacts` rassemble le terrain et les obstacles avant toute correction. À une pose obtenue par balayage, il ajoute 0,6 mm au rayon de la requête obstacle pour rassembler les appuis proches, puis retire cette marge des profondeurs utilisées par la correction. Pour une sphère, `StageCollisionQuery` fusionne les normales de produit scalaire d’au moins 0,999 et garde le contact le plus profond. Le solveur applique le même seuil aux bras de levier distants d’au plus 2 mm. Les autres normales contribuent séparément. [Collecte des appuis](VehicleSimulator.Chassis.cs) · [Déduplication des boîtes](Track/StageCollisionQuery.cs)
4. **Résoudre les vitesses.** `SolveChassisVelocities` utilise `GetInverseContactMass` et `ApplyBodyImpulse` au point de contact. Le solveur accumule une impulsion normale positive ou nulle et projette l’impulsion tangentielle dans la limite `‖Jt‖ ≤ μ Jn`. Les obstacles combinent les coefficients de friction par moyenne géométrique et les coefficients de restitution par minimum. La cible de restitution est calculée avant les itérations, pour une entrée en contact à plus de 1 m/s en vitesse normale entrante. Les recouvrements initiaux des obstacles et leurs appuis de fin de pas après balayage ont une cible de restitution nulle. Le solveur parcourt les contraintes en alternant le sens, jusqu’à 16 itérations, et réduit ensemble les impulsions si leur travail total à pose fixe devient positif. [Réponse de caisse](VehicleSimulator.Chassis.cs) · [Masse effective et impulsions](VehicleSimulator.cs)
5. **Corriger la pose et publier.** `CorrectChassisPose` résout les déplacements de séparation avec la même masse effective et une tolérance de 1 mm. La correction est limitée à 0,12 m et 0,04 rad par résolution et agit uniquement sur la pose. `ChassisContactCount` cumule le nombre de contraintes traitées, y compris les résolutions successives d’un même appui. `ChassisImpulseNewtonSeconds` cumule le vecteur des impulsions effectivement appliquées aux vitesses. Les deux mesures repartent de zéro à chaque appel public à `Step` et au reset. Chaque contact porte sa zone de dégâts (index de sphère, sondes de sol en `Floor`), et en mode de dégâts actif `SolveChassisVelocities` enregistre l’énergie des impulsions normales dans `DamageModel` ; en `Off` rien n’est écrit. [Correction de pose](VehicleSimulator.Chassis.cs) · [Télémétrie du pas](VehicleSimulator.cs)

### Recherche dans les décors statiques

`StageCollisionQuery` construit une hiérarchie de boîtes englobantes à la création de la piste. La visite et le départage des ex æquo sont stables. Le balayage élargit l’enveloppe par le rayon et une borne de déviation de la trajectoire par rapport à sa corde. Les candidats sont alors testés dans le repère de leur boîte orientée. La distance réelle à la boîte distingue les faces, les arêtes et les coins. La recherche subdivise la trajectoire en 64 intervalles au maximum, avec une cible de déviation de 20 µm par rapport à la corde de chaque intervalle. Elle filtre chaque corde et affine la fraction d’impact par dichotomie lorsqu’un point évalué sur la trajectoire courbe entre strictement dans le volume de contact. Le balayage reste une approximation ciblée des contacts de caisse contre les volumes statiques. Les requêtes de sol et de pneus continuent d’utiliser les triangles. [Index et balayage](Track/StageCollisionQuery.cs)

### Sphères mobiles en `Full`

En `DamageMode.Full`, `AdvanceChassis` et `FindChassisImpact` lisent une copie préallouée des sphères (`_crushedSpheres`) au lieu de `ChassisCollisionSpheres`. En fin de pas, chaque centre recule de l'écrasement de sa zone (`DamageState.CrushMeters`) selon la normale intérieure de la zone (avant : −X, gauche : −Y, plancher : +Z), rayon inchangé. `Reset` restaure les centres nominaux. Hors `Full` le chemin est le même sur les sphères nominales : empreintes inchangées au bit près. Les sondes de sol ne bougent pas. [Copie et directions](VehicleSimulator.DamageCrush.cs)

### Où intervenir

| Changement | Code et scénario à vérifier |
|---|---|
| Déplacer une jonction ou libérer un passage | Le package contient les obstacles (`obstacles.json`). [Vérifications de piste](../../tests/RacingGame.Reference.Tests/Ports/StageSetupScenarios.cs) · [Outil de caisse](../RacingGame.DevTools/ChassisContactScenariosTool.cs) |
| Modifier la détection continue | `StageCollisionQuery.SweepSolid` teste la géométrie et `ChassisSphereSweep` définit la trajectoire. Les essais `--chassis metrics` (frontal, angle à deux appuis, glissière, bord mince, frottement soutenu) contrôlent la pénétration, la translation, la rotation et le passage proche libre ; ils demandent une spéciale avec un mur et une glissière, absents d'Imola. [Balayage](Track/StageCollisionQuery.cs) · [Outil de caisse](../RacingGame.DevTools/ChassisContactScenariosTool.cs) |
| Modifier la réponse ou la répartition des forces | `VehicleSimulator.Chassis.cs` contient le solveur. [Solveur](VehicleSimulator.Chassis.cs) · [Outil de caisse](../RacingGame.DevTools/ChassisContactScenariosTool.cs) |

## Organisation interne de VehicleSimulator

`VehicleSimulator` reste la façade publique (`IVehicleSimulation`, `IPhysicsTelemetrySource`) et garde les étapes de pas dans ses partiels `VehicleSimulator.*.cs`. Les sous-systèmes qui possèdent leur état vivent dans `Components/<Domaine>/`, en `internal sealed`, créés au constructeur ou au `Reset` :

| Classe | Rôle | Fichier |
|---|---|---|
| `PowertrainModel` (`_powertrain`) | Moteur, boîte (`Gearbox`) et transmission | `Components/Drivetrain/PowertrainModel*.cs` |
| `GearboxModel` | Rapports et passages, calcul du rapport global | `Components/Drivetrain/GearboxModel.cs` |
| `DriverAidsModel` (`_aids`) | ABS et antipatinage | `Components/Aids/DriverAidsModel.cs` |
| `AerodynamicsModel` (`_aerodynamics`) | Atmosphère, ouvertures, télémétrie aéro | `Components/Aero/AerodynamicsModel.cs` |
| `VehicleSystemsModel` (`_systems`) | Carburant, thermique, trappe | `Components/Systems/VehicleSystemsModel.cs` |
| `TireContaminationModel` (`_tireContamination`) | Contamination de chaque roue, suivie par surface d’origine | `Components/Tires/TireContaminationModel.cs` |
| `TireEmissionModel` | Débits de fumée, vapeur, gerbe, poussière et projections de chaque roue | `Components/Tires/TireEmissionModel.cs` |
| `DamageModel` (`_damage`) | Énergie absorbée et écrasement par zone, publiés sans effet sur le solveur | `Components/Systems/DamageModel.cs` |
| `RampLimitedSlip` (statique, sans état) | Limite de couple de l'autobloquant à rampes, appelée par `VehicleSimulator.WheelDrive.cs` si le différentiel porte `RampLsd` | `Components/Drivetrain/RampLimitedSlip.cs` |
| `DifferentialModel` | Loi de répartition d'un différentiel d'essieu (`differentials.<essieu>.kind`) | `Components/Drivetrain/DifferentialModel.cs` |
| `SpoolDifferential` | Pont bloqué : égalité des vitesses des deux roues à la fin du pas | `Components/Drivetrain/SpoolDifferential.cs` |
| `BrakeModel` | Couple de frein et température des quatre disques | `Components/Brakes/BrakeModel.cs` |
| `DiscreteBrushModel` | Pneu, force tangentielle et moment de chaque roue | `Components/Tires/DiscreteBrushModel.cs` |
| `TireBeltModel` (`_belt`) | Ceinture du pneu (anneau rigide) : rotation relative ceinture/jante, transmissibilité verticale, longitudinale, latérale et de lacet ; facultatif (`physicsModel.<essieu>.belt`), voir `docs/tire-model.md` | `Components/Tires/TireBeltModel.cs`, `VehicleSimulator.Belt.cs` |
| `SuspensionForceModel` | Force de suspension (branche classique et guidée) | `Components/Chassis/SuspensionForceModel.cs` |
| `SteeringModel` | Direction : angle de roue avant et couple de colonne | `Components/Steering/SteeringModel.cs` |

Les composants ne lisent que le cœur du solveur et ne le modifient pas. `ApplyFuelMass` reste dans le cœur de `VehicleSimulator`. Les composants de chaque domaine sont sous `Components/<Domaine>/`, espaces de noms par domaine ; les dépendances entre domaines sont vérifiées par `RG2005`, et `MinimumComponents` fixe le nombre minimal de composants attendus. Aucune allocation par pas : les tableaux sont préalloués, sans interface, sans méthode virtuelle ni LINQ dans `Step`.

### Instantané et collisions entre voitures

`ISimulationStateStore` (optionnel) écrit dans un tampon de taille fixe (`StateSizeBytes`) tout ce qui influence un pas futur, et le restaure au bit près. `VehicleSimulator` l'implémente via `StateWriter` et `StateReader`. **Ajouter un champ à un composant = l'ajouter à `Save` et à `Load`** ; les scénarios `DeepStateComparer` échouent sinon. Écarts connus : les compteurs `_tick` ne sont pas sauvés, ni les sources de commande des adversaires.

Les voitures entrent en collision par sphères (`CarContactSolver`, dans la session). La session calcule l'impulsion en Δv et la transmet à chaque solveur par `IExternalContactTarget`, hors de son pas. `VehicleSimulator.Describe()` publie les sphères non écrasées et la réponse du corps (`CarDescription`, `BodyResponseData`, la formule que le solveur utilise pour lui-même) pour un corps fantôme de la session (`RemoteCarBody`) ; `IExternalImpulseTarget.ApplyExternalImpulse` reçoit une impulsion linéaire, une impulsion angulaire autour de `_position` et un décalage résolus ailleurs, appliqués au début du pas suivant comme `ApplyContactImpulse`. Au-delà de `MaxPairContacts` (8) par paire, les contacts les plus profonds sont gardés. Le travail des impulsions est plafonné à 0 par `ChassisContactModel.EnergyScale`, règle commune avec le contact caisse-barrière. Une interpénétration au-delà de `ChassisContactModel.PenetrationTolerance` (10 mm) est corrigée de `PenetrationCorrection` (50 %) de l'excès par une translation horizontale, partagée selon les masses effectives et sans vitesse (`IChassisCollisionBody.ApplyContactPositionShift`), accumulée comme les impulsions (`_pendingPositionShift`, sauvée dans l'instantané) et appliquée au début du pas suivant. Un adversaire n'avance pas l'état partagé de la piste (`AdvancesTrackState` faux). Les empreintes du scénario `SolverFingerprintScenarios` (libellés « Empreinte ») fixent le comportement au bit près ; une empreinte qui change sans raison est une régression. Régénérer la référence (`--update-fingerprints`) est réservé aux changements de comportement voulus.

## Essais et télémétrie

Le [guide des tests](../../tests/README.md) indique, pour chaque projet, les comportements vérifiés et la méthode qui contient les assertions.

Depuis la racine du dépôt, lancer les contrôles de physique.

```powershell
./tools/test.ps1 -Palier unit,architecture,reference
```

Les tests lisent les manifestes de `content/vehicles/` (les mêmes que dans le client Godot) ; les circuits livrés sont copiés dans le dossier de sortie. Le SDK .NET suffit pour compiler les projets de tests.

Le scénario de rejeu compare les publications à chaque pas sous plusieurs cadences de lecture simulées. Il couvre la trajectoire scriptée, les passages, le chrono et le reset. Course de référence `b-sebring-passages-cup` (plan 127).

### Mesurer les contacts de caisse

Depuis la racine du dépôt, compiler les tests en Release pour les assertions et `RacingGame.DevTools` pour les mesures `--chassis`.

```powershell
dotnet build tests/RacingGame.Reference.Tests -c Release
dotnet build src/RacingGame.DevTools -c Release
$devtools = "src/RacingGame.DevTools/bin/Release/net10.0/RacingGame.DevTools.dll"
./tools/test.ps1 -Palier reference -Only Chassis
dotnet $devtools --chassis metrics
dotnet $devtools --chassis queries
dotnet $devtools --chassis cpu
```

Avec les dépendances déjà restaurées, la compilation peut aussi se faire avec `dotnet build tests/RacingGame.Reference.Tests -c Release --no-restore --disable-build-servers -m:1`.

L’option `--chassis metrics` rejoue les poses, vitesses et commandes fixes et imprime les mesures. La pénétration maximale est relevée aux fins de pas, la pénétration résiduelle à la dernière pose. Les vitesses normale et tangentielle de la caisse, le lacet et la première impulsion nette sont relevés au premier pas avec une impulsion supérieure à 1 N·s. L’impulsion cumulée est la somme des normes des impulsions nettes par pas. Le délai de stabilisation court jusqu’au dernier pas dont le recouvrement dépasse 3 mm ou dont la vitesse entrante dépasse 0,05 m/s avec plus de 0,5 mm de recouvrement. Les assertions rejouent aussi chaque impact après reset et comparent les états et la télémétrie à chaque pas. [Outil de caisse](../RacingGame.DevTools/ChassisContactScenariosTool.cs)

Le seuil de 1,5 mm des essais usuels laisse 0,5 mm au-delà de la tolérance du solveur. La vitesse entrante de stabilisation correspond à environ deux pas de chute libre et le seuil de repos de 0,015 m/s à moins d’un pas. La réception dispose de 0,18 s pour se stabiliser, soit 72 pas et une marge de 24 pas sur la valeur mesurée. Pour le frontal, à 12 m/s et avec une restitution de 0,12, la vitesse de rebond attendue est de l’ordre de 1,44 m/s. Le bord de la glissière de 0,18 m est testé avec une sphère de 0,05 m et un déplacement d’environ 0,185 m par pas. Le témoin libre passe à 3 mm de l’arête arrondie.

L’option `--chassis queries` profile les volumes sur le tracé. L’option `--chassis cpu` relève la médiane et le 99e percentile pour 16 000 appels complets à `Step` par séquence après 2 400 pas d’échauffement. Pour reproduire l’avant/après, compiler le headless courant en Release, copier son dossier de sortie et remplacer dans la copie `RacingGame.Physics.dll` par la version Release du commit de référence `b95bd59`. Lancer les mêmes options des deux côtés avec `DOTNET_TieredCompilation=0` et les mêmes manifestes. Ces mesures portent sur le temps d’exécution headless. La cadence du client dépend aussi de l’ordonnancement du thread de physique et de la charge de Godot.

Le chemin de sortie doit désigner un nouveau fichier. L’export écrit une ligne JSON tous les huit pas de simulation, soit 50 Hz. Les traces incluent les virages, les freinages, l’arrêt en pente, la réception sur un côté et la réponse d’une roue à une bosse. Chaque ligne contient le scénario, l’état du véhicule et les données de `VehicleSimulator.ReadTelemetry()`. Lire cette méthode depuis le thread du solveur.

Pour chaque roue, la télémétrie fournit la surface dominante et sa fraction, la charge normale, la compression et sa vitesse, la déformation radiale du pneu et l’effort de suspension. Elle donne aussi les efforts tangentiels, les glissements, le couple transmis, la part d’adhérence utilisée et la pondération statique. Le solveur publie la force extérieure continue sur le véhicule, le moment continu appliqué au châssis, le nombre de contacts de caisse et l’impulsion de collision du dernier pas. [Contrat de télémétrie](Contracts/PhysicsTelemetry.cs)

Le virage caractérise la Porsche sur un cercle de 24 m en asphalte sec et gravier. Après la phase stabilisée, la consigne de vitesse augmente. Pour chaque essieu, le rapport indique l’accélération latérale quand au moins un pneu atteint 99,5 % d’utilisation pendant 0,1 s consécutive. La mesure s’arrête si l’écart au rayon dépasse 4 m. Ces valeurs caractérisent les réglages du jeu. Les tests vérifient également la sensibilité à la charge, la réponse transitoire, les barres antiroulis, le contact sur une arête, la précharge et le calcul des inerties. [Scénarios](../RacingGame.Harness/DynamicsScenarios.cs)
