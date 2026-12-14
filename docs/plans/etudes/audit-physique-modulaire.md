# Audit : moteur physique et modèles de composants

**Statut** : constat et proposition. Suivi : étapes 1 et 2 de la feuille de route faites (plan 120), étape 3 faite (plan 121) ; l’inertie de roue a toujours deux valeurs, non unifiée par le plan 121.
**Date** : 2026-12-13
**Périmètre** : `src/RacingGame.Physics` (solveur, contrats, configuration) et blocs `physics` / `physicsModel` de `content/vehicles/*/vehicle.json`.

## Objectif visé

- Chaque composant physique (pneu, suspension, ressort, amortisseur, moteur, boîte, différentiel, freins, direction, aéro) se modifie ou se remplace sans toucher aux autres ni à l'orchestration du pas.
- Chaque composant est un **modèle générique** dont tous les paramètres s'obtiennent à partir de données publiques : cotes, règlements techniques, BoP, étiquettes de pneus, photos, télémétrie de l'utilisateur. Aucune donnée constructeur.
- Des **modèles types** (gabarits) couvrent les systèmes des principales catégories (BTCC, GT3, IndyCar, rallye) : implémenter un type de suspension ou de pneu revient à choisir un gabarit et à saisir quelques cotes.

## Synthèse

Le socle est sain : repère et unités tenus partout, déterminisme au bit près, zéro allocation par pas, 299 fichiers de scénarios headless, empreintes du solveur, contrats d'état (`Save`/`Load`). Ces garde-fous rendent une refactorisation sûre.

La modularité, elle, reste partielle : le pas est écrit dans une seule classe partielle, deux modes de calcul cohabitent, et les paramètres d'un même composant sont répartis entre plusieurs blocs JSON. Les cinq constats qui bloquent l'objectif, par ordre d'impact :

1. **Deux solveurs entremêlés.** Le mode « historique » et le mode `physicsModel` partagent les mêmes méthodes, séparées par des tests `_modelState is null`. Les quatre voitures livrées sont toutes en mode `physicsModel` : le mode historique ne sert plus qu'aux empreintes et aux scénarios synthétiques.
2. **`VehicleSimulator` porte encore pneus, suspension, freins, différentiels et direction** : 28 fichiers partiels, environ 4 000 lignes et 89 champs privés. Seuls le groupe motopropulseur, l'aéro, les aides, les systèmes et les dégâts sont des composants (`Simulation/*Model`).
3. **Le point d'extension du pneu ne couvre plus la loi utilisée.** `ITireForceModel` n'est appelé que par le chemin historique ; en mode `physicsModel`, la brosse combinée est codée dans `TangentDynamics.Step` et seule `TrailShape` passe par l'interface.
4. **Données dispersées, dupliquées et parfois mortes.** Un pneu se décrit dans cinq endroits ; certaines valeurs existent deux fois et divergent déjà (voir « Données »).
5. **Aucun gabarit partagé.** Chaque `vehicle.json` recopie tout (de 600 à 2 100 lignes) ; seules les surfaces ont un catalogue (`content/surfaces/`). La suspension générique par gabarits est cadrée ([cadrage-suspension-generique.md](cadrage-suspension-generique.md)) mais pas encore planifiée.

## Architecture actuelle du pas

`VehicleSimulator.Step` découpe le pas en sous-pas de 1/400 s au plus (`MaxIntegrationStepSeconds`), puis `Advance` enchaîne :

1. boîte (`GearboxModel.Update`), aides (`UpdateDriverAids`), limiteur, combustion (`PowertrainModel.UpdateEngineCombustion`) ;
2. braquage et poses cinématiques (`UpdateKinematicPoses`, `GetFrontWheelSteering`, compliance, dégâts) ;
3. aéro (`AerodynamicsModel.Compute`) ou traînée scalaire de repli (`DefaultAirDrag`) ;
4. par roue : contact (`SampleWheel`), effort de suspension (`ComputeSuspensionForce`), pneu (`ComputeTireForces`), sol meuble, gomme, eau, télémétrie, transfert au châssis (`TransferWheelForces`) ;
5. transmission (`PowertrainModel.StepDrivetrain`, qui rappelle `DistributeWheelTorque` et `PredictNextWheelSpeeds` de `VehicleSimulator` par délégués), rotation des roues et thermique des freins (`UpdateWheelRotation`) ;
6. couple de direction, châssis (`BodyResponse.Solve`), débattement (`IntegrateSuspensionTravel`), sous-cadence pneus (`StepTireSubRate`).

L'ordre est clair et documenté. Le problème n'est pas l'ordre mais le couplage : les étapes 2, 4 et 5 lisent et écrivent directement les tableaux du simulateur, et choisissent leur variante par des tests de présence de données.

## Constats par composant

### Pneus

- **Chemins.** Trois chemins se superposent dans `ComputeTireForces` : historique avec adhérence statique, historique via `ITireForceModel`, et nouveau mode (`StepTangent` → `TangentDynamics`). Le dernier est le seul utilisé par le contenu.
- **Loi physique (mode `physicsModel`).** Brosse à carcasse d'état, solide et fondée sur des grandeurs mesurables : raideurs surfaciques de bande `c_px`, `c_py`, raideurs de carcasse, raideur radiale, longueur d'empreinte `a = √(2 r ρ)`. `α*`, `κ*` et la relaxation sont dérivés, jamais saisis. C'est la bonne base pour un modèle alimenté par des données publiques.
- **Mélange float/double.** `TangentDynamics` calcule en `double`, le reste du pneu en `float`. C'est voulu pour la stabilité, mais ce n'est écrit nulle part comme règle.
- **Paramètres morts en mode nouveau.** `peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `staticGripMultiplier`, `longitudinalSlipStiffness`, `lateralRelaxationLengthMeters` et `tractionSlip.peakSlipRatio` restent dans `tires.compounds[].compound` des quatre voitures. Le parseur les refuse sous `physicsModel` (`PhysicsModelParser.Derived`), mais il les laisse passer dans `physics.tires`, où le solveur ne les lit plus.
- **Carrossage en double.** La poussée et la courbe de carrossage se saisissent dans `tires.frontModel` (`camberThrustPerRad`, `camberGripOptimumRadians`, chemin historique) et dans `physicsModel.front` (`camberThrustPerRad`, `camberOptimumRad`, `camberCurvaturePerRad2`).
- **Thermique, usure, plats, contamination et émissions** : bien isolés (`TireSpatialState`, `TireThermalLayers`, `TireAccumulator`, `TireEmissionModel`), à la sous-cadence de 250 Hz.

### Suspension

- **Quatre variantes**, choisies par la présence de données : roue sans masse non suspendue (rayon), roue coulissante (`UnsprungWheelSpecs`), tables cinématiques (`AxleKinematics`) et essieu lié (`LinkedAxle`, `StepRigidAxleWheel`). À cela s'ajoute la bascule historique / nouveau mode dans `ComputeSuspensionForce` et `IntegrateSuspensionTravel`.
- **Topologies.** Elles sont codées (`LinkageKind` : `DoubleWishbone`, `MacPherson`, `MultiLink` ; `RockerGeometry` ; `LinkedAxleKind`, `LateralGuidance`). Ajouter un système demande du code. Le cadrage de la suspension générique a retenu un graphe de corps et de liaisons décrit en données, avec six gabarits ; il répond à ce point et reste à planifier.
- **Éléments de force agrégés.** Barre antiroulis en N/m à la roue (`antiRollRateNPerMeter`), essieu lié par une raideur globale. Il n'existe ni troisième ressort (indispensable pour l'IndyCar), ni butée paramétrée comme élément séparé.
- **Amortisseur.** `HydraulicDamperSpecs` (genou, butée) suffit pour un amortisseur passif à deux pentes par sens. Il manque la courbe force/vitesse par points, qui est la forme publiée sur les bancs d'amortisseurs.

### Groupe motopropulseur

- **Moteur** (`PowertrainModel`) : courbe de couple à pleine charge 1D (`EngineTorqueMap.Sample`), forme de gaz, frottements et pompage, turbo et wastegate, limiteur, hybride, push-to-pass. Le contenu est riche. Il manque une carte de couple à charge partielle (régime × papillon), qui est l'entrée naturelle des données de banc publiques.
- **Commentaire périmé.** Dans `VehicleSpecs`, le commentaire des blocs du plan 112 (`EngineFriction`, `Wastegate`, `PushToPass`, `Hybrid`, `BrakeThermal`) dit « not yet used by the solver », alors qu'ils sont tous utilisés.
- **Boîte** (`GearboxModel`, `GearboxKind` : synchronisée, à crabots, planétaire) : composant isolé, correct.
- **Différentiels.** Ils restent dans `VehicleSimulator.WheelDrive`, contrairement à la règle des composants :
  - `Drivetrain` ne connaît que `Awd`, `Fwd` et `Rwd`. La répartition AWD est figée à 50/50 (`frontDriveShare = 0.5f`), et le différentiel central n'est évalué que si cette part vaut exactement 0,5.
  - Les facteurs sans nom `0.3f` (autobloquant d'essieu), `0.25f` (central), `0.4f` (viscocoupleur) et `0.03f` ne sont ni des paramètres ni des constantes nommées.
  - Il manque le pont bloqué (spool), le Torsen, la transmission sans différentiel central (Rallye 2) et le différentiel actif piloté.
- **Deux inerties de roue.** `_wheelInertiaKgM2` (manifeste ou 1,35) sert au différentiel, `TireModelSettings.InertiaKgM2` à la rotation. Écart connu et documenté, mais non résolu.

### Freins, direction, aéro

- **Freins.** Couple maximal par essieu × pédale × ABS. La thermique du disque et la friction selon la température sont isolées dans `BrakeThermal`. Le frein à main est codé à `2400f` N·m dans `GetWheelBrakeTorque`. La chaîne maître-cylindre → étrier → plaquette → rayon effectif n'existe pas, alors que ces cotes sont souvent publiques (catalogues AP Racing, Brembo).
- **Direction.** Deux variantes (avec ou sans `SteeringSpecs`, crémaillère ou pivot), assistance par courbe. Elle est intégrée à `VehicleSimulator` (`Steering`, `SteeringCues`) et mêlée au calcul du FFB par travail virtuel. Ce couplage est voulu ; il peut être isolé en un composant.
- **Aéro** (`AerodynamicsModel`, `AeroSpecs`) : corps, éléments, carte aéro, éléments actifs, sillage, décrochage en lacet. C'est le composant le mieux découpé et le plus générique. Le repli `DefaultAirDrag` reste dans le cœur du pas.

## Données et chargement

### Dispersion

Un pneu se décrit aujourd'hui dans cinq blocs :

- `physics.tires` : dimensions, grip global, empreinte ;
- `physics.tires.frontModel` / `rearModel` : masse, inertie, thermique, usure, carrossage historique ;
- `physics.tires.compounds[].compound` : adhérence, pente, glisse ;
- `physicsModel.front` / `rear` : raideurs de brosse, de carcasse, radiale, carrossage du nouveau mode ;
- `physics.suspension.*.unsprungWheel` : raideur et amortissement radiaux utilisés par la dynamique verticale.

### Duplications qui divergent

`physicsModel.*.unsprungMassKg` et `radialDampingNsPerM` sont lus et validés par `PhysicsModelParser`, mais aucune ligne du solveur ne les utilise : la dynamique verticale lit `physics.suspension.*.unsprungWheel` (`massKg`, `tireRateNPerMeter`, `tireDampingNsPerMeter`). Aucun contrôle n'impose l'égalité. Sur la 992 Cup, les valeurs divergent déjà :

| Essieu | `unsprungWheel.tireDampingNsPerMeter` (utilisé) | `physicsModel.radialDampingNsPerM` (ignoré) |
|---|---|---|
| Avant | 600 | 1 300 |
| Arrière | 600 | 1 400 |

Les trois autres voitures ont des valeurs identiques.

### Specs

`VehicleSpecs` est une grosse structure mutable à champs publics (plus de 60 champs, nullables mêlés à des valeurs par défaut implicites). Les valeurs par défaut sont réparties entre `VehicleSpecs` (`Effective*`), `VehicleSimulator` (`Default*`) et les configurations. La règle « une valeur par défaut définie une seule fois » est respectée champ par champ, mais pas par composant : on ne trouve pas en un seul endroit tout ce qui décrit un pneu.

## Règle d'architecture en tension

La règle « Solveur » de `docs/ARCHITECTURE.md` interdit interfaces et méthodes virtuelles dans `Step`. Elle protège le coût et le déterminisme, mais elle pousse à choisir les variantes par des `if` sur la présence de données, ce qui produit le couplage décrit plus haut. `ITireForceModel` y déroge déjà.

Deux techniques respectent l'esprit de la règle tout en rendant les modèles remplaçables :

- **Énumération fermée + `switch`** vers des classes `static` ou `sealed` par modèle : un fichier par modèle, coût nul, déterministe. C'est déjà la forme de `RampLimitedSlip`.
- **Générique contraint à une structure** (`where TModel : struct, ITireModel`) : le JIT et NativeAOT spécialisent sans appel virtuel. C'est réservé aux boucles internes très chaudes, car le nombre de combinaisons croît vite.

Je recommande la première technique pour tous les composants, et d'amender la règle : « ni interface ni méthode virtuelle appelée par référence dans `Step` ; un modèle se choisit par énumération fermée au chargement ».

## Architecture cible proposée

### Contrat d'un composant

Chaque composant de `Physics/Components/<Domaine>/` respecte la même forme :

| Élément | Forme | Exemple pour le pneu |
|---|---|---|
| Specs | `sealed record` immuable, unités SI en suffixe, construit par le chargeur | `TireSpecs` (géométrie, raideurs, composé, thermique) |
| Modèle | `enum` fermée, un fichier `static` par valeur | `TireModelKind.BrushCarcass` |
| État | tableaux plats préalloués, `Reset`, `Save`, `Load` | déflexions, couches thermiques |
| Entrées | `readonly struct` explicite | charge, vitesses de glissement, carrossage, surface |
| Sorties | `readonly struct` | `Fx`, `Fy`, `Mz`, chasse, saturation, chaleur |
| Dérivées | fonctions pures publiées pour les scénarios et les outils | `SlipStiffness`, `SaturationTangent` |

`VehicleSimulator` ne garde que l'orchestration : ordre des étapes, châssis à six degrés de liberté, transfert des efforts et publication. Ce que `PowertrainModel` fait déjà par délégués (`WheelTorqueDistributor`) devient la règle : un composant ne lit jamais les champs d'un autre, il reçoit ses entrées.

### Découpage

| Composant | Variantes à porter (énumération) | Ce qui en sort |
|---|---|---|
| Pneu | `BrushCarcass` (actuel), plus tard une loi de type Pacejka « lite » pour comparer | `ComputeTireForces`, `TangentForces`, `TireMath` |
| Liaison au sol | graphe de suspension (cadrage existant) | `Kinematics`, `Suspension`, `AxleKinematics`, `LinkedAxle` |
| Éléments de force | ressort (linéaire, progressif), amortisseur (points, genou), butée, barre (torsion), troisième ressort, troisième amortisseur | morceaux de `ComputeSuspensionForce` |
| Moteur | courbe pleine charge, carte charge partielle ; atmosphérique, turbo ; hybride en module | déjà `PowertrainModel` |
| Transmission | boîte (déjà isolée), embrayage, convertisseur | déjà `GearboxModel` |
| Différentiel | ouvert, rampes (déjà), Torsen, visqueux, pont bloqué, actif ; central : répartition paramétrée, sans différentiel, visqueux, piloté | `WheelDrive` |
| Frein | couple direct (actuel), chaîne hydraulique (pédale → pression → étrier → rayon), frein à main paramétré | `GetWheelBrakeTorque`, `BrakeThermal` |
| Direction | pivot, crémaillère, assistance | `Steering`, `SteeringCues` |
| Aéro | inchangé | déjà `AerodynamicsModel` |

### Gabarits de données

Chaque domaine reçoit un catalogue dans `content/`, sur le modèle de `content/surfaces/`, avec un schéma par catalogue :

- `content/tires/` : par exemple `gt3-slick-dry`, `gt3-wet`, `indycar-road-primary`, `touring-slick`, `rally-gravel`, `rally-snow-studded` ;
- `content/suspensions/templates/` : les six gabarits du cadrage (`doubleWishbone`, `doubleWishbonePushrod` / `Pullrod`, `macPherson`, `multiLink`, `twistBeam`, `rigidAxle`), plus les modules `uBar` et `heaveSpring` ;
- `content/drivetrains/` : par exemple `rwd-ramp-lsd`, `fwd-plated-lsd`, `awd-rally2-no-center`, `awd-viscous`.

Un véhicule cite un gabarit et ne surcharge que ses écarts : `{"template": "tires/gt3-slick-dry", "overrides": {...}}`. Le chargeur fusionne, puis valide le résultat complet ; une clé inconnue est refusée, comme dans `PhysicsModelParser.RejectKeys`.

Chaque paramètre saisi peut porter sa provenance (`source`, `method` : mesuré, dérivé, estimé, calé sur télémétrie). Le validateur refuse un paramètre `estimé` sans source quand la voiture vise le statut `validated` de [calibration-references.md](../../calibration-references.md).

## Couverture des catégories visées

| Catégorie | Systèmes typiques | Couvert | Manque |
|---|---|---|---|
| GT3 | propulsion, double triangulation, autobloquant à rampes, ABS, TC, boîte séquentielle | oui | gabarits ; points durs multibras à confirmer |
| IndyCar | poussoirs et culbuteurs, troisième ressort, hybride, push-to-pass, pont autobloquant | partiel | troisième ressort et troisième amortisseur |
| BTCC | traction, MacPherson avant, poutre ou multibras arrière, autobloquant à disques, boîte séquentielle, hybride | partiel | gabarit MacPherson, poutre de torsion générique, effet de couple dans la direction (*torque steer*) à vérifier |
| Rallye (Rally2) | 4RM sans différentiel central, autobloquants avant et arrière, MacPherson longue course aux 4 coins, frein à main hydraulique, terre et neige | partiel | transmission sans différentiel central, répartition AWD paramétrée, frein à main paramétré, pneus terre et neige en gabarits |
| Rallye (Rally1) | comme Rally2, avec hybride | partiel | idem, plus la stratégie hybride propre au rallye |

## Paramètres issus de données publiques

| Composant | Données publiques | Paramètres dérivés |
|---|---|---|
| Pneu | marquage (`305/680 R18`), poids du pneu, pression, `g` latéral en courbe stable, télémétrie | rayon, largeur, inertie, `k_z` (pression × surface), `μ`, `c_p` par le gradient de sous-virage, sensibilité à la charge |
| Suspension | photos, modèles 3D, plans de règlement, garde au sol, débattement | points durs, puis rapports de levier, centres de roulis et anti-plongée mesurés en sortie |
| Ressort / amortisseur | fréquences propres typiques par catégorie, bancs publiés (Öhlins TTX, plages connues) | raideur à la roue depuis la fréquence et la masse suspendue, amortissement depuis le taux critique |
| Moteur | puissance et couple homologués, BoP, régime maximal, courbes de banc publiées | courbe pleine charge, frottements par la formule de Chen-Flynn, pompage |
| Transmission | rapports des fiches d'homologation, règlements | rapports, inerties estimées |
| Freins | diamètre de disque, étriers des catalogues, rapport de pédale typique | rayon effectif, couple par bar, masse thermique |
| Aéro | Vmax et puissance (S·Cx), BoP, CFD locale ([aerodynamics.md](../../aerodynamics.md)) | coefficients, carte |

Ce tableau gagnerait à devenir une procédure par composant dans [vehicle-calibration.md](../../vehicle-calibration.md), avec un outil de dérivation dans `tools/content/` qui produise un gabarit à partir de ces entrées.

## Feuille de route proposée

Les étapes sont ordonnées pour que chacune soit vérifiable par les empreintes existantes. Toutes sauf l'étape 1 conservent `fingerprints/solver-m1.json` au bit près.

1. **Retirer le mode historique.** Il faut d'abord convertir les scénarios synthétiques au mode `physicsModel`, puis supprimer les branches `_modelState is null`, l'adhérence statique et les paramètres dérivés du schéma. C'est le plus gros gain de lisibilité. Seule `solver.json` disparaît ou se régénère, avec incrément de `SolverRevision`.
2. **Nettoyer les données.** Une seule source pour la masse non suspendue et les raideurs et amortissements radiaux. Refus des clés mortes dans `physics.tires.compounds`. Un seul bloc de carrossage. Arbitrer d'abord l'amortissement radial de la 992 Cup (600 contre 1 300 et 1 400 N·s/m) ; cet arbitrage change le comportement de cette voiture.
3. **Extraire les composants sans changer les bits** (fait, plan 121) : différentiels, freins, pneu, éléments de force, direction, chacun vers `Components/<Domaine>/` avec ses specs. Les constantes sans nom deviennent des paramètres dont la valeur par défaut garde les bits.
4. **Gabarits et fusion** dans le chargeur, avec schémas par catalogue et migration des quatre voitures sans changement de bits.
5. **Suspension générique** : le plan issu de [cadrage-suspension-generique.md](cadrage-suspension-generique.md), à écrire après l'étape 3 pour qu'il porte sur des composants déjà isolés.
6. **Nouveaux modèles par catégorie** : transmission Rally2 et répartition AWD, troisième ressort IndyCar, chaîne hydraulique des freins, carte de couple à charge partielle, gabarits BTCC et rallye. Chaque modèle arrive avec un scénario analytique et une voiture de test en headless.

Chaque étape relève d'un `/cadrage-plan` puis d'un `/write-plan`. Les étapes 1 à 4 sont des refactorisations protégées par les empreintes ; les étapes 5 et 6 changent le comportement et passent par le calibrage.

## Petits correctifs immédiats

- Corriger le commentaire de `VehicleSpecs` sur les blocs du plan 112.
- Nommer les constantes de `VehicleSimulator.WheelDrive` (`0.3f`, `0.25f`, `0.4f`, `0.03f`) et de `GetWheelBrakeTorque` (`2400f`), puis les ajouter au tableau « Constantes codées en dur » de [PHYSICS.md](../../PHYSICS.md).
- Ajouter un contrôle de chargement qui refuse une divergence entre `unsprungWheel` et `physicsModel`, en attendant l'étape 2.
- Dans le README de `RacingGame.Physics` et dans [tire-model.md](../../tire-model.md), préciser que `ITireForceModel` ne pilote que le chemin historique.

## Questions ouvertes

- Retirer le mode historique est-il acceptable ? Cela invalide les rejeux enregistrés sous l'ancienne signature `legacy`. (Tranché : oui, fait au plan 120 ; ces rejeux sont refusés.)
- Faut-il une seconde loi de pneu (type Pacejka) pour comparer, ou la brosse à carcasse suffit-elle à toutes les catégories ?
- Quel ordre de priorité entre catégories : rallye (transmission, sols meubles) ou IndyCar (troisième ressort) ?
- La règle « Solveur » de `docs/ARCHITECTURE.md` peut-elle être amendée dans le sens proposé ?
