# Contrat — préréglages de repère moteur

Lu par les prompts 04, 09. Fichier : `src/RacingGame.Frontend/EngineCoordinates.cs`. Types `System.Numerics` seulement.

## Signatures

```csharp
namespace RacingGame.Frontend;
public enum EngineAxes : byte { Godot = 0, Unreal = 1, Unity = 2 }
public readonly record struct EngineCoordinates(EngineAxes Axes)
{
    public float MetersToEngineUnits { get; }          // Godot 1, Unreal 100, Unity 1
    public Vector3 Position(Vector3 iso);              // position (m ISO → unités moteur)
    public Vector3 Direction(Vector3 iso);             // vecteur sans échelle
    public Quaternion Rotation(Quaternion iso);        // orientation ISO → moteur
    public Vector3 ToIsoPosition(Vector3 engine);      // inverse de Position
}
```

## Formules (ISO 8855 : +X avant, +Y gauche, +Z haut, m)

| Axes | Repère moteur | `Direction(v)` | `Rotation(q)` pour `q = (x, y, z, w)` | Main |
|---|---|---|---|---|
| Godot | +X droite, +Y haut, −Z avant, m | `(-v.Y, v.Z, -v.X)` | calcul actuel de `CoordinateConverter.ToGodotRotation` recopié tel quel (normalisation, `Matrix4x4` `c`, `C⁻¹ R C`, ordre des opérations identique), garde `LengthSquared < 1e-12f → Identity` | droite |
| Unreal | +X avant, +Y droite, +Z haut, cm | `(v.X, -v.Y, v.Z)` | `Quaternion.Normalize(q)` puis `(-x, y, -z, w)` ; même garde | gauche |
| Unity | +X droite, +Y haut, +Z avant, m | `(-v.Y, v.Z, v.X)` | `Quaternion.Normalize(q)` puis `(y, -z, -x, w)` ; même garde | gauche |

`Position(v) = Direction(v) * MetersToEngineUnits`. Pour Godot, ne pas multiplier par 1 (l'égalité au bit est requise) : `Position == Direction`.

## Cas de référence (ε = 1e-6)

- `Position((1, 2, 3))` : Godot `(-2, 3, -1)` ; Unreal `(100, -200, 300)` ; Unity `(-2, 3, 1)`.
- Lacet ISO +90° (`q = (0, 0, 0.70710678, 0.70710678)`) appliqué à l'avant ISO `(1, 0, 0)` donne la gauche ISO `(0, 1, 0)`. Après conversion, `Vector3.Transform(Direction((1,0,0)), Rotation(q))` vaut `Direction((0,1,0))` : Godot `(-1, 0, 0)`, Unreal `(0, -1, 0)`, Unity `(-1, 0, 0)`.
- Même contrôle pour un tangage de +30° (axe Y ISO) et un roulis de −20° (axe X ISO) : `Transform(Direction(a), Rotation(q)) == Direction(Transform(a, q))` pour `a ∈ {(1,0,0), (0,1,0), (0,0,1)}`.
- Godot : pour 64 quaternions pseudo-aléatoires (`new Random(1905)`, composantes dans [−1, 1]), `Rotation` et l'ancien calcul donnent des composantes égales au bit (`BitConverter.SingleToInt32Bits`).
- `ToIsoPosition(Position(v)) == v` à ε près pour les trois axes.

## Client Godot

`CoordinateConverter.ToGodotPosition/ToIsoPosition/ToGodotRotation` délèguent à `new EngineCoordinates(EngineAxes.Godot)` et ne font plus que la conversion de type `System.Numerics` ↔ Godot. `IsoAxesInGodot` reste. La regex `HandSwap` d'`ArchitectureScenarios` accepte aussi `src/RacingGame.Frontend/EngineCoordinates.cs`.
