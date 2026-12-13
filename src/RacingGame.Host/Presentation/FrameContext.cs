using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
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
    /// <summary>Véhicule du joueur à l'instant présenté (interpolé) : état et présentation.</summary>
    public readonly VehicleFrame Player;
    /// <summary>Temps simulé avancé depuis l'image précédente (s), non borné.</summary>
    public readonly float AdvancedSeconds;
    /// <summary>Pose de la caméra de l'image, avant le directeur de rejeu et le mode photo (repère ISO).</summary>
    public readonly CameraPose Camera;
    /// <summary>Temps réel d'image borné à 0,1 s (lissages des formes de pneus et du mouvement de caisse).</summary>
    public readonly float StepSeconds;

    public FrameContext(in PublishedStep previous, in PublishedStep latest, float blend, double deltaSeconds, EngineCoordinates coordinates,
        bool replayActive, float replayTimeScale, ref readonly FrameView built, VehicleFrame player = default, float advancedSeconds = 0f, CameraPose camera = default)
    {
        Previous = previous;
        Latest = latest;
        Blend = blend;
        DeltaSeconds = (float)Math.Clamp(deltaSeconds, 0d, MaxDt);
        Coordinates = coordinates;
        ReplayActive = replayActive;
        ReplayTimeScale = replayTimeScale;
        Built = ref built;
        Player = player;
        AdvancedSeconds = advancedSeconds;
        Camera = camera;
        StepSeconds = (float)Math.Clamp(deltaSeconds, 0d, 0.1d);
    }
}
