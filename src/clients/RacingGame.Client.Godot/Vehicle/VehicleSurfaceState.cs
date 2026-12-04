using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Dirt, wetness, brake dust, scratches and glowing discs of the player's car (plan 36, contrat-etat-surface.md): integrates the
/// frame data over time and feeds <see cref="VehicleSurfaceMaterials"/>. Nothing is allocated while presenting.
/// </summary>
internal sealed class VehicleSurfaceState(VehicleSurfaceMaterials materials, WaterFilm? film) : IVehicleVisualExtension
{
    private const float CrushForFullScratch = 0.05f;
    private const float AccelTimeConstantSeconds = 0.08f;
    private readonly VehicleSurfaceMaterials _materials = materials;
    private readonly WaterFilm? _film = film;
    private float _spray, _front, _top, _dust, _wet, _bugs, _rubber;
    private Vector4 _scratch;
    private bool _frozen;
    private float _prevSpeed = float.NaN;
    private Vector2 _accel;

    /// <summary>Verification: freezes a state (<c>sale</c>, <c>pluie</c>, <c>degats</c>, <c>propre</c>); anything else resumes the integration.</summary>
    internal void Freeze(string state)
    {
        _frozen = true;
        Clear();
        switch (state)
        {
            case "sale": _spray = 0.8f; _front = 0.6f; _top = 0.5f; _dust = 0.7f; _bugs = 0.6f; _rubber = 0.4f; break;
            case "pluie": _wet = 1f; break;
            case "degats": _scratch = new Vector4(0.8f, 0f, 0.6f, 0f); break;
            case "propre": break;
            default: _frozen = false; break;
        }
        Push(0f);
    }

    private void Clear()
    {
        _spray = _front = _top = _dust = _wet = _bugs = _rubber = 0f;
        _scratch = Vector4.Zero;
    }

    public void Reset()
    {
        _film?.Reset();
        _prevSpeed = float.NaN;
        _accel = Vector2.Zero;
        if (_frozen) return;
        Clear();
        Push(0f);
        for (int wheel = 0; wheel < 4; wheel++) _materials.SetDiscGlow(wheel, Vector4.Zero);
    }

    public void Present(in VehiclePresentContext context)
    {
        ref readonly FrameView view = ref context.View;
        float speed = MathF.Abs(view.Dynamics.SpeedMps);
        if (!float.IsFinite(speed)) speed = 0f;
        if (!_frozen) Integrate(in view, speed, context.DeltaSeconds);
        float signedSpeed = view.Dynamics.SpeedMps;
        if (!float.IsFinite(signedSpeed)) signedSpeed = 0f;
        Vector2 accel = AccelFromSpeed(signedSpeed, _prevSpeed, context.DeltaSeconds);
        _prevSpeed = signedSpeed;
        _film?.Step(context.DeltaSeconds, accel, Math.Clamp(view.Weather.Rain01, 0f, 1f));
        Push(speed);
        UpdateDiscs(in view.Tyres);
    }

    /// <summary>
    /// Smoothed acceleration of the car (x lateral, y longitudinal forward). Longitudinal: (speed - prevSpeed) / dt, low-passed with a
    /// 0.08 s time constant. Lateral stays 0 while the client frame has no yaw signal. NaN <paramref name="prevSpeedMps"/> (first frame): raw 0.
    /// </summary>
    internal Vector2 AccelFromSpeed(float speedMps, float prevSpeedMps, double dt)
    {
        if (dt > 0.0)
        {
            float raw = float.IsNaN(prevSpeedMps) ? 0f : (float)((speedMps - prevSpeedMps) / dt);
            _accel.Y += (raw - _accel.Y) * (1f - MathF.Exp((float)(-dt) / AccelTimeConstantSeconds));
        }
        return _accel;
    }

    private void Integrate(in FrameView view, float speed, float dt)
    {
        float rain = Math.Clamp(view.Weather.Rain01, 0f, 1f);
        int valid = 0, off = 0;
        bool wetTarmac = false;
        if ((view.Tyres.Presence & (1 << 7)) != 0)
            for (int i = 0; i < 4; i++)
            {
                valid++;
                switch ((HostSurfaceKind)view.Tyres.Emissions[i].Surface)
                {
                    case HostSurfaceKind.Grass or HostSurfaceKind.Gravel or HostSurfaceKind.Sand or HostSurfaceKind.Dirt: off++; break;
                    case HostSurfaceKind.TarmacWet: wetTarmac = true; break;
                }
            }
        float offShare = valid == 0 ? 0f : (float)off / valid;
        float wetTrack = wetTarmac || rain > 0.05f ? 1f : 0f;

        float d = speed * dt;
        _spray = Math.Clamp(_spray + d * (1f / 300000f + offShare / 400f + wetTrack / 40000f), 0f, 1f);
        _front = Math.Clamp(_front + d / 150000f, 0f, 1f);
        _top = Math.Clamp(_top + d * offShare / 2000f - dt * rain / 600f, 0f, 1f);
        _dust = Math.Clamp(_dust + d / 100000f, 0f, 1f);
        float signedSpeed = view.Dynamics.SpeedMps;
        _bugs = IntegrateBugs(_bugs, signedSpeed, dt);
        _rubber = IntegrateRubberSpecks(_rubber, signedSpeed, dt, off > 0);

        float target = Math.Clamp(rain * 1.5f + offShare * wetTrack * 0.5f, 0f, 1f);
        float tau = target > _wet ? 20f : 180f / (1f + speed / 30f);
        _wet = Math.Clamp(_wet + (target - _wet) * (1f - MathF.Exp(-dt / tau)), 0f, 1f);

        // Crush to scratch direction (front, rear, left, right). Zones: Front -> front; FrontLeft -> front + left; FrontRight -> front + right;
        // Left -> left; Right -> right; RearLeft -> rear + left; RearRight -> rear + right; Rear -> rear; Floor and Roof -> none.
        ref readonly DamageWeights10 crush = ref view.Damage.CrushMeters;
        float front = Scratch(crush[(int)DamageZoneIndex.Front], crush[(int)DamageZoneIndex.FrontLeft], crush[(int)DamageZoneIndex.FrontRight]);
        float rear = Scratch(crush[(int)DamageZoneIndex.Rear], crush[(int)DamageZoneIndex.RearLeft], crush[(int)DamageZoneIndex.RearRight]);
        float left = Scratch(crush[(int)DamageZoneIndex.Left], crush[(int)DamageZoneIndex.FrontLeft], crush[(int)DamageZoneIndex.RearLeft]);
        float right = Scratch(crush[(int)DamageZoneIndex.Right], crush[(int)DamageZoneIndex.FrontRight], crush[(int)DamageZoneIndex.RearRight]);
        _scratch = new Vector4(front, rear, left, right);
    }

    private const float FrontSpeedThresholdMps = 15f;

    /// <summary>Bugs on front-facing surfaces (plan 42, contrat-salissures-avant.md): level += (1 - level) * v * dt / 150 000 above 15 m/s.</summary>
    internal static float IntegrateBugs(float level, float speedMps, float dt)
    {
        if (!(speedMps > FrontSpeedThresholdMps) || !float.IsFinite(speedMps)) return level;
        return Math.Clamp(level + (1f - level) * speedMps * dt / 150000f, 0f, 1f);
    }

    /// <summary>Rubber specks (plan 42): level += (1 - level) * v * dt / 300 000 above 15 m/s with no wheel off the track (<paramref name="anyWheelOff"/>).</summary>
    internal static float IntegrateRubberSpecks(float level, float speedMps, float dt, bool anyWheelOff)
    {
        if (anyWheelOff || !(speedMps > FrontSpeedThresholdMps) || !float.IsFinite(speedMps)) return level;
        return Math.Clamp(level + (1f - level) * speedMps * dt / 300000f, 0f, 1f);
    }

    /// <summary>Order of <c>DamageZone</c> (simulation), the index of <c>DamageView.CrushMeters</c>.</summary>
    private enum DamageZoneIndex { Front, FrontLeft, FrontRight, Left, Right, RearLeft, RearRight, Rear, Floor, Roof }

    private static float Scratch(float a, float b, float c) => Math.Clamp(MathF.Max(a, MathF.Max(b, c)) / CrushForFullScratch, 0f, 1f);

    private void Push(float speed) => _materials.ApplySurfaceState(_spray, _front, _top, _wet, _dust, _scratch, speed, _film?.Texture, _bugs, _rubber);

    private void UpdateDiscs(in TyresView tyres)
    {
        bool known = (tyres.Presence & (1 << 3)) != 0;
        for (int wheel = 0; wheel < 4; wheel++)
            _materials.SetDiscGlow(wheel, known ? Glow(tyres.BrakeDiscTemperatureC[wheel]) : Vector4.Zero);
    }

    /// <summary>Glow of a disc: colour by pieces (dark red at 450, orange at 750, yellow-white at 950), energy 6 g^2.</summary>
    private static Vector4 Glow(float temperatureC)
    {
        float g = Mathf.SmoothStep(450f, 900f, temperatureC);
        if (g <= 0f) return Vector4.Zero;
        Vector3 color = temperatureC < 750f
            ? new Vector3(0.6f, 0.05f, 0f).Lerp(new Vector3(1f, 0.35f, 0.05f), Math.Clamp((temperatureC - 450f) / 300f, 0f, 1f))
            : new Vector3(1f, 0.35f, 0.05f).Lerp(new Vector3(1f, 0.65f, 0.3f), Math.Clamp((temperatureC - 750f) / 200f, 0f, 1f));
        return new Vector4(color.X, color.Y, color.Z, 6f * g * g);
    }
}
