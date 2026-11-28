# Contrat — forme du plat

Lu par les prompts 02 et 03. Un prompt peut ajouter, pas renommer.

## Lobes publiés (prompt 02)

Types dans `RacingGame.Physics/Contracts` (à côté de `TireDeformation.cs`), structures sans allocation :

| Type | Champs | Sens |
|---|---|---|
| `TireFlatSpotLobe` | `CenterRad` (angle matière φ, [0, 2π)), `HalfWidthRad` (> 0), `DepthMeters` (≥ 0) | un creux du profil |
| `TireFlatSpotShape` | `Primary`, `Secondary` (`TireFlatSpotLobe`) | deux creux au plus par roue ; lobe vide = `default` |
| `TireFlatSpotShapeSet` | `FrontLeft`, `FrontRight`, `RearLeft`, `RearRight` | publié dans `VehicleRenderSnapshot.TireFlatSpotShapes` (+ `HasTireFlatSpotShapes`) puis `VehiclePresentation.TireFlatSpotShapes`, sans interpolation (dernier échantillon) |

Extraction dans `TireFlatSpotState`, seulement quand le profil d'une roue est renormalisé (`_dirty`). Le résultat est mis en cache, et `Readout` ne fait que le copier :
1. `Primary` : case la plus profonde ; étendue = cases contiguës (cycliques) ≥ moitié de sa profondeur ; `CenterRad` = barycentre pondéré par la profondeur sur l'étendue (en tenant compte du passage par 2π) ; `HalfWidthRad` = moitié de l'étendue, au moins une demi-case (π/64) ; `DepthMeters` = `DepthMeters(wheel)`.
2. `Secondary` : case la plus profonde hors de l'étendue de `Primary` élargie d'une case, retenue si sa profondeur est ≥ 25 % de celle de `Primary` ; même construction.
3. Lobe vide sous 0,01 mm.

## Profil dessiné (prompt 03)

Pour un sommet de la bande à l'angle `β` du contact (vers l'arrière, comme `contrat-phase.md`), et un lobe d'angle `λ = wrap_π(CenterRad − φc)` :

```
Δ       = wrap_π(β − λ)
retrait = flatSpotGain · DepthMeters · exp(−ln 2 · (Δ / HalfWidthRad)²)   si |Δ| < 2,5 · HalfWidthRad, sinon 0
```

Le retrait est radial, vers l'axe, sur la bande seulement (même pondération latérale que l'écrasement existant). Il s'ajoute à la déformation actuelle et reste borné par `maxDeflectionFraction`. Marque de surface : `m = flatSpotMarking · clamp(retrait / (flatSpotGain · 0,3 mm), 0, 1)`. L'albédo est éclairci et la rugosité baissée en proportion de `m` (bande glacée).

Le calcul de `λ` (CPU) est dans `TireDeformationVisualizer` (sans Godot). Le shader reçoit deux `instance uniform vec4` (`tire_flat_a`, `tire_flat_b` : λ, demi-largeur, retrait en unités locales, marque max), soit 9 sur 16 au total. `Displace` (jumeau CPU) applique le même retrait. `TireHudProfile` passe des lobes vides, donc le HUD est inchangé.

## Manifeste (`visual.tireDeformation`)

| Champ | Plage | Défaut (constante `Default*` unique) |
|---|---|---|
| `flatSpotGain` | 1 à 20 | 1 (profondeur physique) |
| `flatSpotMarking` | 0 à 1 | 0,35 |

Ces deux champs passent par `vehicle.schema.json`, `tools/validate_vehicle_schema.py`, le chargeur et `src/RacingGame.Client/vehicles/README.md`. Si la déformation est désactivée, le plat n'est pas dessiné.
