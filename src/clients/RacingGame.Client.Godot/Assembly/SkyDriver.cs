using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Soleil, ciel et exposition à l'heure choisie (<see cref="SkyView"/>, contrat-eclairage-ciel.md). Mode 0 : aucun chemin pris.
/// Les facteurs d'énergie, de teinte et d'éclairement se multiplient à ceux de la météo dans <see cref="WeatherLook.Apply"/>.
/// </summary>
internal sealed class SkyDriver
{
    internal const string SunDirectionParameter = "rg_sun_direction";

    internal static float SunEnergyScale { get; private set; } = 1f;
    internal static Color SunTint { get; private set; } = Colors.White;
    internal static float SkyIlluminanceScale { get; private set; } = 1f;
    /// <summary>Incrémenté à chaque changement des facteurs ci-dessus.</summary>
    internal static int Revision { get; private set; }
    /// <summary>Vrai en mode date et heure.</summary>
    internal static bool DateMode { get; private set; }

    private readonly WeatherLook _look;
    private readonly float _dryMinSensitivity, _dryMaxSensitivity;
    private float _baseExposure, _writtenExposure;
    private SkyView _last;
    private bool _active;

    internal SkyDriver(WeatherLook look)
    {
        _look = look;
        _dryMinSensitivity = look.Attributes?.AutoExposureMinSensitivity ?? 100f;
        _dryMaxSensitivity = look.Attributes?.AutoExposureMaxSensitivity ?? 400f;
        DateMode = false; SunEnergyScale = 1f; SunTint = Colors.White; SkyIlluminanceScale = 1f; Revision++;
    }

    internal void Present(in SkyView sky)
    {
        if (sky.Mode == 0)
        {
            if (_active) Restore();
            return;
        }
        if (_active && Same(in sky, in _last)) return;
        bool entering = !_active;
        _active = true; _last = sky;

        global::Godot.Environment env = _look.Environment;
        // Direction du soleil : ISO -> Godot, axe Z de la base = vers le soleil (la lumière éclaire le long de -Z).
        Vector3 toSun = CoordinateConverter.ToGodotPosition(sky.SunDirection).Normalized();
        Vector3 up = Mathf.Abs(toSun.Y) > 0.999f ? Vector3.Forward : Vector3.Up;
        _look.Sun.Basis = Basis.LookingAt(-toSun, up);
        RenderingServer.GlobalShaderParameterSet(SunDirectionParameter, toSun);

        // Disque et transmittance : couleur = sec ⊙ T / max(T), énergie × max(T) × disque. Énergie jamais nulle pour garder la lumière visible.
        float tMax = Mathf.Max(Mathf.Max(sky.SunTransmittance.X, sky.SunTransmittance.Y), Mathf.Max(sky.SunTransmittance.Z, 1e-6f));
        SunEnergyScale = Mathf.Max(tMax * sky.SunDisc, 1e-4f);
        SunTint = new Color(sky.SunTransmittance.X / tMax, sky.SunTransmittance.Y / tMax, sky.SunTransmittance.Z / tMax);
        SkyIlluminanceScale = sky.SkyIlluminanceRel;
        Revision++;

        // Exposition : × 2^(-offset) ; la base suit les réglages de la spéciale (StageLook) écrits depuis.
        if (entering || !Mathf.IsEqualApprox(env.TonemapExposure, _writtenExposure)) _baseExposure = env.TonemapExposure;
        float gain = Mathf.Pow(2f, -sky.ExposureOffsetEv);
        _writtenExposure = _baseExposure * gain;
        env.TonemapExposure = _writtenExposure;
        if (_look.Attributes is { } attributes)
        {
            attributes.AutoExposureMinSensitivity = _dryMinSensitivity * gain;
            attributes.AutoExposureMaxSensitivity = _dryMaxSensitivity * gain;
        }

        if (entering)
        {
            DateMode = true;
            WorldEnvironmentBuilder.ApplySky(env);
        }
        _look.Reapply();
    }

    private static bool Same(in SkyView a, in SkyView b) => a.SunDirection == b.SunDirection && a.SunDisc == b.SunDisc
        && a.SunTransmittance == b.SunTransmittance && a.SkyIlluminanceRel == b.SkyIlluminanceRel && a.ExposureOffsetEv == b.ExposureOffsetEv;

    private void Restore()
    {
        _active = false; DateMode = false;
        SunEnergyScale = 1f; SunTint = Colors.White; SkyIlluminanceScale = 1f; Revision++;
        RenderingServer.GlobalShaderParameterSet(SunDirectionParameter, Vector3.Zero);
        _look.Environment.TonemapExposure = _baseExposure;
        if (_look.Attributes is { } attributes)
        {
            attributes.AutoExposureMinSensitivity = _dryMinSensitivity;
            attributes.AutoExposureMaxSensitivity = _dryMaxSensitivity;
        }
        WorldEnvironmentBuilder.ApplySky(_look.Environment);
        _look.Reapply();
    }
}
