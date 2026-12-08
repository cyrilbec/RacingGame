using System.Numerics;

namespace RacingGame.Frontend.Wildlife;

/// <summary>Comportement d'une espèce (<c>kind</c> de <c>wildlife/species.json</c>).</summary>
public enum BirdKind : byte { Ground, Perch, Soar }

/// <summary>Paramètres de forme du modèle (<c>wildlife/&lt;id&gt;/rig.json</c>), mètres et degrés ; zéros tant que le modèle manque.</summary>
public readonly record struct BirdRig(float ShoulderHalfWidthMeters, float ShoulderHeightMeters, float HalfSpanMeters,
    float NeckForwardMeters, float NeckHeightMeters, float HeadPitchDownDeg);

/// <summary>Une ligne de <c>wildlife/species.json</c> ; <c>ClimbMeters</c> est l'altitude de vol d'une espèce <see cref="BirdKind.Soar"/>.</summary>
public sealed record BirdSpecies(string Id, BirdKind Kind, float FlushHorizonSeconds, float FlushRadiusMeters, float NearRadiusMeters,
    float CruiseMps, float ClimbMeters, float StaggerSeconds, float CalmMinSeconds, float CalmMaxSeconds, float FlapHz, float Glide01,
    float RainShelterPercent, float WingspanMeters, float LengthMeters)
{
    /// <summary>Modèle glTF, relatif au dossier de contenu.</summary>
    public string Model => $"wildlife/{Id}/{Id}.glb";
    public BirdRig Rig { get; init; }
}

/// <summary>Point de contact (pieds), repère ISO 8855, mètres ; lacet en radians depuis +X, sens trigonométrique.</summary>
public readonly record struct BirdSpot(Vector3 PositionMeters, float YawRad);

/// <summary>Site d'un groupe : un point par oiseau.</summary>
public sealed record BirdSite(IReadOnlyList<BirdSpot> Spots);

/// <summary><c>Species</c> : indice dans <see cref="BirdWorldDefinition.Species"/> ; <c>Alternate</c> a autant de points que <c>Home</c>.</summary>
public sealed record BirdGroup(string Id, int Species, BirdSite Home, BirdSite? Alternate = null);

/// <summary>Zone de vol plané ; <c>CenterMeters.Z</c> est le sol sous le centre.</summary>
public sealed record SoarArea(int Species, Vector3 CenterMeters, float RadiusMeters, int Count);

/// <summary>Oiseaux d'une spéciale : <c>Species</c> ne porte que les espèces que la spéciale utilise, dans l'ordre du registre.</summary>
public sealed record BirdWorldDefinition(IReadOnlyList<BirdSpecies> Species, IReadOnlyList<BirdGroup> Groups, IReadOnlyList<SoarArea> Soar, int Seed);
