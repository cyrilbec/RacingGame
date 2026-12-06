using RacingGame.Frontend;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Entrées communes des publieurs pour une image.</summary>
internal readonly ref struct FrameContext
{
    /// <summary>Plafond de <see cref="DeltaSeconds"/>, comme le film d'eau du client.</summary>
    public const float MaxDt = 1f / 30f;

    public readonly PublishedStep Previous;
    public readonly PublishedStep Latest;
    public readonly float Blend;
    /// <summary>Temps réel d'image, borné à <see cref="MaxDt"/>.</summary>
    public readonly float DeltaSeconds;
    public readonly EngineCoordinates Coordinates;
    public readonly bool ReplayActive;
    public readonly float ReplayTimeScale;
    /// <summary>Vue déjà remplie par <c>FrameViewBuilder.Fill</c> et les publieurs existants.</summary>
    public readonly ref readonly FrameView Built;

    public FrameContext(in PublishedStep previous, in PublishedStep latest, float blend, double deltaSeconds, EngineCoordinates coordinates,
        bool replayActive, float replayTimeScale, ref readonly FrameView built)
    {
        Previous = previous;
        Latest = latest;
        Blend = blend;
        DeltaSeconds = (float)Math.Clamp(deltaSeconds, 0d, MaxDt);
        Coordinates = coordinates;
        ReplayActive = replayActive;
        ReplayTimeScale = replayTimeScale;
        Built = ref built;
    }
}
