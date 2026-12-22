using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

public readonly record struct InterpolatedPresentation(VehicleFrame Vehicle, PublishedStep Latest, bool AttemptChanged)
{
    /// <summary>Same value in every field; the generated equality delegates here (inline arrays in the frame and the step).</summary>
    public readonly bool SameAs(in InterpolatedPresentation other) =>
        Vehicle.SameAs(other.Vehicle) && Latest.SameAs(other.Latest) && AttemptChanged == other.AttemptChanged;

    public readonly bool Equals(InterpolatedPresentation other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(Vehicle, Latest, AttemptChanged);
}

/// <summary>Samples vehicle frames on a presentation clock while retaining the latest authoritative step.</summary>
public sealed class VehiclePresentationInterpolator
{
    private readonly SimulationRate _rate;
    public VehiclePresentationInterpolator(SimulationRate rate = default) =>
        _rate = rate.FrequencyHz == 0 ? new(SimulationRate.ReferenceFrequencyHz) : rate;
    private PublishedStep _previous;
    private PublishedStep _current;
    private double _renderClock;
    private float _blend = 1f;
    private double _extrapolationBlockedUntil;
    private float _extrapolatedSeconds;

    /// <summary>Plus longue extrapolation, en secondes (8 ms) ; elle ne dépasse jamais non plus l'intervalle d'image.</summary>
    public const double MaxExtrapolationSeconds = 0.008;

    /// <summary>Accélération linéaire d'un pas à l'autre, en m/s², au-delà de laquelle (environ 15 g) on voit un choc : l'extrapolation est coupée.</summary>
    public const double ShockAccelerationMps2 = 150d;

    /// <summary>Durée de la coupure de l'extrapolation après un choc ou un reset, en secondes.</summary>
    public const double ExtrapolationCutSeconds = 0.25;

    /// <summary>
    /// Extrapolation courte à vitesse et rotation constantes quand l'horloge de présentation a rattrapé le dernier pas : l'image
    /// montre la voiture jusqu'à <see cref="MaxExtrapolationSeconds"/> (et un intervalle d'image) après ce pas. Désactivée par défaut ;
    /// coupée <see cref="ExtrapolationCutSeconds"/> après un choc ou un reset. Sans effet sur la physique.
    /// </summary>
    public bool ExtrapolationEnabled { get; set; }

    /// <summary>Durée extrapolée de la dernière image échantillonnée, en secondes (0 sans extrapolation).</summary>
    public float ExtrapolatedSeconds => _extrapolatedSeconds;

    /// <summary>Step before the latest one: the lower bound of the interpolation of the last successful <see cref="TrySample"/>.</summary>
    public ref readonly PublishedStep Previous => ref _previous;

    /// <summary>Weight of the latest step (0 = <see cref="Previous"/>, 1 = latest) of the last successful <see cref="TrySample"/>.</summary>
    public float Blend => _blend;

    /// <summary>
    /// Simulated seconds the presentation clock moved during the last successful <see cref="TrySample"/>: 0 while the loop is paused
    /// (the clock waits at the latest step), scaled by the loop's time scale otherwise. Visual integrations (wheel spin) use it.
    /// </summary>
    public double AdvancedSeconds => _advancedSeconds;
    private double _advancedSeconds;

    public bool TrySample(long requestedAttempt, PublishedStep? newest, double delta,
        out InterpolatedPresentation presentation)
    {
        bool attemptChanged = false;
        if (newest is { } step && step.Attempt == requestedAttempt)
        {
            if (step.Attempt > _current.Attempt)
            {
                _previous = _current = step;
                _renderClock = step.SimulationTimeSeconds;
                _extrapolationBlockedUntil = step.SimulationTimeSeconds + ExtrapolationCutSeconds;
                attemptChanged = true;
            }
            else if (step.Attempt == _current.Attempt && step.Tick > _current.Tick)
            {
                _previous = _current;
                _current = step;
                DetectShock();
            }
        }

        if (_current.Attempt == 0 || _current.Attempt != requestedAttempt)
        {
            presentation = default;
            return false;
        }

        double currentTime = _current.SimulationTimeSeconds, before = _renderClock;
        double frame = Math.Clamp(delta, 0, 0.1);
        double ahead = ExtrapolationEnabled && currentTime >= _extrapolationBlockedUntil ? Math.Min(MaxExtrapolationSeconds, frame) : 0d;
        _renderClock = Math.Clamp(_renderClock + frame, currentTime - 2 * _rate.StepSeconds, currentTime + ahead);
        _advancedSeconds = attemptChanged ? 0d : Math.Max(0d, _renderClock - before);
        double previousTime = _previous.SimulationTimeSeconds;
        double span = currentTime - previousTime;
        float blend = span > 0 ? (float)Math.Clamp((_renderClock - previousTime) / span, 0, 1) : 1f;
        _blend = blend;
        VehicleFrame vehicle = Interpolate(_previous.Vehicle, _current.Vehicle, blend);
        float over = (float)Math.Max(0d, _renderClock - currentTime);
        _extrapolatedSeconds = over;
        if (over > 0f) vehicle = Extrapolate(in vehicle, over);
        presentation = new(vehicle, _current, attemptChanged);
        return true;
    }

    /// <summary>Un saut d'accélération linéaire entre les deux derniers pas (choc, saut de réinitialisation) coupe l'extrapolation un moment.</summary>
    private void DetectShock()
    {
        double span = _current.SimulationTimeSeconds - _previous.SimulationTimeSeconds;
        if (span <= 0d) return;
        double acceleration = (_current.Vehicle.State.LinearVelocityMps - _previous.Vehicle.State.LinearVelocityMps).Length() / span;
        if (acceleration > ShockAccelerationMps2)
            _extrapolationBlockedUntil = _current.SimulationTimeSeconds + ExtrapolationCutSeconds;
    }

    /// <summary>Avance la position à vitesse constante et l'orientation à vitesse angulaire constante (repère monde) ; le reste de l'image est inchangé.</summary>
    private static VehicleFrame Extrapolate(in VehicleFrame frame, float seconds)
    {
        VehicleState state = frame.State;
        Quaternion orientation = state.Orientation;
        float rate = state.AngularVelocityRadPerSec.Length();
        if (rate > 1e-6f)
            orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(state.AngularVelocityRadPerSec / rate, rate * seconds) * orientation);
        return frame with { State = state with { PositionMeters = state.PositionMeters + state.LinearVelocityMps * seconds, Orientation = orientation } };
    }

    private static VehicleFrame Interpolate(in VehicleFrame a, in VehicleFrame b, float t)
    {
        VehicleState from = a.State;
        VehicleState to = b.State;
        VehiclePresentation older = a.Presentation;
        VehiclePresentation newer = b.Presentation;
        return new VehicleFrame(
            new VehicleState(
                Vector3.Lerp(from.PositionMeters, to.PositionMeters, t),
                Quaternion.Slerp(from.Orientation, to.Orientation, t),
                Vector3.Lerp(from.LinearVelocityMps, to.LinearVelocityMps, t),
                Vector3.Lerp(from.AngularVelocityRadPerSec, to.AngularVelocityRadPerSec, t),
                float.Lerp(from.EngineRpm, to.EngineRpm, t),
                t < 0.5f ? from.Gear : to.Gear),
            new VehiclePresentation(
                Lerp(older.RoadWheelAngleRad, newer.RoadWheelAngleRad, t),
                newer.BrakeLightOn, newer.BackfireActive,
                Lerp(older.WheelSpeedsRadPerSec, newer.WheelSpeedsRadPerSec, t),
                Lerp(older.CompressionMeters, newer.CompressionMeters, t),
                Lerp(older.SlipRatio, newer.SlipRatio, t),
                Lerp(older.BrakeDiscTemperatureC, newer.BrakeDiscTemperatureC, t),
                Lerp(older.TireTemperatureC, newer.TireTemperatureC, t),
                Lerp(older.TireWear01, newer.TireWear01, t),
                Lerp(older.TirePressureBar, newer.TirePressureBar, t),
                newer.TireCells, newer.HasTireSpatialCells, newer.TireOptimalTemperatureC,
                Lerp(older.TireDeflectionMeters, newer.TireDeflectionMeters, t))
            {
                WheelSteeringAnglesRad = Lerp(older.WheelSteeringAnglesRad, newer.WheelSteeringAnglesRad, t),
                WheelCamberAnglesRad = Lerp(older.WheelCamberAnglesRad, newer.WheelCamberAnglesRad, t),
                ActiveAero = newer.ActiveAero,
                SuspensionHub = older.SuspensionHub is { } hubBefore && newer.SuspensionHub is { } hubAfter
                    ? SuspensionHubSnapshot.Lerp(in hubBefore, in hubAfter, t) : newer.SuspensionHub,
                Dashboard = newer.Dashboard,
                CenterOfMassFromAxleMidpointMeters = older.CenterOfMassFromAxleMidpointMeters != default && newer.CenterOfMassFromAxleMidpointMeters != default
                    ? Vector3.Lerp(older.CenterOfMassFromAxleMidpointMeters, newer.CenterOfMassFromAxleMidpointMeters, t)
                    : newer.CenterOfMassFromAxleMidpointMeters,
                TireDeformations = Lerp(older.TireDeformations, newer.TireDeformations, t),
                TireFlatSpotDepthMm = newer.TireFlatSpotDepthMm,
                TireEmissions = newer.TireEmissions,
                Damage = newer.Damage,
                Powertrain = older.Powertrain is { } powerBefore && newer.Powertrain is { } powerAfter
                    ? PowertrainPresentation.Lerp(in powerBefore, in powerAfter, t) : newer.Powertrain,
                Wipers = older.Wipers is { } before && newer.Wipers is { } after
                    ? RacingGame.Physics.Presentation.WiperPresentation.Lerp(in before, in after, t) : newer.Wipers
            }) { GearChange = t < .5f ? a.GearChange : b.GearChange };
    }

    private static float? Lerp(float? a, float? b, float t) =>
        a.HasValue && b.HasValue ? float.Lerp(a.Value, b.Value, t) : b;

    private static Vector4? Lerp(Vector4? a, Vector4? b, float t) =>
        a.HasValue && b.HasValue ? Vector4.Lerp(a.Value, b.Value, t) : b;

    private static TireDeformationSet? Lerp(TireDeformationSet? a, TireDeformationSet? b, float t) =>
        a.HasValue && b.HasValue ? TireDeformationSet.Lerp(a.Value, b.Value, t) : b;
}
