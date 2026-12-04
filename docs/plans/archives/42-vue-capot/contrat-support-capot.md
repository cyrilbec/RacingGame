# Contrat — dynamique du support de caméra capot

Lu par les prompts 03, 04, 05.

## Repère et signes

Repère caisse ISO 8855 : +X avant, +Y gauche, +Z haut ; m, s, rad. Tangage `pitch` > 0 : la caméra pique du nez (rotation +θ autour de +Y). Roulis `roll` > 0 : côté droit vers le bas (rotation +θ autour de +X). `heave` > 0 : vers le haut.

## Entrées par pas physique (`dt` = pas de la session)

- `r` : point de fixation moins le point de référence de l'état (`VehicleState.PositionMeters`), repère caisse (le même que `CameraFrame.HoodPositionIso`).
- `ω` : vitesse angulaire en repère caisse (`VehicleState.AngularVelocityRadPerSec` ; la ramener en repère caisse par `Inverse(Orientation)` si l'état la donne en monde : le vérifier dans `VehicleState`).
- `α = (ω − ω_prec) / dt` ; `a_cg = Transform(Δv / dt, Inverse(Orientation))` ; au premier pas après `Reset`, `α = 0` et `a_cg = 0`.
- Force spécifique dynamique au point : `f = a_cg + α × r + ω × (ω × r)` (la gravité au repos est déjà absente : ne pas l'ajouter).

## Équations (semi-implicite : vitesse puis position)

```
ωp = 2π·PitchHz ; ωr = 2π·RollHz ; ωh = 2π·HeaveHz ; ζ = Damping ; L = ArmMeters
pitch'' = −f.X / L − α.Y − 2ζ ωp pitch' − ωp² pitch
roll''  = +f.Y / L − α.X − 2ζ ωr roll'  − ωr² roll
heave'' = −f.Z      − 2ζ ωh heave' − ωh² heave
```

Butées : `|pitch|`, `|roll|` ≤ `MaxAngleDegrees` (en rad), `|heave|` ≤ `MaxHeaveMeters` ; à la butée, vitesse de l'axe mise à 0. Entrée non finie : `Reset()`. Aucune allocation dans `Step`.

## API

```csharp
public sealed class HoodMountDynamics(HoodMountSettings settings)
{
    public void Reset();                                      // état, sommes et pas à 0
    public void Step(float dt, Vector3 mountFromReference, Quaternion orientation, Vector3 velocityWorld, Vector3 angularVelocity);
    public HoodMountPresentation Presentation();
}
public readonly record struct HoodMountPresentation(float PitchRad, float RollRad, float HeaveMeters,
    double PitchSum, double RollSum, double HeaveSum, long Steps);   // sommes de toutes les valeurs après chaque pas
```

Session : `PhysicsSession.ConfigureHoodMount(HoodMountSettings, Vector3 mountFromReferenceIso)` ; pas avancé juste après `AdvanceWipers` (~l.356), remis à zéro avec les essuie-glaces (~l.276), publié dans `VehiclePresentation.HoodMount` (`HoodMountPresentation?`, à côté de `Wipers`, `IVehicleSimulation.cs` ~l.51) comme les essuie-glaces (~l.395). Jamais lu par le solveur.

## Moyenne d'image (hôte)

`RacingGame.Host.Presentation.HoodMountSampler.Sample(in HoodMountPresentation? p, long attempt)` → `Vector3 (pitch, roll, heave)` = `(Sum − Sum_prec) / (Steps − Steps_prec)`. Premier appel, changement de tentative ou `Steps` non croissant : valeurs instantanées. `p` nul : zéro.

## Cas de référence (dt = 1 ms, défauts, r = 0, ω = 0 sauf mention)

| Entrée | Attendu | Tolérance |
|---|---|---|
| Freinage constant `a_cg.X = −9,80665` (après 2 s) | `pitch = +6,389e-3` | 1 % |
| `a_cg.Y = +9,80665` (2 s) | `roll = +4,277e-3` (ωr = 138,23) | 1 % |
| `a_cg.Z = +2` (2 s) | `heave = −5,629e-5` | 1 % |
| `α.Y = 10` constant (2 s) | `pitch = −7,818e-4` | 1 % |
| `a_cg.X = 5 sin(2π·5 t)`, amplitude établie | `pitch` amplitude `3,526e-3` | 1 % |
| idem à 18 Hz (résonance) | `2,036e-2` | 3 % |
| `r = (1,5 ; 0 ; 0,3)`, `ω = (0 ; 0 ; 1)` constant | `pitch = +9,772e-4` | 1 % |
| Moyenne d'une sinusoïde à 300 Hz sur 1/60 s (5 périodes) | `|moyenne|` < 1 % de l'amplitude | — |

Noms de scénarios (`Program.cs`) : `Run("support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robustesse", …)` et `Run("support de caméra capot : vibreur d'Imola", …)` ; fragment `RG_ONLY` : `support de caméra capot`.
