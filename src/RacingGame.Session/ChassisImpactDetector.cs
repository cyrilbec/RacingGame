using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>One physics step of the chassis impulse telemetry, as the detector reads it.</summary>
public readonly record struct ChassisImpactInput(double TimeSeconds, float DtSeconds, Vector3 ImpulseNewtonSeconds,
    bool SoilContact, Vector3 PositionMeters, Quaternion Orientation, Vector3 VelocityMps, float MassKg, DamageState? Damage);

/// <summary>
/// Turns the per-step chassis impulse into one <see cref="SimulationAudioEventKind.Impact"/> per body shock and a separate
/// continuous scrape state. Reads telemetry only; no allocation, lock or I/O after construction.
/// </summary>
public sealed class ChassisImpactDetector
{
    public const float OnsetForceN = 8_800f, ContactForceN = 200f, RetriggerRatio = 3f, ScrapeForceN = 500f;
    public const double QuietSeconds = .05, WindowSeconds = .03, RefractorySeconds = .10, MeanTauSeconds = .05, ScrapeDelaySeconds = .10;
    public const float ScrapeOnMps = 1f, ScrapeOffMps = .5f, DvRefMps = .3f, DvMaxMps = 15f, HalfLengthMeters = 2.3f, HalfWidthMeters = 1f;
    private const double Epsilon = 1e-9;
    private static readonly double StrengthScale = 1d / Math.Log10(1d + DvMaxMps / DvRefMps);

    private enum Phase : byte { Rest, Contact, Accumulate }

    private Phase _phase;
    private double _mean, _tContact, _tEmitted = double.NegativeInfinity, _tStart, _quietSince = -1;
    private Vector3 _sum, _direction = Vector3.UnitX;
    private bool _scrapeActive;
    private ChassisScrapeState _scrape;

    public ChassisScrapeState Scrape => _scrape;

    /// <summary>True when the next <see cref="Process"/> at <paramref name="timeSeconds"/> closes the accumulation window (the only step that reads the damage state).</summary>
    public bool EmitsAt(double timeSeconds) => _phase == Phase.Accumulate && timeSeconds - _tStart >= WindowSeconds - Epsilon;

    public void Reset()
    {
        _phase = Phase.Rest;
        _mean = 0; _tContact = 0; _tEmitted = double.NegativeInfinity; _tStart = 0; _quietSince = -1;
        _sum = Vector3.Zero; _direction = Vector3.UnitX; _scrapeActive = false; _scrape = default;
    }

    public bool Process(in ChassisImpactInput input, long attempt, long tick, out SimulationAudioEvent impact)
    {
        impact = default;
        double t = input.TimeSeconds;
        double dt = input.DtSeconds;
        Vector3 j = input.ImpulseNewtonSeconds;
        float f = dt > 0 ? j.Length() / (float)dt : 0f;
        if (!float.IsFinite(f)) { f = 0f; j = Vector3.Zero; }
        double meanBefore = _mean;
        bool emitted = false;

        switch (_phase)
        {
            case Phase.Rest:
                if (f >= ContactForceN)
                {
                    _tContact = t; _quietSince = -1;
                    _phase = Phase.Contact;
                    if (f > OnsetForceN) BeginAccumulate(t, j);
                }
                break;
            case Phase.Contact:
                if (f < ContactForceN)
                {
                    if (_quietSince < 0) _quietSince = t;
                    if (t - _quietSince >= QuietSeconds - Epsilon) { _phase = Phase.Rest; _quietSince = -1; }
                }
                else
                {
                    _quietSince = -1;
                    if (f > Math.Max(OnsetForceN, RetriggerRatio * meanBefore) && t - _tEmitted >= RefractorySeconds - Epsilon)
                        BeginAccumulate(t, j);
                }
                break;
            case Phase.Accumulate:
                if (t - _tStart >= WindowSeconds - Epsilon)
                {
                    impact = Emit(in input, attempt, tick);
                    emitted = true;
                    _tEmitted = t;
                    _phase = Phase.Contact;
                    _quietSince = f < ContactForceN ? t : -1;
                }
                else _sum += j;
                break;
        }

        _mean += (f - _mean) * (1d - Math.Exp(-dt / MeanTauSeconds));
        UpdateScrape(in input, j, t);
        return emitted;
    }

    private void BeginAccumulate(double t, Vector3 j)
    {
        _phase = Phase.Accumulate; _tStart = t; _sum = j;
    }

    private SimulationAudioEvent Emit(in ChassisImpactInput input, long attempt, long tick)
    {
        float mass = input.MassKg > 0f && float.IsFinite(input.MassKg) ? input.MassKg : 1f;
        float dv = _sum.Length() / mass;
        float strength = (float)Math.Clamp(Math.Log10(1d + dv / DvRefMps) * StrengthScale, 0d, 1d);
        Vector3 c = TouchedSide(input.Orientation, -_sum);
        DamageZone zone = Classify(c, input.SoilContact);
        if (input.Damage is { } damage)
        {
            float best = 0f;
            for (int z = 0; z < DamageZoneValues.Length; z++)
                if (damage.LastEventEnergyJ[z] > best) { best = damage.LastEventEnergyJ[z]; zone = (DamageZone)z; }
        }
        ImpactCause cause = zone == DamageZone.Floor && input.SoilContact ? ImpactCause.Ground : ImpactCause.Body;
        Vector3 point = ContactPoint(in input, c, zone);
        return new SimulationAudioEvent(attempt, tick, SimulationAudioEventKind.Impact, strength)
        {
            Detail = new ImpactDetail(zone, 255, cause, point, dv)
        };
    }

    private void UpdateScrape(in ChassisImpactInput input, Vector3 j, double t)
    {
        if (_phase == Phase.Rest) { _scrapeActive = false; _scrape = default; return; }
        Vector3 horizontal = new(j.X, j.Y, 0f);
        float length = horizontal.Length();
        if (length > 1e-6f) _direction = horizontal / length;
        Vector3 v = input.VelocityMps;
        float along = Vector3.Dot(v, _direction);
        float slide = (v - along * _direction).Length();
        if (!float.IsFinite(slide)) slide = 0f;
        if (_scrapeActive) { if (slide < ScrapeOffMps) _scrapeActive = false; }
        else if (t - _tContact >= ScrapeDelaySeconds - Epsilon && _mean >= ScrapeForceN && slide >= ScrapeOnMps)
            _scrapeActive = true;
        if (!_scrapeActive) { _scrape = default; return; }
        Vector3 c = TouchedSide(input.Orientation, -_direction);
        DamageZone zone = Classify(c, soil: false);
        _scrape = new ChassisScrapeState(true, slide, (float)_mean, zone, ContactPoint(in input, c, zone));
    }

    /// <summary>Unit direction, in the body frame, of <paramref name="worldDirection"/> (zero gives the nose).</summary>
    private static Vector3 TouchedSide(Quaternion orientation, Vector3 worldDirection)
    {
        Vector3 body = Vector3.Transform(worldDirection, Quaternion.Conjugate(orientation));
        float length = body.Length();
        return length > 1e-9f && float.IsFinite(length) ? body / length : Vector3.UnitX;
    }

    private static DamageZone Classify(Vector3 c, bool soil)
    {
        if (c.Z < -.7f || (soil && c.Z < -.5f)) return DamageZone.Floor;
        if (c.Z > .7f) return DamageZone.Roof;
        float theta = MathF.Atan2(c.Y, c.X) * (180f / MathF.PI);
        float a = MathF.Abs(theta);
        if (a <= 30f) return DamageZone.Front;
        if (a > 150f) return DamageZone.Rear;
        if (theta > 0f) return a <= 60f ? DamageZone.FrontLeft : a <= 120f ? DamageZone.Left : DamageZone.RearLeft;
        return a < 60f ? DamageZone.FrontRight : a < 120f ? DamageZone.Right : DamageZone.RearRight;
    }

    private static Vector3 ContactPoint(in ChassisImpactInput input, Vector3 c, DamageZone zone)
    {
        Vector3 local;
        if (zone == DamageZone.Floor) local = new(0f, 0f, -.3f);
        else if (zone == DamageZone.Roof) local = new(0f, 0f, .6f);
        else
        {
            float planar = MathF.Sqrt(c.X * c.X + c.Y * c.Y);
            float ex = planar > 1e-6f ? c.X / planar : 1f, ey = planar > 1e-6f ? c.Y / planar : 0f;
            float r = 1f / MathF.Sqrt(ex * ex / (HalfLengthMeters * HalfLengthMeters) + ey * ey / (HalfWidthMeters * HalfWidthMeters));
            local = new(r * ex, r * ey, 0f);
        }
        return input.PositionMeters + Vector3.Transform(local, input.Orientation);
    }
}
