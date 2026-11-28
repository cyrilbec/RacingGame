# Contrat — traces de glisse (session)

Lu par les prompts 01, 02, 04, 05.

## Session (`src/RacingGame.Session/`, créés par le prompt 04)

```csharp
namespace RacingGame.Session;

public readonly record struct SkidMarkSample(
    long Attempt, int Wheel,              // FL, FR, RL, RR = 0..3
    Vector3 PositionMeters,               // ISO, point de contact
    Vector3 NormalUp,                     // normale de surface
    Vector2 HeadingXY,                    // direction unitaire du déplacement du contact
    float WidthMeters, float Intensity01,
    bool OnCurb, bool StartsStrip);       // StartsStrip : début d'un nouveau ruban (pas de liaison au précédent)

public sealed class SkidMarkQueue          // un producteur (thread physique), un consommateur (thread principal), sans verrou
{
    public const int DefaultCapacity = 16384;
    public bool TryEnqueue(in SkidMarkSample sample);
    public bool TryDequeue(out SkidMarkSample sample);
}

public sealed record SkidMarkSettings
{
    public float SpacingMeters { get; init; } = 0.05f;
    public float StartWatts { get; init; } = 4_000f;    // puissance de glissement où la trace apparaît
    public float FullWatts { get; init; } = 30_000f;    // puissance où l'intensité vaut 1
    public float FrontWidthMeters { get; init; } = 0.30f;
    public float RearWidthMeters { get; init; } = 0.33f;
}

// Dans PhysicsSession :
public SkidMarkQueue SkidMarks { get; }
public void ConfigureSkidMarks(SkidMarkSettings settings);
```

Puissance de glissement d'une roue (utilisée par le prompt 02 et prompt 04, à factoriser dans `RacingGame.Physics` par le prompt 01 sous `TireSlidingPower.Watts(in WheelTelemetry, float speedMps)` si les données suffisent ; sinon prompt 02 calcule la sienne dans le solveur) : `|Fx|·|κ|·v + |Fy|·|tan α|·v`.
