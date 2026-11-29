# Contrat — FrameView

Lu par les prompts 09, 10, 11. Fichiers : `src/RacingGame.Host/FrameView.cs`, `FrameViewBuilder.cs`, `HostBuffers.cs`.

## Règles

- `FrameView` est un `struct` `[StructLayout(LayoutKind.Sequential, Pack = 4)]` **sans référence managée** : `RuntimeHelpers.IsReferenceOrContainsReferences<FrameView>() == false` (vérifié). Tableaux fixes par `[InlineArray(n)]`. Types : `float`, `int`, `uint`, `byte`, et les structs ci-dessous. Pas de `bool` (utiliser `byte` 0/1), pas d'`enum` à taille implicite.
- Positions, directions et rotations déjà converties par `EngineCoordinates` (contrat repère) ; unités moteur.
- Versionnage : `public const uint Version = 1;` champ `Version` écrit à chaque remplissage. Tout ajout de champ passe à la version suivante, ajouté **en fin** de struct.
- Remplissage sans allocation : `FrameViewBuilder.Fill(...)` écrit dans `ref FrameView`.

## Disposition (ordre figé)

```csharp
public struct EngineTransform { public Vector3 Position; public Quaternion Rotation; }   // 28 o
public struct WheelView { public EngineTransform Hub; public float SpinRadians; public float SteerRadians;
                          public float SuspensionMeters; public float SlipRatio; public float SlipAngleRadians; } // 48 o
public struct FrameView
{
    public uint Version;            // = FrameView.Version
    public uint AttemptId;          // identifiant d'essai publié
    public long Tick;               // tick du pas présenté
    public double SimulatedSeconds;
    public EngineTransform Body;    // caisse interpolée
    public Wheels4 Wheels;          // [InlineArray(4)] WheelView, ordre AvG, AvD, ArG, ArD
    public EngineTransform Camera;  // pose de CameraRig
    public float CameraFovDegrees;
    public float SpeedKph, EngineRpm, SteeringWheelRadians, Throttle01, Brake01, Clutch01;
    public int Gear;                // -1, 0, 1..n
    public float StageSeconds; public float LapDeltaSeconds; public int StageState;  // valeurs de StageStatus
    public float Rain01, Wetness01;
    public uint SkidPointCount;     // éléments valides dans HostBuffers.SkidPoints
    public uint RubberRevision;     // change quand HostBuffers.RubberBytes change
    public uint WaterRevision;      // idem pour WaterBytes
    public DamageView Damage;       // depuis VehiclePresentation.Damage (DamageState, plan 14)
}
public struct DamageView
{
    public DamageZoneValues CrushMeters;   // type de Physics.Contracts, [InlineArray(10)] float, index (int)DamageZone
    public float EngineDamage01, CoolantFraction01, RackOffsetRad;
    public byte BrokenWheelMask;           // bit i = roue i (ordre de Wheels4)
    public byte SplitterDetached, WingDetached, EngineSeized;   // 0/1 (bool de DamageState converti)
    public byte DamageWarning;             // signal damageWarning du tableau de bord (0/1)
}
```

Sans dégâts (`DamageMode.Off` ou `VehicleSpecs.Damage` nul) : `DamageView` est rempli depuis `DamageState.Intact`.

Le prompt 09 relève dans `VehicleFrame`/`VehiclePresentation`/`StageStatus` la source exacte de chaque champ. Un champ sans source (par exemple le glissement absent de la publication) vaut 0 et est signalé dans le compte rendu, sans être ajouté au solveur.

## Données variables

```csharp
public sealed class HostBuffers   // possédée par GameHost, valable jusqu'au Tick suivant
{
    public ReadOnlySpan<SkidPointView> SkidPoints { get; }  // struct SkidPointView : Vector3 Position, Vector3 Normal, float Width, float Intensity01, uint RibbonId (repère moteur)
    public ReadOnlySpan<byte> RubberBytes { get; }          // octets de l'instantané publié, format actuel
    public ReadOnlySpan<byte> WaterBytes { get; }
}
```

Tableaux préalloués à la construction (capacité de `SkidPoints` = celle de la file `SkidMarks`).

## Cas de référence

- `sizeof(EngineTransform) == 28`, `sizeof(WheelView) == 48` (`Unsafe.SizeOf`).
- Une publication où la caisse est en ISO `(10, 2, 0.5)` avec rotation identité, en préréglage Unreal → `Body.Position == (1000, -200, 50)` et `Body.Rotation == (0, 0, 0, 1)`.
