# Contrat — specs, mode et manifeste des dégâts

Lu par les prompts 01 à 06. Un prompt peut ajouter un champ, pas en renommer. Unités SI, repère ISO 8855 (+Y à gauche).

## Mode

- `public enum DamageMode : byte { Off, VisualOnly, Full }` dans `Physics/Contracts`.
- `SimulationSetup` : dernier paramètre facultatif `DamageMode Damage = DamageMode.Off`.
- `Off` : `DamageModel` jamais appelé. `VisualOnly` : calculé et publié, sans effet. `Full` : effets des prompts 04 à 06.
- Véhicule sans `physics.damage` : aucun dégât quel que soit le mode.
- Rejeu : le mode est écrit dans `ReplayHeader` et réappliqué ; `ReplayFile.CurrentFormatVersion` passe de 2 à 3. Une seule version lue (règle de `docs/replay.md`) : un fichier version 2 est refusé avec le message de régénération existant.

## Zones

- `public enum DamageZone : byte { Front, FrontLeft, FrontRight, Left, Right, RearLeft, RearRight, Rear, Floor, Roof }` (10 zones).
- Sphère de collision : champ facultatif `damageZone` (nom camelCase de l'enum). S'il est absent, le chargeur choisit la zone selon la direction du centre ; cette règle est documentée.
- Sondes de sol : `Floor`.
- Porsche, dans l'ordre des 12 sphères de `vehicle.json` : front, frontRight (Y −0,50), frontLeft, rearRight, rearLeft, right, left, right, left, floor, roof, roof. La zone `rear` n'a pas de sphère.

## `physics.damage` (valeurs Porsche initiales)

```json
"damage": {
  "eventGapSeconds": 0.05,
  "zones": {
    "front":      { "elasticEnergyJ": 1200, "plateauForceN": 250000, "maxCrushMeters": 0.60 },
    "frontLeft":  { "elasticEnergyJ": 1000, "plateauForceN": 200000, "maxCrushMeters": 0.45 },
    "frontRight": { "elasticEnergyJ": 1000, "plateauForceN": 200000, "maxCrushMeters": 0.45 },
    "left":       { "elasticEnergyJ": 600,  "plateauForceN": 150000, "maxCrushMeters": 0.20 },
    "right":      { "elasticEnergyJ": 600,  "plateauForceN": 150000, "maxCrushMeters": 0.20 },
    "rearLeft":   { "elasticEnergyJ": 1000, "plateauForceN": 200000, "maxCrushMeters": 0.45 },
    "rearRight":  { "elasticEnergyJ": 1000, "plateauForceN": 200000, "maxCrushMeters": 0.45 },
    "rear":       { "elasticEnergyJ": 1200, "plateauForceN": 220000, "maxCrushMeters": 0.50 },
    "floor":      { "elasticEnergyJ": 6000, "plateauForceN": 400000, "maxCrushMeters": 0.05 },
    "roof":       { "elasticEnergyJ": 1500, "plateauForceN": 120000, "maxCrushMeters": 0.25 }
  },
  "wheels": {
    "bendImpulseNs": 900, "breakImpulseNs": 2500, "bendLoadN": 30000, "breakLoadN": 45000,
    "toePerNsRad": 0.00002, "camberPerNsRad": 0.00001, "brokenToeRad": 0.12, "brokenCamberRad": -0.08,
    "rackOffsetPerNsRad": 0.00001, "maxRackOffsetRad": 0.05,
    "slowLeakLoadN": 38000, "burstLoadN": 50000, "slowLeakBarPerSecond": 0.05, "burstBarPerSecond": 1.5
  },
  "aero": {
    "splitterCrushMeters": 0.10, "splitterDetachEnergyJ": 8000,
    "frontDownforceLossDetached": 0.45, "frontBalanceShiftDetached": -0.06,
    "wingCrushMeters": 0.08, "wingDetachEnergyJ": 6000,
    "rearDownforceLossDetached": 0.55, "dragChangeDetached": -0.08
  },
  "cooling": { "radiatorZone": "front", "efficiencyLossPerMeter": 3.0, "leakCrushMeters": 0.12, "coolantLossPerSecond": 0.01 },
  "engine": {
    "overheatWaterC": 125, "overheatOilC": 155, "overheatDamagePerCSecond": 0.0005,
    "overrevRpm": 9700, "overrevDamagePerRpm2Second": 4e-7, "instantFailureRpm": 11000, "torqueLossAtFullDamage": 0.6
  }
}
```

## Lois (prompts 02, 04, 05)

- Événement de zone : contacts successifs séparés de moins de `eventGapSeconds`. Écrasement ajouté = `max(0, E_événement − elasticEnergyJ) / plateauForceN`, borné par `maxCrushMeters`. L'écrasement est cumulé et permanent.
- Roue : impulsion du coin (zones de coin) ou charge normale du pneu au-delà de `bend*`. Décalages proportionnels à l'excès, signe donné par la direction de l'impulsion. Rupture au-delà de `break*`.
- Splitter (zones `front*`) et aileron (`rear*` et `roof`) : perte linéaire de l'appui jusqu'à `*CrushMeters`, puis détachement si l'énergie d'un événement dépasse `*DetachEnergyJ`.
- Moteur : endommagement dans [0, 1]. Couple multiplié par `1 − torqueLossAtFullDamage·d` ; à 1, ou au-delà de `instantFailureRpm`, moteur serré jusqu'au reset.

## Code

- `DamageSpecs` (record scellé dans `Contracts`, `VehicleSpecs.Damage`, `null` si la section est absente). Chaque valeur par défaut est définie une seule fois.
- La section passe par `vehicle.schema.json` et `tools/validate_vehicle_schema.py`.
