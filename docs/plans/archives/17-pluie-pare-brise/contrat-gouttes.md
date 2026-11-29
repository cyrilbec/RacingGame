# Contrat — glissement des gouttes

Lu par les prompts 01 et 03. Un prompt peut ajouter, pas renommer. Fichier : `src/RacingGame.Physics/Presentation/WindscreenWater.cs`.

## Specs ajoutées à `WindscreenWaterSpecs` (init, défauts)

| Propriété | Défaut | Rôle |
|---|---|---|
| `InclinationRad` | 0,5 | angle θ de la vitre au-dessus de l'horizontale (bornée à [0,05 ; π/2 − 0,05], non finie → 0,5) |
| `PinningMps2` | 3 | accélération qui décroche une grosse goutte (r ≈ 2 mm) |
| `MobilitySeconds` | 0,05 | vitesse par m/s² au-delà de l'accrochage |
| `MaxDropSpeedMps` | 2 | vitesse maximale d'une goutte |

Constantes privées : `GravityMps2` = 9,80665 ; `SmallDropScale` = 0,4 ; `DropLagSeconds` = 0,12 ; `MaxApparentGravityMps2` = 60 ; `RenewBaseHz` = 0,02 ; `RenewPerMmPerSecond` = 20 ; `WrapPeriod` = 1000.

## API

- Nouvelle surcharge : `Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps, in Vector3 specificForceBodyMps2, ReadOnlySpan<float> bladeAnglesRad, float sweepMinRad, float sweepMaxRad, float sprayKgPerM2PerS)`. Elle porte tout le code actuel, puis le glissement.
- L'ancienne `Step(...)` (sans force spécifique) délègue avec `(0, 0, 9,80665)`.
- Lectures : `Vector2 DropVelocityGlass`, `SmallDropVelocityGlass`, `DropOffsetGlass`, `SmallDropOffsetGlass` (m/s et m, repère vitre : X droite, Y montée), `float RenewPhase`.
- `FlowDirectionGlass` = vitesse des grosses gouttes normée si |v| > 1e-3, sinon la dernière valeur (départ (0, −1)).
- `Reset` remet vitesses, déplacements et phase à zéro.

## Lois (à chaque pas, après le code actuel)

Axes de la vitre dans la caisse (ISO : X avant, Y gauche, Z haut) : `right` = (0, −1, 0), `up` = (−cos θ, 0, sin θ).
Calculer une fois dans le constructeur : `k` = (g·sin θ + Pinning) / (max(BlowOffSpeedMps, 1)·cos θ)², pour que les grosses gouttes montent exactement à `BlowOffSpeedMps` face au vent.

1. `load` = −force spécifique (non finie → (0, 0, −g)), longueur bornée à 60. `gravity` = (load·right, load·up).
2. `air` non fini → 0. `shear` = (air·right, air·up) ; `aero` = k·|shear|·shear.
3. Vitesse limite `Terminal(drive, pin, mob)` : si |drive| ≤ pin, alors 0 ; sinon drive/|drive| × min((|drive| − pin)·mob, MaxDropSpeedMps).
   - Grosses : `Terminal(gravity + aero, P, M)`.
   - Petites : `Terminal(gravity + aero/0,4, P/0,16, M·0,16)`.
4. Vitesse : v += (cible − v)·(1 − exp(−dt/0,12)). Déplacement : offset += v·dt, ramené dans [0, 1000) par x − 1000·floor(x/1000).
5. `RenewPhase` += dt·(0,02 + 20·reçu/dt), où reçu est l'eau (mm) déjà calculée pour ce pas (variable `received`) ; ramenée de même.

Ordres de grandeur attendus avec les défauts :
- à l'arrêt, grosses ≈ 0,085 m/s vers le bas, petites immobiles ;
- freinage à 1 g, grosses ≈ 0,5 m/s vers le bas ;
- 50 m/s face au vent, grosses ≈ 1,1 m/s vers le haut, petites en mouvement.
