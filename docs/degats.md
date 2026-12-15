# Dégâts

Dégâts permanents et déterministes, issus de l'énergie absorbée aux contacts de caisse. Porsche 992 GT3 R et Mercedes-AMG GT3 calibrées ; la Porsche 992 GT3 Cup reprend la section de la R. En `Full`, effets sur le train roulant, la direction, l'aéro, le refroidissement, le moteur et la géométrie de collision.

## Principe

- Les dégâts sont calculés en fin de pas `n` et lus au pas `n + 1`. L'écrasement est cumulé et permanent jusqu'au reset.
- Les effets sont des décalages ou des facteurs appliqués aux grandeurs existantes, jamais une recopie des specs.
- Un véhicule sans section `physics.damage` ne subit aucun dégât, quel que soit le mode (les trois véhicules livrés en ont une).

## Mode

`DamageMode` (`RacingGame.Physics.Contracts`), passé par `SimulationSetup.Damage` (dernier paramètre, `Off` par défaut) :

| Mode | Effet |
| --- | --- |
| `Off` | Le modèle n'est jamais appelé ; les empreintes du solveur restent identiques au bit près. |
| `VisualOnly` | Calculé et publié, sans rien appliquer à la conduite. |
| `Full` | Effets sur la conduite (roues, aéro, refroidissement, moteur, géométrie). |

Le mode est écrit dans l'en-tête du rejeu (format version 3, voir [replay.md](replay.md)) et `SessionComposer` le transmet au solveur : celui du rejeu fait foi, sinon celui de `SessionCompositionRequest.Damage`.

## Zones

`DamageZone` : `Front`, `FrontLeft`, `FrontRight`, `Left`, `Right`, `RearLeft`, `RearRight`, `Rear`, `Floor`, `Roof`. Chaque sphère de collision porte une zone (`ChassisCollisionSphere.Zone`) ; les sondes de sol sont toujours `Floor`.

Champ facultatif `damageZone` d'une sphère (nom camelCase). Sans ce champ, le chargeur choisit la zone selon le centre de la sphère (X vers l'avant, Y à gauche, Z vers le haut, origine au milieu des essieux), `DamageZoneRules.FromCenter` :

1. `|x| >= 1 m` : avant ou arrière selon le signe de `x` ; coin (`FrontLeft`, `FrontRight`, `RearLeft`, `RearRight`) si `|y| >= 0,3 m`, sinon `Front` ou `Rear`.
2. Sinon `|y| >= 0,6 m` : `Left` (`y > 0`) ou `Right`.
3. Sinon `z >= 0,8 m` : `Roof`, sinon `Floor`.

La Porsche déclare les zones de ses 16 sphères explicitement ; la zone `rear` n'a pas de sphère.

## Section `physics.damage` du manifeste

Facultative, validée par `vehicle.schema.json` et par le chargeur (`DamageSpecs`, `VehicleSpecs.Damage`, `null` si absente). Chaque valeur par défaut est définie une seule fois, dans `DamageSpecs`.

- `eventGapSeconds` : deux contacts d'une zone séparés de moins que cette durée forment un événement.
- `zones` : par zone, `elasticEnergyJ`, `plateauForceN`, `maxCrushMeters` (loi d'écrasement).
- `wheels`, `aero`, `cooling`, `engine` : seuils et décalages des roues, de l'aérodynamique, du refroidissement et du moteur (décrits plus bas).

Les défauts de `DamageSpecs` sont les valeurs initiales de la Porsche 992 GT3 R ; le `vehicle.json` de chaque véhicule porte les valeurs retenues (voir les sections de calibration).

## Énergie et écrasement

`DamageModel` (`Physics/Components/Systems/DamageModel.cs`) n'existe qu'en mode `VisualOnly` ou `Full` et pour un véhicule qui a une section `physics.damage`. Sinon `VehicleSimulator` ne l'appelle jamais : rien n'est écrit et les empreintes restent identiques au bit près.

- **Capture.** Chaque contact de caisse porte sa zone (zone de la sphère, `Floor` pour les sondes de sol). Après la résolution des vitesses d'un collecteur, le solveur calcule l'énergie dissipée par ses impulsions *normales* : `−(s·W₁ + ½·s²·W₂)`, bornée à 0, où `W₁` et `W₂` sont les travaux linéaire et quadratique des impulsions normales (formule de `linearWork`/`quadraticWork`) et `s` le facteur de réduction du collecteur. Cette énergie est répartie sur les contacts au prorata de leur impulsion normale. L'impulsion tangentielle est enregistrée mais jamais comptée : le frottement d'une glissade ne dégrade pas la caisse. Un contact fusionné (même point, même normale) garde la zone du contact le plus profond.
- **Tampon.** `DamageModel.Record(zone, impulsion normale, impulsion tangentielle, énergie)` cumule par zone sur le pas dans des tableaux préalloués (dix zones) : pas d'allocation, taille indépendante du nombre de contacts et des résolutions successives du pas.
- **Événement de zone.** Les contacts d'une zone séparés de moins de `eventGapSeconds` forment un événement, dont l'énergie `E` s'accumule de pas en pas. Écrasement de l'événement : `max(0, E − elasticEnergyJ) / plateauForceN`. À chaque pas, seule la variation est ajoutée à l'écrasement cumulé de la zone, qui reste borné par `maxCrushMeters`. `EventCount` augmente quand l'énergie d'un événement dépasse pour la première fois le seuil élastique de sa zone ; `LastEventEnergyJ[zone]` est l'énergie de l'événement en cours ou du dernier ; `TotalAbsorbedEnergyJ` cumule l'énergie de tous les contacts écrasables, sous le seuil élastique comme au-delà.
- **Publication.** `DamageState` : `VehicleRenderSnapshot.Damage`/`HasDamage` puis `FrameView.Damage` (`DamageView` ; poids de zone `ZoneWeight01` calculés par l'hôte ; vide en `Off` ou sans section). `DamageState` porte aussi les décalages de roues, les facteurs d'aéro et de refroidissement et l'état du moteur (sections suivantes). `Reset` revient à l'état intact. L'interpolateur de la session transmet l'état le plus récent.
- **Ordre.** Les dégâts sont calculés en fin de pas `n` (`EndStep`, après les sous-pas) ; en `Full`, le solveur les lit au pas `n + 1`.

## Géométrie

En `Full`, une caisse écrasée est réellement plus courte. Les sphères de collision de la zone reculent de `CrushMeters` vers l'intérieur selon la normale de la zone (avant : −X ; coins : diagonale ; gauche : −Y ; arrière : +X ; plancher : +Z ; toit : −Z), rayon inchangé. Une copie préallouée des sphères est restaurée au `Reset` et mise à jour en fin de pas depuis `DamageState` ; `AdvanceChassis` et `FindChassisImpact` la lisent (même chemin de code qu'en `Off`, sur les sphères nominales). Les sondes de sol ne bougent pas. Le recul s'éloigne de l'obstacle : il ne crée pas d'interpénétration. Mesure : deux chocs frontaux à 30 km/h, avant 9,0 cm : le second contact a lieu 2,0 cm plus loin, le nez le plus avancé passant de la sphère avant (2,32 m) aux sphères de coin (2,30 m).

## Calibration Porsche

Outil : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --damage-report` (tour propre d'Imola, vibreurs compris, puis chocs et atterrissages de référence, tout en `Full`). Le tour est piloté par le module d'IA (rythme 85 %), pas par le `LapDriver`, qui ne termine plus le tour d'Imola (sortie à 660 m). Impulsion = `m·|Δv|` sur le choc (le tour propre n'a aucun contact de coin). Les mesures datent d'une masse de 1293 kg ; le manifeste donne aujourd'hui 1283 kg (à remesurer avec `--damage-report`).

| Mesure (Porsche, 1293 kg) | Énergie max d'événement | Charge normale max d'un pneu | Écrasement |
|---|---|---|---|
| Tour propre d'Imola (152,9 s) | plancher 289 J, autres zones 0 | 6434 N | aucun, 0 événement |
| Atterrissage après 5 / 10 / 15 cm de chute | plancher 77 / 408 / 879 J | 6709 / 8303 / 9364 N | aucun |
| Frontal 30 km/h | avant 44,6 kJ (impulsion 10,8 kN·s) | 4431 N | avant 9,5 cm |
| Frontal 60 km/h | avant 178 kJ (21,5 kN·s) | 6540 N | avant 39,2 cm |
| Frontal 100 km/h | avant 485 kJ, coin avant gauche 9,7 kJ (35,9 kN·s) | 8913 N | avant 60 cm (borne), coin 2,3 cm |
| Latéral perpendiculaire 60 km/h | côté 174 kJ (21,5 kN·s) | 7087 N | côté 20 cm (borne) |

Seuils retenus dans `vehicle.json` (marge d'au moins 1,5 sur le tour propre et sur l'atterrissage de 15 cm) :

| Valeur | Défaut de `DamageSpecs` | Retenue | Justification |
|---|---|---|---|
| `elasticEnergyJ` avant, arrière | 1200 | 2000 | 5 km/h (1,25 kJ) ne laisse aucune trace |
| `elasticEnergyJ` coins avant et arrière | 1000 | 1500 | idem, coin moins rigide que l'axe |
| `elasticEnergyJ` côtés | 600 | 1000 | glissade le long d'un mur sans dégât notable |
| `elasticEnergyJ` plancher | 6000 | 6000 | 289 J en tour, 879 J à l'atterrissage : marge 6,8 |
| `plateauForceN` avant, coins, arrière, côtés | 250 / 200 / 220 / 150 kN | 450 / 360 / 400 / 270 kN (facteur 1,8) | écrasement de l'avant à 60 km/h de 39 cm, dans les 0,20 à 0,45 m des essais de choc publics (NCAP, IIHS : 0,4 à 0,6 m pour une voiture de série, caisse GT plus rigide) |
| `bendLoadN`, `breakLoadN` | 30000, 45000 | 16000, 28000 | 1,7 fois le maximum d'un pneu à l'atterrissage de 15 cm (9364 N), 2,5 fois celui du tour |
| `slowLeakLoadN`, `burstLoadN` | 38000, 50000 | 20000, 30000 | au-dessus de `bendLoadN`, ordre conservé |
| `bend*Impulse`, `break*Impulse`, plancher, toit | inchangés | inchangés | impulsion nulle sur un tour propre, 10 à 36 kN·s en choc franc |

Aucun écart au défaut n'atteint un facteur 2 (le plus grand est 1,8 sur `plateauForceN`). `vehicle.json` fait foi.

## Calibration Mercedes-AMG GT3

Même outil (`--damage-report` mesure chaque véhicule livré), même méthode et mêmes marges que la Porsche. Les 16 sphères de caisse n'ont pas de champ `damageZone` : zones déduites par `DamageZoneRules.FromCenter`, géométrie inchangée. Masse mesurée 1329 kg (Porsche 1293 kg) ; le manifeste donne aujourd'hui 1319 kg.

| Mesure (Mercedes) | Énergie max d'événement | Charge normale max d'un pneu | Écrasement |
|---|---|---|---|
| Tour propre d'Imola (147,2 s, IA 85 %) | plancher 143 J, autres zones 0 | 7284 N | aucun, 0 événement |
| Atterrissage après 5 / 10 / 15 cm de chute | plancher 0 / 209 / 629 J | 6495 / 8672 / 10078 N | aucun |
| Frontal 30 km/h | avant 45,9 kJ (11,1 kN·s) | 3999 N | avant 9,7 cm |
| Frontal 60 km/h | avant 183 kJ (22,1 kN·s) | 5235 N | avant 40,3 cm |
| Frontal 100 km/h | avant 509 kJ (36,9 kN·s) | 9202 N | avant 60 cm (borne) |
| Latéral perpendiculaire 60 km/h | côté 179 kJ (22,1 kN·s) | 8636 N | côté 20 cm (borne) |

Seuils retenus dans `vehicle.json` : ceux de la Porsche (élastique 2000 / 1500 / 1000 / 6000 J, plateaux 450 / 360 / 270 / 400 kN, `bendLoadN` 16000, `breakLoadN` 28000, fuite 20000 / 30000 N).

- Marge sur `bendLoadN` (16000 N) : 2,2 sur le tour propre (7284 N), 1,6 à l'atterrissage de 15 cm (10078 N).
- Plancher : 143 J en tour, 629 J à l'atterrissage, marge 9,5.
- Écrasement à 60 km/h de 40 cm, dans 0,20 à 0,45 m.
- Masse et sphères voisines de celles de la Porsche : les seuils de caisse restent valables, aucun écart supérieur à un facteur 2.
- Seule différence : régimes moteur (zone de la redline 7600 contre 9250 tr/min) : `overrevRpm` 8000 et `instantFailureRpm` 9000 au lieu de 9700 et 11000 (mêmes rapports à la redline).
- Scénario « Dégâts : calibration Mercedes-AMG GT3 » : tour terminé, 0 événement, marges 1,5, frontal 60 km/h borné.

## Train roulant et pneus

Actif en `Full` seulement ; en `VisualOnly` les décalages sont calculés et publiés (`DamageState`) sans effet. L'état du pas n s'applique au pas n + 1.

- **Impulsion de roue** : normale seulement, repère caisse. Zone de coin (`frontLeft` → roue 0, `frontRight` → 1, `rearLeft` → 2, `rearRight` → 3) ; `left` et `right` se partagent entre les deux roues du côté selon l'abscisse X du contact entre les essieux. Somme glissante sur 0,1 s : un choc compte en entier, un frottement prolongé seulement par sa poussée constante (sinon une glissade de 1 s casserait la roue). Un événement suit `eventGapSeconds`.
- **Charge normale** : l'excès au-dessus de `bendLoadN`, intégré sur le pas, s'ajoute à l'impulsion. `breakLoadN` ou `breakImpulseNs` : roue cassée (`BrokenWheelMask`), pincement `brokenToeRad`, carrossage `brokenCamberRad`.
- **Déformation** : au-delà de `bendImpulseNs`, pincement (`toePerNsRad`), carrossage (`camberPerNsRad`) et, aux roues avant, `RackOffsetRad` (`rackOffsetPerNsRad`, borné par `maxRackOffsetRad`) croissent avec l'excès. Signe : poussée vers l'intérieur = pincement positif (convergence), carrossage négatif ; la crémaillère tourne les deux roues avant du côté poussé.
- **Application** (`VehicleSimulator.DamageWheels.cs`) : après la cinématique, l'axe de chaque roue est tourné dans le repère caisse (carrossage autour de X, lacet autour de Z : convergence à gauche = lacet négatif). Le décalage de crémaillère s'ajoute à l'angle des roues avant, jamais à l'angle du volant. `WheelSteeringAnglesRad` et `WheelCamberAnglesRad` montrent la roue faussée, arrière comprise ; dérive, couple de rappel asymétrique et usure en découlent sans autre code.
- **Fuite** : `slowLeakLoadN` et `burstLoadN` (charge normale) fixent un taux permanent `TireLeakBarPerSecond` (`slowLeakBarPerSecond`, `burstBarPerSecond`). Choix : la pression étant recalculée à chaque pas depuis la température de carcasse, la fuite agit par une fraction de masse d'air par roue (`TireSpatialState`, remise à 1 par `Reset`) qui multiplie la pression absolue (relative + 1,01325 bar) ; elle décroît de `taux · dt / p_abs`, donc la pression relative (`max(0, p_abs · m − atmosphère)`) baisse linéairement de `taux` bar/s à température constante jusqu'à 0 (pneu à plat).
- **Pneu à plat** : le plancher de pression du pneu est 0 bar relatif ; les raideurs radiale et de carcasse gardent au moins 20 % de leur valeur nominale (`TirePressureLaw`, le flanc et la jante portent la charge). Les trois calculs de pression (sans bloc thermique, trois nœuds, couches) partagent `TireSpatialState.LeakedPressureBar` ; le chemin sans bloc thermique suit la loi des gaz parfaits sur la pression absolue.
- **Déclenchement des fuites** : `slowLeakLoadN` et `burstLoadN` se comparent à la charge normale filtrée (filtre du premier ordre exact, constante de temps fixe de 10 ms), pas à la charge d'un seul pas : un choc d'impulsion J lit J / 10 ms quelle que soit la cadence, un pic d'un pas ne crève pas. Une roue sans fuite ne passe pas par `LeakedPressureBar` (au bit près d'un pas à l'autre).

Mesure (Porsche, bande de frottement à gauche, 40 km/h, 8°) : pincement avant gauche 0,64°, crémaillère −0,32°, lacet moyen −0,033 rad/s (0,000 sans dégât), couple moyen au volant 2,0 N·m (0,15 sans dégât) ; à 100 km/h la roue casse. Fuite de 0,05 bar/s pendant 10 s : −0,500 bar. Essai matériel restant : sensation au Moza R12 après un choc.

## Aéro et refroidissement

Actif en `Full` seulement ; en `VisualOnly` les facteurs sont calculés et publiés sans effet. L'état du pas n s'applique au pas n + 1 (`VehicleSimulator.DamageBody.cs`, `DamageModel.UpdateAero`, `UpdateCooling`).

- **Splitter** (zones `front*`) et **aileron** (zones `rear*` et `roof`) : l'écrasement le plus grand de l'ensemble fixe la perte, linéaire jusqu'à la moitié de la perte « détaché » à `splitterCrushMeters` / `wingCrushMeters`. Un événement dont l'énergie dépasse `*DetachEnergyJ`, au-delà de cet écrasement, détache la pièce pour de bon (`SplitterDetached`, `WingDetached`) : perte complète (`frontDownforceLossDetached`, `rearDownforceLossDetached`).
- **Facteurs** : `FrontDownforceScale`, `RearDownforceScale`, `DragScale = 1 + dragChangeDetached · part de l'aileron perdue` ; avec le splitter détaché, la balance de la carte d'appui est décalée de `frontBalanceShiftDetached`. `AerodynamicsModel.Compute` les reçoit en entrée explicite (`AeroDamageFactors`) : appui avant et arrière par coin de la carte, traînée de la carte, du corps et des éléments ; sans carte, l'appui de chaque élément est pondéré par sa part avant. Intact : facteurs exactement 1, charges identiques au bit près.
- **Radiateur** : `CoolingEfficiency01 = clamp(1 − efficiencyLossPerMeter · écrasement de radiatorZone)`. Il réduit `coolingDrag.ductOpening` (traînée et balance de refroidissement) et multiplie le terme de refroidissement de l'eau par l'air dans `VehicleSystemsModel`.
- **Fuite** : au-delà de `leakCrushMeters`, `CoolantFraction01` perd `coolantLossPerSecond` par seconde ; il multiplie le refroidissement de l'eau et la capacité thermique de l'eau (plancher 5 %).

Mesure (Porsche, choc frontal à 60 km/h puis 100 km/h tenus 60 s) : appui avant ×0,55 (192 N contre 411 N), efficacité du radiateur 0, eau 146 °C contre 90 °C intacte ; aileron détaché : traînée 452 N contre 490 N.

## Moteur

- **Endommagement** `EngineDamage01` dans [0, 1] (`DamageModel.UpdateEngine`, régime, eau et huile lus en fin de pas) : surchauffe `(eau − overheatWaterC)⁺ + (huile − overheatOilC)⁺` fois `overheatDamagePerCSecond · dt` ; surrégime imposé (rétrogradage, roues) `(rpm − overrevRpm)² · overrevDamagePerRpm2Second · dt`. Au-dessus de `instantFailureRpm`, ou à 1 : moteur serré (`EngineSeized`, irréversible jusqu'au `Reset`). Le limiteur coupe bien avant `overrevRpm` : la conduite normale n'endommage rien (tour propre d'Imola à 0).
- **Couple** : `availableNetTorque` multiplié par `1 − torqueLossAtFullDamage · EngineDamage01` (`PowertrainModel.UpdateEngineCombustion`).
- **Moteur serré** (choix) : arrêté, sans redémarrage ni relance par les roues jusqu'au reset ; il freine à 1 500 N·m au-dessus de 200 tr/min à travers l'embrayage, et l'embrayage assisté reste engagé : roues motrices bloquées quand un rapport est engagé, libres sinon.
- **Tableau de bord** : `engineAlarm` reste piloté par la température ; `engineDamage01` (`DashboardSignal.EngineDamage01`) suit l'état, publié en `Full` et `VisualOnly`, indisponible en `Off`.

Mesure : 9 800 tr/min pendant 1 s : 0,004 ; 11 000 tr/min : casse ; eau à 135 °C pendant 10 s : 0,05 ; moteur à moitié abîmé : couple ×0,70 ; moteur serré à 100 km/h, rapport engagé : 30 km/h après 3 s contre 86 km/h intact.

## Modèle 3D

GLB de la Porsche retouché par `tools/content/blender/damage_morphs.py`. Îlots de triangles de la carrosserie `Object_96` reconnus par leur boîte (splitter : avant, z < 0,5 m ; aileron et supports : arrière, z > 0,7 m) et séparés en nœuds `MAIN_BODY_47/dmg_splitter` et `MAIN_BODY_47/dmg_wing` (matériau d'origine, îlots déjà disjoints : aucune ouverture à reboucher). Formes `dmg_<zone>` (10 zones) sur les 5 maillages de carrosserie (`Object_96`, portières `Object_208`/`Object_242`, `Object_90`, `Object_93`) : déplacement vers l'intérieur de `maxCrushMeters` du manifeste, décroissance sur 0,3 m depuis la face, froissement 70-100 % par bruit de valeur à graine fixe. Aucun chemin de nœud existant ne disparaît (vérifié par comparaison du JSON glTF avant/après).

Relance : importer l'original dans Blender puis `import damage_morphs; damage_morphs.run(entrée, vehicle.json, sortie, PORSCHE)`, ou `blender --background --python tools/content/blender/damage_morphs.py -- <entrée.glb> <vehicle.json> <sortie.glb>`. Autre véhicule : nouvelle configuration (maillages, prédicats d'îlots) ; le script en porte trois (`PORSCHE`, `MERCEDES`, `CUP`, voir [tools/README.md](../tools/README.md)). L'original sans formes n'est plus conservé : repartir du modèle source téléchargé. Licence du modèle inconnue : ne pas publier le GLB.

Mercedes-AMG GT3 : `damage_morphs.run(entrée, vehicle.json, sortie, MERCEDES)` ; formes `dmg_<zone>` sur 18 maillages extérieurs et nœud `dmg_wing` (aileron, dérives et supports de 4 maillages fusionnés), sans `dmg_splitter` (lèvre avant intégrée au pare-chocs). Licence inconnue : ne pas publier le GLB.

## Adversaires

- Publiés par la session depuis FrameView 14 (plan 71, prompt 09) : `OpponentState` porte l'écrasement par zone, le masque de roues cassées et les pièces détachées ; l'hôte en tire `OpponentExtraView.ZoneWeight01` (écrasement / borne de la zone du véhicule de l'adversaire, même formule que le joueur), `BrokenWheelMask`, `SplitterDetached` et `WingDetached`. Godot (`OpponentVehicleView`) et Unreal (`ARacingOpponentPawn`, `URacingCarDamage`) les lisent.
- Mode : les adversaires ont le modèle de dégâts en `VisualOnly` dès que le mode du joueur n'est pas « Désactivés » ; l'écrasement n'agit pas sur leur dynamique (`DamageMode` Full ne vaut que pour la voiture du joueur).
- Historique : avant FrameView 14, dégâts non calculés par la session pour les adversaires ; la décision U2 (calcul par la session, publication de poids de zone et de pièces détachées) est exécutée par ce prompt.
- Gardé par « frontière : dégâts des adversaires ».

## Rendu, audio, tableau de bord, réglage

- **Rendu** : `VehicleDamageVisualizer` (`IVehicleVisualExtension`, fabrique `null` sans forme ni pièce `dmg_*`) pose le poids de chaque forme `dmg_<zone>` à `ZoneWeight01` (`CrushMeters / maxCrushMeters`, calculé par l'hôte) et masque `dmg_splitter` / `dmg_wing` ; `Reset` remet tout à zéro. Il ne lit que `FrameView.Damage` (`DamageView`).
- **Audio** : la force de l'événement `Impact` vaut `somme(LastEventEnergyJ) / PhysicsSession.ImpactReferenceEnergyJ` (150 kJ, environ un frontal à 60 km/h) quand `Damage` est publié et qu'un événement a absorbé de l'énergie ; sinon impulsion / 120 N·s, seuil 22 N·s inchangé. Aucun nouveau son FMOD (banque non fournie).
- **Tableau de bord** : `damageWarning` (`DashboardSignal.DamageWarning`) vaut 1 si pièce détachée, roue cassée, fuite de pneu ou `EngineDamage01 > 0,2` ; mêmes conditions de disponibilité que `engineDamage01`. Aucune LED Porsche branchée (pas de nœud libre vérifié) ; configurable dans `dashboardLights` si besoin.
- **Réglage** : `VehicleUserSettings.DamageMode` (défaut `Full`, par véhicule) → `SessionCompositionRequest.Damage` → `SimulationSetup.Damage` au lancement ; choix dans l'écran des réglages (« Dégâts »). Un rejeu impose le mode de son en-tête.

## Vérification

Scénarios headless « Dégâts » (`DamageScenarios.cs`, `RG_ONLY="Dégâts"`) : catalogue détaillé dans le [README de `RacingGame.Physics.Headless`](../src/RacingGame.Physics.Headless/README.md#dégâts). Ils couvrent la configuration, les modes (trajectoire de `VisualOnly` identique à `Off`, reset, zéro allocation en `Full`), les chocs, les roues, l'aéro, le moteur, le tableau de bord, l'audio, le réglage du mode et la calibration des deux véhicules calibrés.

En `Full`, la trajectoire du choc frontal s'écarte de `Off` (aéro abîmée, puis sphères reculées) : la manœuvre `choc-frontal-degats` (60 km/h, `Full`) de `SolverFingerprintScenarios` fige l'état publié dans `fingerprints/solver-m1.json`, les autres manœuvres restent celles de `Off`.
