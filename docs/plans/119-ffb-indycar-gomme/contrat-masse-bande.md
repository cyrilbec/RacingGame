# Contrat — masse de bande (option C′)

Lu par les prompts 03, 04 et 05. SI, doubles dans le calcul. Conventions des axes et des signes : celles de `TangentDynamics.Step` actuel (glissement positif ⇒ déflexion positive).

## Types (`src/RacingGame.Physics/Simulation/TangentDynamics.cs`)

- `CarcassState` : ajouter `public double Vx, Vy;` (vitesse de ceinture, m/s).
- `internal readonly record struct BeltDynamics(double MassKg, double DampingX, double DampingY);`
- Nouvelle surcharge, mêmes paramètres que la surcharge complète actuelle plus `in BeltDynamics belt` après `in CarcassStiffness k` :
  `Step(ref CarcassState state, in CarcassStiffness k, in BeltDynamics belt, double slipSpeedX, double slipSpeedY, double rollingSpeed, double fz, double muX, double muY, double slidingFraction, double longitudinalSlidingFraction, double slideSpeed, double velocityScale, double vn, double dt, out double saturation)`.
- `belt.MassKg <= 0` : appelle la surcharge actuelle sans rien changer (sortie identique au bit), `Vx = Vy = 0`.

## Algorithme (`MassKg = m > 0`), par pas

1. `kvx = k.Cx / (rollingSpeed + vn)`, `kvy = k.Cy / (rollingSpeed + vn)`.
2. Effort linéaire de la bande relatif à la ceinture : `tx = kvx (slipSpeedX − Vx)`, `ty = kvy (slipSpeedY − Vy)` ; `nx = tx / (3 muX fz)`, `ny = ty / (3 muY fz)`, `u = √(nx² + ny²)` ; `fz ≤ 0` ⇒ `u = 0` et bande sans effort.
3. Par axe, coefficients figés sur le pas, équation `m Ë + b Ė + kc E = f` (`kc` = `k.CarcassX` ou `k.CarcassY`, `c` = `belt.DampingX` ou `belt.DampingY`) :
   - adhérence (`0 < u < 1`, ou `u = 0` avec `fz > 0`) : `γ = BrushCurve(u) / (3u)` (`γ = 1` si `u = 0`), `b = γ kv + c`, `f = γ kv slipSpeed` ;
   - glissement (`u ≥ 1`) : effort de bande `F` de la branche glissante actuelle (`kinetic` inchangé, mais `slideSpeed` remplacé par `√((slipSpeedX − Vx)² + (slipSpeedY − Vy)²)`), `b = c`, `f = F` de l'axe ;
   - `fz ≤ 0` : `b = c`, `f = 0`.
4. Pas exact du second ordre (`x0 = E − f/kc`, `disc = b² − 4 m kc`, `ε = 1e-9`) :
   - `disc > ε b²` : `q = −(b + √disc)/2`, `r2 = q/m`, `r1 = kc/q`, `A = (r2 x0 − V)/(r2 − r1)`, `B = (V − r1 x0)/(r2 − r1)` ; `E' = f/kc + A e^{r1 dt} + B e^{r2 dt}`, `V' = A r1 e^{r1 dt} + B r2 e^{r2 dt}` ;
   - `disc < −ε b²` : `α = −b/(2m)`, `ω = √(−disc)/(2m)`, `C = (V − α x0)/ω` ; `E' = f/kc + e^{α dt}(x0 cos ωdt + C sin ωdt)`, `V' = e^{α dt}(V cos ωdt + (α C − ω x0) sin ωdt)` ;
   - sinon : `r = −b/(2m)` ; `E' = f/kc + (x0 + (V − r x0) dt) e^{r dt}`, `V' = e^{r dt}(V + r (V − r x0) dt)`.
5. `|E'| > BrushTireDeformation.MaxCarcassDeflectionMeters` : borner `E'`, `V' = 0` sur cet axe.
6. Sortie : `Fx = kcx Ex' + cx Vx'`, `Fy = kcy Ey' + cy Vy'` ; `saturation = min(u, 1)`.

Régime établi (`V = 0`, `E = f/kc`) : effort `γ kv s`, identique au modèle sans masse.

## Câblage (prompt 04)

- `PhysicsModelAxleSpecs.BeltMassKg` (`float`, 0 par défaut) ; `PhysicsModelState.CarcassVelocityMetersPerSecond` (`float[8]`, même rangement que `CarcassDeflectionMeters`), remis à zéro, écrit et relu avec lui.
- `VehicleSimulator.StepTangent` : `τr = RadialDampingNsPerM / RadialStiffnessNPerM`, `belt = new(BeltMassKg, CarcassLongitudinalStiffnessNPerM × τr, CarcassLateralStiffnessNPerM × τr)`. Branche de relâchement (`TangentDynamics.ReleaseDeflection`) inchangée, avec `V = 0`.
- **Source unique du radial (prompt 05).** `τr` doit être celui de la dynamique verticale, qui lit `physics.suspension.<essieu>.unsprungWheel` (`tireRateNPerMeter`, `tireDampingNsPerMeter`) et non `physicsModel`. Le chargeur refuse un manifeste dont `physicsModel.<essieu>.radialStiffnessNPerM` ou `radialDampingNsPerM` diffère de la valeur `unsprungWheel` du même essieu (écart relatif > 1e-6), avec les deux chemins JSON dans le message.
- **Écart connu à arbitrer (prompt 05).** 992 Cup : `radialDampingNsPerM` 1 300 (avant) et 1 400 (arrière) contre `tireDampingNsPerMeter` 600 sur les deux essieux. Choisir une valeur sourcée par essieu et l'écrire dans les deux blocs ; sans source, garder 600 (valeur lue aujourd'hui par le solveur), marquée « estimation ». Les trois autres voitures sont déjà égales.

## Manifeste (prompt 05)

`physicsModel.front|rear.beltMassKg` : facultatif, bornes 0,5 à 30 kg ; absent = 0 (modèle sans masse).

## Cas de référence (scénarios du prompt 03)

| Id | Entrées | Attendu |
| --- | --- | --- |
| B1 | Grille de B6 avec `m = 0` | sorties et état identiques au bit à la surcharge actuelle |
| B2 | `fz = 0`, `kc = 300 000`, `c = 1 200`, `m = 7`, `E0 = 1 mm`, `V0 = 0`, dt 2,5 / 1 / 0,5 ms | fréquence propre 29,99 Hz à ±1 %, décrément logarithmique 2,858 à ±2 % |
| B3 | `fz = 5 000`, `μ = 1,6`, `Cx = Cy = 80 000`, `rollingSpeed = 30`, `vn = 0,1`, `slipSpeedY = 0,6`, 0,5 s | effort `Fy` = surcharge sans masse à 1e-6 près (relatif) |
| B4 | B3, puis `fz` 5 000 → 5 500 N à 0,5 s | `Fy − moyenne` sur 0,1 s : au plus 1 passage à zéro (amorti) |
| B5 | B4 avec `slipSpeedY = 13,5` (`u` ≈ 1,5), `slidingFraction = 0,7`, `velocityScale = 4` | au moins 2 passages à zéro, fréquence 20 à 40 Hz |
| B6 | `rollingSpeed` ∈ {0 ; 0,5 ; 5 ; 30 ; 90}, `fz` ∈ {0 ; 500 ; 8 000}, dt ∈ {2,5 ; 1 ; 0,5 ; 0,25} ms, 2 s, `slipSpeedY = 8 sin(2π·3t) + 2 sin(2π·47t)`, `slipSpeedX = 2 sin(2π·5t)`, B3 sinon | sorties finies, `|E| ≤ 0,05 m` |
