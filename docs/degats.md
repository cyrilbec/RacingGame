# Dégâts

Dégâts permanents et déterministes, issus de l'énergie absorbée aux contacts de caisse. Chantier : `docs/plans/14-degats/`. Cette page est complétée par chaque prompt du plan ; l'état actuel couvre la chaîne de configuration (prompt 01), sans aucun effet sur la conduite.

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

## Vérification

Scénarios headless « Dégâts » (`DamageScenarios.cs`) : chargement de la Porsche, zone automatique, manifeste sans section, mode du rejeu.
