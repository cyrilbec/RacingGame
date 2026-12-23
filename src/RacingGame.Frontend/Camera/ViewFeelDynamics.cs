using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>
/// Regard vers le virage et stabilisation de l'horizon de la vue du pilote, sans moteur. Le regard est un angle de lacet lissé, positif vers
/// la gauche (comme <see cref="CameraRig.LookYawRadians"/>), calculé d'après la vitesse de lacet mesurée et celle qu'annonce l'angle de
/// braquage (v · tan(braquage roue) / empattement), regardée <see cref="LookAheadSeconds"/> plus loin sur l'arc : l'angle de la corde est
/// la moitié de cette vitesse multipliée par ce délai. Il s'efface sous quelques m/s et reste borné à <see cref="MaxLookAheadRad"/>. La
/// stabilisation retire de la vue une part du roulis et du tangage de la caisse (par rapport à l'horizontale). Aucune allocation.
/// </summary>
public sealed class ViewFeelDynamics
{
    /// <summary>Angle de regard maximal, en radians (25°).</summary>
    public const float MaxLookAheadRad = 25f * MathF.PI / 180f;
    /// <summary>Horizon regardé, en secondes, sur l'arc parcouru.</summary>
    public const float LookAheadSeconds = 1f;
    /// <summary>Constante de temps du lissage du regard, en secondes.</summary>
    public const float LookSmoothingSeconds = 0.15f;
    /// <summary>Bornes de la part de caisse retirée : roulis 20°, tangage 12°.</summary>
    public const float MaxStabilizedRollRad = 20f * MathF.PI / 180f, MaxStabilizedPitchRad = 12f * MathF.PI / 180f;
    private const float FadeStartMps = 2f, FadeEndMps = 8f, MaxRoadWheelRad = 0.6f;

    /// <summary>Lacet du regard, en radians, positif vers la gauche.</summary>
    public float LookAheadYawRad { get; private set; }
    /// <summary>Roulis à rendre à la vue, en radians, positif vers la gauche (même sens que <c>HeadRollLeftRadians</c>).</summary>
    public float HorizonRollLeftRad { get; private set; }
    /// <summary>Tangage à rendre à la vue, en radians, positif vers le bas (même sens que <c>HeadPitchDownRadians</c>).</summary>
    public float HorizonPitchDownRad { get; private set; }

    public void Reset()
    {
        LookAheadYawRad = 0f;
        HorizonRollLeftRad = 0f;
        HorizonPitchDownRad = 0f;
    }

    /// <param name="yawRateRadPerSec">Vitesse de lacet de la caisse (+Z monde), positive vers la gauche.</param>
    /// <param name="roadWheelAngleRad">Braquage des roues, positif vers la gauche.</param>
    /// <param name="carOrientation">Orientation de la caisse (repère ISO : X avant, Y gauche, Z haut).</param>
    public void Step(float deltaSeconds, float lookAheadPercent, float horizonPercent, float yawRateRadPerSec, float speedMps,
        float roadWheelAngleRad, float wheelbaseMeters, Quaternion carOrientation)
    {
        float dt = float.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0f, 0.1f) : 0f;
        float look = 0f;
        if (lookAheadPercent > 0f && float.IsFinite(yawRateRadPerSec) && float.IsFinite(speedMps) && float.IsFinite(roadWheelAngleRad))
        {
            float speed = MathF.Max(0f, speedMps);
            float fade = Smooth((speed - FadeStartMps) / (FadeEndMps - FadeStartMps));
            float wheelbase = wheelbaseMeters > 0.5f ? wheelbaseMeters : 2.7f;
            float steerYawRate = speed * MathF.Tan(Math.Clamp(roadWheelAngleRad, -MaxRoadWheelRad, MaxRoadWheelRad)) / wheelbase;
            float arc = 0.5f * LookAheadSeconds * 0.5f * (yawRateRadPerSec + steerYawRate);
            look = Math.Clamp(arc * fade, -MaxLookAheadRad, MaxLookAheadRad) * Math.Clamp(lookAheadPercent, 0f, 100f) / 100f;
        }
        LookAheadYawRad += (look - LookAheadYawRad) * (1f - MathF.Exp(-dt / LookSmoothingSeconds));

        float roll = 0f, pitch = 0f;
        if (horizonPercent > 0f && IsFinite(carOrientation))
        {
            Quaternion q = Quaternion.Normalize(carOrientation);
            Vector3 forward = Vector3.Transform(Vector3.UnitX, q), left = Vector3.Transform(Vector3.UnitY, q);
            float share = Math.Clamp(horizonPercent, 0f, 100f) / 100f;
            // Caisse inclinée à droite (côté gauche en haut) : la vue se penche à gauche d'autant ; nez levé : la vue baisse.
            roll = Math.Clamp(MathF.Asin(Math.Clamp(left.Z, -1f, 1f)), -MaxStabilizedRollRad, MaxStabilizedRollRad) * share;
            pitch = Math.Clamp(MathF.Asin(Math.Clamp(forward.Z, -1f, 1f)), -MaxStabilizedPitchRad, MaxStabilizedPitchRad) * share;
        }
        HorizonRollLeftRad = roll;
        HorizonPitchDownRad = pitch;
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static bool IsFinite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);
}
