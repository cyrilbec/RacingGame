# Cadrage : suspension générique par modèles (voitures de course et de série)

**Statut** : décidé (option C réduite : élasto-cinématique quasi-statique, 6 modèles, un plan)
**Date** : 2026-12-13

## Symptôme
- Topologies fausses : les quatre voitures sont toutes en `doubleWishbone`, alors que la 992 Cup a un train avant MacPherson et un train arrière multibras, et la 992 GT3 R un train arrière multibras (à vérifier sur sources publiques).
- Chaque nouveau système demande du code : branches `LinkageKind`, culbuteur et `LinkedAxle` en cas particuliers. Impossible d'ajouter des voitures de série.
- Saisie JSON lourde et non contrôlée : blocs `kinematics` complets par voiture, schéma en retard (ni `rocker` ni `linked`).
- Raideurs globales au lieu d'éléments physiques : `antiRollRateNPerMeter` ramenée à la biellette ; `torsionStiffnessNmPerRad` et `maxTwistMeters` pour l'essieu lié.

## Réussi si
- Scénario / mesure : un scénario headless par modèle, comparé à une solution analytique ou publiée. Une voiture de série de test (traction compacte, MacPherson à l'avant et poutre de torsion à l'arrière, données publiques) roule en headless sans code spécifique. Son braquage induit par les silentblocs sous effort latéral est mesuré et comparé au cas analytique d'une biellette élastique.
- Garde-fous : sortie identique au bit pour une voiture sans bloc `kinematics` (roue sur axe vertical). Équivalence des 4 voitures migrées, poses et forces à tolérance près, avant toute correction de topologie. Banc 2 000 Hz sans `AVERT`.
- Essai en jeu : 992 Cup sur ses vraies topologies, sur un circuit et une manœuvre à préciser.

## Priorité et hors périmètre
Priorité : fidélité physique, à condition de tenir 2 000 Hz.
Hors périmètre : suspensions actives, amortisseurs pilotés, hydraulique interconnectée, lames, inerteurs, multicorps dynamique (bras avec masse), rendu des bras dans les clients (le contrat publie au plus les points d'ancrage pour le diagnostic), voiture de série jouable (pas de modèle 3D).

## Contraintes dures
- Aucune caractéristique déclarée : carrossage, pince, rapport de levier, centres de roulis, anti-plongée et raideur à la roue sont des sorties mesurées, jamais des entrées.
- Aucun code ni classe propre à un véhicule ou à un modèle : les modèles sont des données (`content/suspensions/templates/`).
- 2 000 Hz, aucune allocation dans `Step`, ISO 8855 (x avant, y gauche, z haut, origine au milieu d'essieu au sol), SI.
- Client : frontière inchangée sauf ajout au contrat (RG1003).

## État existant (repris par /write-plan)
- Solveur : `SuspensionKinematics` (`.Solver` : Newton à 6 contraintes sur le porte-moyeu, Jacobien analytique, dérivées par différentiation implicite ; `Evaluate`, `Distance`, `StrutLine`, `SolveRocker`), tables bilinéaires débattement × crémaillère (`Sample`, `BuildTables`), `DoubleWishboneGeometry` et `LinkageKind`, `KinematicPose`, `KinematicsMath`.
- Essieu : `AxleKinematics` (`Create`, `SampleWheel`, `TravelForce`, `TravelTangent`, `SpringTravelForce`, `CoilSpec`). La barre est une raideur × `AntiRollRatio` ; `LinkedAxle` (`TorsionForce`, `LimitTwist`) ; l'essieu rigide est un système 2×2 dans `VerticalDynamics.ImplicitCoupledPairSpeedChange`.
- Pas : `VehicleSimulator.Kinematics` (`UpdateKinematicPoses`, `ComputeKinematicSuspensionForce`, `TransferKinematicWheelForces`, `LimitKinematicTravel`, `RackWheelSteering`) et `VehicleSimulator.Suspension` (`ComputeSuspensionForce`, `ImplicitWheelSpeedChange`, `StepRigidAxleWheel`, `IntegrateSuspensionTravel`). Sous-pas d'au plus 1/400 s. Roue non suspendue à 1 degré de liberté, en Euler linéairement implicite. Effets d'anti-plongée et de levage émergents par travail virtuel.
- Conventions : compression en m depuis la détente complète ; crémaillère positive en virage à gauche ; côté droit = miroir en Y ; barre en N/m, rapports de levier au carré.
- Configuration : `SuspensionConfiguration` et `AxleSuspensionConfiguration.ToSpec` (valeurs partagées surchargées par essieu), `SuspensionKinematicsConfiguration`, `RockerConfiguration`, `LinkedAxleConfiguration`, `HydraulicDamperSpecs` (butée, genou), `UnsprungWheelSpecs`. Validation : `VehicleConfiguration.ValidateSuspensionKinematics` (`InvalidDataException` avec chemin JSON). `PhysicsModelParser.Suspension` gère le producteur (`Historical`, `Tables`, `Linkage`).
- Schéma : `content/vehicles/vehicle.schema.json` (`$defs` `suspensionKinematics`, `suspensionPoint`, `axleSuspension`) ; `tools/content/validate_vehicle_schema.py`. Aucun catalogue de suspensions partagé. Modèle de catalogue : `SurfaceCatalog.Load` (`content/surfaces/`).
- Scénarios : `SuspensionKinematicsScenarios` (parallélogramme, angles, bump steer et centre de roulis, leviers, dérivées, tables, refus), `SuspensionIntegrationScenarios` (équivalence, roulis et plongée, énergie, essieu rigide), `VehicleKinematicsScenarios`, `SuspensionHubScenarios`.
- Contrat : `FrameView.Dynamics` (`SuspensionHubView`, `SuspensionHubWheelView`), rempli par `FrameViewBuilder`.

## Options
| Option | Gain sur « réussi si » | Coût | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Graphe cinématique seul, sans silentblocs | Modèles, Porsche | env. 8 prompts | faible | oui : ne mesure pas le braquage induit par les silentblocs (voitures de série) |
| B. Multicorps dynamique (bras avec masse) | le plus fidèle sur le papier | 15 prompts ou plus | silentblocs raides au-delà de ce que tient 2 000 Hz | oui : temps réel |
| C. Élasto-cinématique quasi-statique (Adams/Car ; Blundell & Harty, *Multibody Systems Approach to Vehicle Dynamics*), périmètre course + série | tout le périmètre | env. 10 prompts | coût CPU du calcul en direct | **retenue** |

## Option retenue et pourquoi
- **Graphe** : des corps (châssis, porte-moyeu à 6 degrés de liberté, corps en rotation à 1 degré de liberté : culbuteur, bras de barre, bras tiré ; essieu rigide), des liaisons (distance rotule-rotule, point sur droite, axe de pivot, crémaillère qui déplace un ancrage, hauteur imposée du centre de roue) et des éléments de force entre deux points ou deux angles (ressort, butée, amortisseur hydraulique existant, torsion de barre, poutre de torsion, troisième ressort).
- **Résolution** : les corps sont résolus dans l'ordre de dépendance, chacun par Newton sur ses seules inconnues, sans branche par type.
- **Contrôle des degrés de liberté au chargement** : autant de lignes que d'inconnues par corps, et Jacobien non singulier sur tout le débattement. Le refus nomme le corps.
- **Couplages** : barre, poutre et troisième ressort sont géométriquement indépendants par côté et couplés seulement par les forces (travail virtuel sur les angles). Seul l'essieu rigide a une géométrie à 2 coordonnées (table 2D, gauche × droite). Modèle `rigidAxle` à 3 biellettes + Panhard ou Watt ; 4 biellettes + Panhard s'arc-boute en roulis et n'est accepté qu'avec silentblocs (refus sinon).
- **Silentblocs** : une liaison sans silentbloc est rigide (contrainte exacte, chemin par tables : les voitures de course ne déclarent rien). Une liaison avec silentblocs devient un ressort axial équivalent. Le porte-moyeu se met alors en équilibre quasi-statique (6 équations, plus la hauteur imposée en multiplicateur) sous les liaisons élastiques et les efforts du pneu au contact (Fx, Fy, Mz) du sous-pas précédent. Le calcul se fait en direct à chaque sous-pas, démarré depuis la pose des tables. Repli si le banc échoue : tables élasto-cinématiques débattement × Fy × Fx.
- **Modèles** : `doubleWishbone`, `doubleWishbonePushrod` / `Pullrod`, `macPherson`, `multiLink` (5 bras), `twistBeam` (deux bras tirés + torsion, modèle simplifié de Reimpell, *The Automotive Chassis*), `rigidAxle` ; modules `uBar` et `heaveSpring`. Points nommés, symétrie gauche/droite automatique, refus de tout point manquant ou en trop.
- **Migration** : l'ancien format `kinematics` est converti vers le graphe et doit prouver l'équivalence. Une fois les 4 voitures migrées, l'ancien format et `LinkageKind` sont retirés. La barre passe de N/m à une raideur en torsion équivalente.
- **Porsche** : points d'ancrage MacPherson et multibras estimés sur données publiques, en conservant hauteurs, carrossage et pince statiques et raideurs à la roue calibrées. Les écarts des autres sorties sont rapportés, pas corrigés.

## Mesures préalables (prompt 01)
Coût actuel de la suspension par pas (banc) et coût d'un équilibre élastique 6×6 démarré à chaud (µs par appel, 4 coins par sous-pas). Seuil : la suspension complète reste dans le budget du pas à 2 000 Hz. Sinon, le prompt des silentblocs prend le repli par tables.

## Pré-mortem : causes et contre-mesures
- Les 4 voitures changent de comportement à la migration → scénario d'équivalence écrit d'abord, intouchable ; migration avant toute correction de données.
- Le Newton générique diverge sur un débattement extrême ou un culbuteur proche du point mort → contrôle du Jacobien sur toute la plage au chargement, refus nommé ; scénario de refus.
- Silentblocs trop chers ou instables (raideur × pas) → équilibre quasi-statique, sans dynamique propre ; banc ; repli par tables.
- Le retard d'un sous-pas sur les efforts du pneu crée une oscillation → scénario d'énergie avec silentblocs (dérive bornée comme `EnergyAndRate`).
- Points d'ancrage Porsche inventés → sources citées dans `SPECIFICATIONS.md` ; statiques calibrées conservées ; écarts rapportés.
- Modèle de poutre de torsion trop simplifié → comparaison au modèle publié et limites écrites dans la doc.
- Raideur de barre convertie fausse → équivalence N/m ↔ N·m/rad vérifiée dans le scénario d'équivalence.

## Questions ouvertes
- Circuit et manœuvre de l'essai en jeu de la 992 Cup.
- Plan à écrire quand le nombre de plans actifs sans prompt `Fait` sera revenu à 2 au plus. À vérifier alors : recouvrement avec 118-hote-modulaire et 119-ffb-indycar-gomme, qui citent la suspension.
