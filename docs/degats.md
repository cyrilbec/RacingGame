# Dégâts

Dégâts permanents et déterministes, issus de l'énergie absorbée aux contacts de caisse. Chantier : `docs/plans/14-degats/`. Cette page est complétée par chaque prompt du plan ; l'état actuel couvre la chaîne de configuration (prompt 01) et la mesure de l'énergie et de l'écrasement par zone (prompt 02), sans aucun effet sur la conduite.

## Principe

- Les dégâts sont calculés en fin de pas `n` et lus au pas `n + 1`. L'écrasement est cumulé et permanent jusqu'au reset.
- Les effets sont des décalages ou des facteurs appliqués aux grandeurs existantes, jamais une recopie des specs.
- Un véhicule sans section `physics.damage` ne subit aucun dégât, quel que soit le mode (la Mercedes-AMG GT3 n'en a pas).

## Mode

`DamageMode` (`RacingGame.Physics.Contracts`), passé par `SimulationSetup.Damage` (dernier paramètre, `Off` par défaut) :

| Mode | Effet |
| --- | --- |
| `Off` | Le modèle n'est jamais appelé ; les empreintes du solveur restent identiques au bit près. |
| `VisualOnly` | Calculé et publié, sans rien appliquer à la conduite. |
| `Full` | Effets sur la conduite (prompts 04 à 06). |

Le mode est écrit dans l'en-tête du rejeu (format version 3, voir [replay.md](replay.md)) et `SessionComposer` le transmet au solveur : celui du rejeu fait foi, sinon celui de `SessionCompositionRequest.Damage`.

## Zones

`DamageZone` : `Front`, `FrontLeft`, `FrontRight`, `Left`, `Right`, `RearLeft`, `RearRight`, `Rear`, `Floor`, `Roof`. Chaque sphère de collision porte une zone (`ChassisCollisionSphere.Zone`) ; les sondes de sol sont toujours `Floor`.

Champ facultatif `damageZone` d'une sphère (nom camelCase). Sans ce champ, le chargeur choisit la zone selon le centre de la sphère (X vers l'avant, Y à gauche, Z vers le haut, origine au milieu des essieux), `DamageZoneRules.FromCenter` :

1. `|x| >= 1 m` : avant ou arrière selon le signe de `x` ; coin (`FrontLeft`, `FrontRight`, `RearLeft`, `RearRight`) si `|y| >= 0,3 m`, sinon `Front` ou `Rear`.
2. Sinon `|y| >= 0,6 m` : `Left` (`y > 0`) ou `Right`.
3. Sinon `z >= 0,8 m` : `Roof`, sinon `Floor`.

La Porsche déclare les zones de ses 12 sphères explicitement ; la zone `rear` n'a pas de sphère.

## Section `physics.damage` du manifeste

Facultative, validée par `vehicle.schema.json` et par le chargeur (`DamageSpecs`, `VehicleSpecs.Damage`, `null` si absente). Chaque valeur par défaut est définie une seule fois, dans `DamageSpecs`.

- `eventGapSeconds` : deux contacts d'une zone séparés de moins que cette durée forment un événement.
- `zones` : par zone, `elasticEnergyJ`, `plateauForceN`, `maxCrushMeters` (loi d'écrasement).
- `wheels`, `aero`, `cooling`, `engine` : seuils et décalages des prompts 04 et 05.

Les valeurs initiales de la Porsche 992 GT3 R sont dans `contrat-specs.md` du plan et dans son `vehicle.json`.

## Énergie et écrasement

`DamageModel` (`Physics/Simulation/DamageModel.cs`) n'existe qu'en mode `VisualOnly` ou `Full` et pour un véhicule qui a une section `physics.damage`. Sinon `VehicleSimulator` ne l'appelle jamais : rien n'est écrit et les empreintes restent identiques au bit près.

- **Capture.** Chaque contact de caisse porte sa zone (zone de la sphère, `Floor` pour les sondes de sol). Après la résolution des vitesses d'un collecteur, le solveur calcule l'énergie dissipée par ses impulsions *normales* : `−(s·W₁ + ½·s²·W₂)`, bornée à 0, où `W₁` et `W₂` sont les travaux linéaire et quadratique des impulsions normales (formule de `linearWork`/`quadraticWork`) et `s` le facteur de réduction du collecteur. Cette énergie est répartie sur les contacts au prorata de leur impulsion normale. L'impulsion tangentielle est enregistrée mais jamais comptée : le frottement d'une glissade ne dégrade pas la caisse. Un contact fusionné (même point, même normale) garde la zone du contact le plus profond.
- **Tampon.** `DamageModel.Record(zone, impulsion normale, impulsion tangentielle, énergie)` cumule par zone sur le pas dans des tableaux préalloués (dix zones) : pas d'allocation, taille indépendante du nombre de contacts et des résolutions successives du pas.
- **Événement de zone.** Les contacts d'une zone séparés de moins de `eventGapSeconds` forment un événement, dont l'énergie `E` s'accumule de pas en pas. Écrasement de l'événement : `max(0, E − elasticEnergyJ) / plateauForceN`. À chaque pas, seule la variation est ajoutée à l'écrasement cumulé de la zone, qui reste borné par `maxCrushMeters`. `EventCount` augmente quand l'énergie d'un événement dépasse pour la première fois le seuil élastique de sa zone ; `LastEventEnergyJ[zone]` est l'énergie de l'événement en cours ou du dernier ; `TotalAbsorbedEnergyJ` cumule l'énergie de tous les contacts écrasables, sous le seuil élastique comme au-delà.
- **Publication.** `DamageState` (`contrat-etat.md` du plan) : `VehicleRenderSnapshot.Damage`/`HasDamage` puis `VehiclePresentation.Damage` (`null` en `Off` ou sans section). Les champs des prompts 04 et 05 valent leur valeur intacte (facteurs à 1) tant que leurs modèles n'existent pas. `Reset` revient à l'état intact. L'interpolateur de la session transmet l'état le plus récent.
- **Ordre.** Les dégâts sont calculés en fin de pas `n` (`EndStep`, après les sous-pas) ; rien ne les lit encore dans le solveur.
- **Ordre de grandeur (Porsche, valeurs initiales).** À 5 km/h l'énergie cinétique (1,25 kJ) est au niveau du seuil élastique de l'avant (1,2 kJ) : l'écrasement est de l'ordre du dixième de millimètre. Un choc frontal à 30 km/h écrase l'avant de 17 cm, à 60 km/h il atteint la borne de 60 cm. La calibration appartient au prompt 03.

## Vérification

Scénarios headless « Dégâts » (`DamageScenarios.cs`) : chargement de la Porsche, zone automatique, manifeste sans section, mode du rejeu ; choc frontal à 5, 30, 60 et 100 km/h, glissade contre choc perpendiculaire, choc de coin, trajectoire de `VisualOnly` identique à `Off`, reset, zéro allocation en `Full`. La manœuvre `choc-frontal-degats` (60 km/h, `Full`, « Empreinte dégâts ») de `SolverFingerprintScenarios` fige l'état publié dans `fingerprints/solver.json`.
