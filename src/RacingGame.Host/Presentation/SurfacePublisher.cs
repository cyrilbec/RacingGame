using RacingGame.Host.Features;
namespace RacingGame.Host;

/// <summary>
/// Plan 68 : état de surface du véhicule joueur (saleté, mouillé, rayure, lueur des disques) et paramètres du pas du film d'eau,
/// transcrits de <c>VehicleSurfaceState</c> et <c>WaterFilm.Step</c> du client Godot. Aucune allocation.
/// </summary>
internal sealed class SurfacePublisher : IHostFeature, IResettableFeature
{
    public string Name => "surface";

    private const float CrushForFullScratch = 0.05f;
    private const float AccelTimeConstantSeconds = 0.08f;
    private const float FrontSpeedThresholdMps = 15f;
    private const float RainGain = 0.25f, FlowGain = 0.6f, MergeGain = 0.15f;

    private SurfaceLevels _levels;
    private float _bugs, _rubber;
    private float _prevSpeed = float.NaN;
    private float _accelX, _accelY;
    private bool _cleared;

    public void Reset()
    {
        _levels = default;
        _bugs = _rubber = 0f;
        _prevSpeed = float.NaN;
        _accelX = _accelY = 0f;
        _cleared = false;
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        float dt = context.DeltaSeconds;
        float signedSpeed = view.Dynamics.SpeedMps;
        if (!float.IsFinite(signedSpeed)) signedSpeed = 0f;
        float speed = MathF.Abs(signedSpeed);
        float rain = Math.Clamp(view.Weather.Rain01, 0f, 1f);

        Integrate(in view, speed, signedSpeed, rain, dt);

        if (dt > 0f)
        {
            float raw = float.IsNaN(_prevSpeed) ? 0f : (signedSpeed - _prevSpeed) / dt;
            float blend = 1f - MathF.Exp(-dt / AccelTimeConstantSeconds);
            _accelY += (raw - _accelY) * blend;
            // Latéral (droite positif) : force spécifique de la caisse (repère ISO, Y à gauche), 0 tant qu'elle n'est pas valide.
            float lateral = view.Dynamics.Motion.IsValid != 0 && float.IsFinite(view.Dynamics.Motion.SpecificForce.Y) ? -view.Dynamics.Motion.SpecificForce.Y : 0f;
            _accelX += (lateral - _accelX) * blend;
        }
        _prevSpeed = signedSpeed;

        ref VehicleSurfaceView surface = ref view.Surface;
        surface.Spray = _levels.Spray; surface.Front = _levels.Front; surface.Top = _levels.Top; surface.Wet = _levels.Wet;
        surface.Dust = _levels.Dust; surface.Bugs = _bugs; surface.Rubber = _rubber;

        ref readonly DamageWeights10 crush = ref view.Damage.CrushMeters;
        float scratch = MathF.Max(MathF.Max(Scratch(crush[0], crush[1], crush[2]), Scratch(crush[7], crush[5], crush[6])),
            MathF.Max(Scratch(crush[3], crush[1], crush[5]), Scratch(crush[4], crush[2], crush[6])));
        surface.Scratch = scratch;

        surface.WaterFilm = new WaterFilmView
        {
            AccelXMps2 = _accelX, AccelYMps2 = _accelY, Dt = dt, Wet = rain,
            RainGain = RainGain, FlowGain = FlowGain, MergeGain = MergeGain, ClearFilm = _cleared ? 0f : 1f,
        };
        _cleared = true;

        bool known = (view.Tyres.Presence & (1 << 3)) != 0;
        for (int wheel = 0; wheel < 4; wheel++)
            surface.DiscGlow[wheel] = known ? Glow(view.Tyres.BrakeDiscTemperatureC[wheel]) : default;
    }

    private void Integrate(in FrameView view, float speed, float signedSpeed, float rain, float dt)
    {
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
        _levels.Step(speed, rain, offShare, wetTarmac, dt);
        _bugs = IntegrateAbove(_bugs, signedSpeed, dt, 150000f, false);
        _rubber = IntegrateAbove(_rubber, signedSpeed, dt, 300000f, off > 0);
    }

    private static float IntegrateAbove(float level, float speedMps, float dt, float divisor, bool blocked)
    {
        if (blocked || !(speedMps > FrontSpeedThresholdMps) || !float.IsFinite(speedMps)) return level;
        return Math.Clamp(level + (1f - level) * speedMps * dt / divisor, 0f, 1f);
    }

    private static float Scratch(float a, float b, float c) => Math.Clamp(MathF.Max(a, MathF.Max(b, c)) / CrushForFullScratch, 0f, 1f);

    private static float SmoothStep(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Lueur d'un disque : couleur par morceaux (rouge sombre à 450, orange à 750, jaune-blanc à 950), énergie 6 g².</summary>
    private static HudColorF Glow(float temperatureC)
    {
        float g = SmoothStep(450f, 900f, temperatureC);
        if (g <= 0f) return default;
        float r, gr, b;
        if (temperatureC < 750f)
        {
            float t = Math.Clamp((temperatureC - 450f) / 300f, 0f, 1f);
            r = Lerp(0.6f, 1f, t); gr = Lerp(0.05f, 0.35f, t); b = Lerp(0f, 0.05f, t);
        }
        else
        {
            float t = Math.Clamp((temperatureC - 750f) / 200f, 0f, 1f);
            r = 1f; gr = Lerp(0.35f, 0.65f, t); b = Lerp(0.05f, 0.3f, t);
        }
        return new HudColorF { R = r, G = gr, B = b, Energy = 6f * g * g };
    }
}

/// <summary>
/// Niveaux lents de salissure et de mouillé d'un véhicule (gerbe, avant, dessus, poussière, mouillé), transcrits de <c>VehicleSurfaceState</c> :
/// partagés entre le joueur (<see cref="SurfacePublisher"/>) et chaque adversaire (<see cref="OpponentPublisher"/>).
/// </summary>
internal struct SurfaceLevels
{
    public float Spray, Front, Top, Dust, Wet;

    /// <param name="offShare">Part des roues hors bitume (0 à 1).</param>
    public void Step(float speed, float rain, float offShare, bool wetTarmac, float dt)
    {
        float wetTrack = wetTarmac || rain > 0.05f ? 1f : 0f;
        float d = speed * dt;
        Spray = Math.Clamp(Spray + d * (1f / 300000f + offShare / 400f + wetTrack / 40000f), 0f, 1f);
        Front = Math.Clamp(Front + d / 150000f, 0f, 1f);
        Top = Math.Clamp(Top + d * offShare / 2000f - dt * rain / 600f, 0f, 1f);
        Dust = Math.Clamp(Dust + d / 100000f, 0f, 1f);
        float target = Math.Clamp(rain * 1.5f + offShare * wetTrack * 0.5f, 0f, 1f);
        float tau = target > Wet ? 20f : 180f / (1f + speed / 30f);
        Wet = Math.Clamp(Wet + (target - Wet) * (1f - MathF.Exp(-dt / tau)), 0f, 1f);
    }
}
