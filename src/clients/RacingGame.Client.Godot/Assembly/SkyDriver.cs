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
    private const float CloudLightReference = 0.1f;

    internal static float SunEnergyScale { get; private set; } = 1f;
    internal static Color SunTint { get; private set; } = Colors.White;
    internal static float SkyIlluminanceScale { get; private set; } = 1f;
    /// <summary>Énergie de la lune relative à l'énergie sèche du soleil (× MoonIlluminanceRel) ; 0 en mode Actuel ou lune couchée.</summary>
    internal static float MoonEnergyScale { get; private set; }
    internal static Color MoonTint { get; private set; } = Colors.White;
    /// <summary>Direction (Godot) de l'astre dominant, soleil ou lune ; lue par <see cref="CloudField"/>.</summary>
    internal static Vector3 DominantDirection { get; private set; } = Vector3.Up;
    /// <summary>Incrémenté à chaque changement des facteurs ci-dessus.</summary>
    internal static int Revision { get; private set; }
    /// <summary>Vrai en mode date et heure.</summary>
    internal static bool DateMode { get; private set; }

    private readonly WeatherLook _look;
    private readonly float _dryMinSensitivity, _dryMaxSensitivity;
    private readonly DirectionalLight3D _moon;
    private float _baseExposure, _writtenExposure;
    private SkyView _last;
    private bool _active;

    internal SkyDriver(WeatherLook look)
    {
        _look = look;
        _dryMinSensitivity = look.Attributes?.AutoExposureMinSensitivity ?? 100f;
        _dryMaxSensitivity = look.Attributes?.AutoExposureMaxSensitivity ?? 400f;
        DateMode = false; SunEnergyScale = 1f; SunTint = Colors.White; SkyIlluminanceScale = 1f; MoonEnergyScale = 0f; MoonTint = Colors.White; Revision++;
        // Seconde lumière directionnelle « Moon » : énergie et couleur posées par WeatherLook.Apply, ombres seulement soleil couché.
        _moon = new DirectionalLight3D
        {
            Name = "Moon", Visible = false, LightEnergy = 0f, ShadowEnabled = false,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowBlur = 0.8f, LightAngularDistance = 0.5f
        };
        (look.GetParent() ?? look).AddChild(_moon);
        look.Moon = _moon;
    }

    private const float TransitionSeconds = 0.5f, SlowRecaptureSeconds = 30f;
    private float _targetSun = 1f, _targetSky = 1f, _targetMoon, _targetGain = 1f;
    private float _fromSun = 1f, _fromSky = 1f, _fromMoon, _fromGain = 1f, _gain = 1f;
    private float _transition = 1f, _sinceCapture;

    /// <summary>
    /// Applique la vue du ciel. Direction des astres, étoiles et teintes : immédiates (le pas publié suffit à stabiliser les ombres) ;
    /// énergie et exposition : interpolées sur 0,5 s. Retourne vrai quand le ciel et les sondes de reflets doivent être recapturés :
    /// à chaque pas publié si « Ciel en temps réel » (F+21) est actif, toutes les 30 s sinon.
    /// </summary>
    internal bool Present(in SkyView sky, double delta)
    {
        if (sky.Mode == 0)
        {
            if (_active) Restore();
            return false;
        }
        bool stepped = !_active || !Same(in sky, in _last);
        bool realtime = RenderSettingsApply.Value(HostRenderSetting.SkyRealtime) != 0;
        if (stepped) Step(in sky, realtime);

        if (_transition < 1f)
        {
            _transition = Mathf.Min(1f, _transition + (float)delta / TransitionSeconds);
            float k = _transition * _transition * (3f - 2f * _transition);
            SunEnergyScale = Mathf.Lerp(_fromSun, _targetSun, k);
            SkyIlluminanceScale = Mathf.Lerp(_fromSky, _targetSky, k);
            MoonEnergyScale = Mathf.Lerp(_fromMoon, _targetMoon, k);
            _gain = Mathf.Lerp(_fromGain, _targetGain, k);
            ApplyScales();
        }
        return realtime ? stepped : SlowRecapture(delta);
    }

    private bool SlowRecapture(double delta)
    {
        _sinceCapture += (float)delta;
        if (_sinceCapture < SlowRecaptureSeconds) return false;
        _sinceCapture = 0f;
        WorldEnvironmentBuilder.RecaptureSky(_look.Environment);
        return true;
    }

    private void Step(in SkyView sky, bool realtime)
    {
        bool entering = !_active;
        _active = true; _last = sky;
        if (!realtime && entering) _sinceCapture = 0f;

        global::Godot.Environment env = _look.Environment;
        // Direction du soleil : ISO -> Godot, axe Z de la base = vers le soleil (la lumière éclaire le long de -Z).
        Vector3 toSun = CoordinateConverter.ToGodotPosition(sky.SunDirection).Normalized();
        Vector3 up = Mathf.Abs(toSun.Y) > 0.999f ? Vector3.Forward : Vector3.Up;
        _look.Sun.Basis = Basis.LookingAt(-toSun, up);
        RenderingServer.GlobalShaderParameterSet(SunDirectionParameter, toSun);

        // Disque et transmittance : couleur = sec ⊙ T / max(T), énergie × max(T) × disque. Énergie jamais nulle pour garder la lumière visible.
        float tMax = Mathf.Max(Mathf.Max(sky.SunTransmittance.X, sky.SunTransmittance.Y), Mathf.Max(sky.SunTransmittance.Z, 1e-6f));
        _targetSun = Mathf.Max(tMax * sky.SunDisc, 1e-4f);
        SunTint = new Color(sky.SunTransmittance.X / tMax, sky.SunTransmittance.Y / tMax, sky.SunTransmittance.Z / tMax);
        _targetSky = sky.SkyIlluminanceRel;
        PresentNight(in sky, toSun);

        // Exposition : × 2^(-offset) ; la base suit les réglages de la spéciale (StageLook) écrits depuis.
        if (entering || !Mathf.IsEqualApprox(env.TonemapExposure, _writtenExposure)) _baseExposure = env.TonemapExposure;
        _targetGain = Mathf.Pow(2f, -sky.ExposureOffsetEv);

        if (entering)
        {
            // Première vue : aucune interpolation.
            SunEnergyScale = _targetSun; SkyIlluminanceScale = _targetSky; MoonEnergyScale = _targetMoon; _gain = _targetGain;
            _transition = 1f;
            DateMode = true;
            ApplyScales();
            WorldEnvironmentBuilder.ApplySky(env);
            _look.Reapply();
            return;
        }
        _fromSun = SunEnergyScale; _fromSky = SkyIlluminanceScale; _fromMoon = MoonEnergyScale; _fromGain = _gain;
        _transition = 0f;
    }

    /// <summary>Écrit les facteurs affichés (énergies, exposition, part des astres dans les nuages) et relance l'éclairage.</summary>
    private void ApplyScales()
    {
        Revision++;
        global::Godot.Environment env = _look.Environment;
        _writtenExposure = _baseExposure * _gain;
        env.TonemapExposure = _writtenExposure;
        if (_look.Attributes is { } attributes)
        {
            attributes.AutoExposureMinSensitivity = _dryMinSensitivity * _gain;
            attributes.AutoExposureMaxSensitivity = _dryMaxSensitivity * _gain;
        }
        RenderingServer.GlobalShaderParameterSet("rg_night_params", new Vector4(Mathf.Min(1f, SunEnergyScale / CloudLightReference), MoonEnergyScale / CloudLightReference, 0f, 0f));
        _look.Reapply();
    }

    /// <summary>Lune (lumière, ombres, uniformes du ciel), étoiles et part de chaque astre dans l'éclairage des nuages.</summary>
    private void PresentNight(in SkyView sky, Vector3 toSun)
    {
        bool moonUp = sky.MoonDirection.LengthSquared() > 0.5f && sky.MoonDisc > 0f && sky.MoonIlluminanceRel > 0f;
        Vector3 toMoon = moonUp ? CoordinateConverter.ToGodotPosition(sky.MoonDirection).Normalized() : Vector3.Zero;
        _targetMoon = moonUp ? sky.MoonIlluminanceRel : 0f;
        MoonTint = new Color(sky.MoonColor.X, sky.MoonColor.Y, sky.MoonColor.Z);
        DominantDirection = moonUp && _targetMoon > _targetSun && sky.SunDisc < 1f ? toMoon : toSun;
        if (moonUp)
        {
            Vector3 up = Mathf.Abs(toMoon.Y) > 0.999f ? Vector3.Forward : Vector3.Up;
            _moon.Basis = Basis.LookingAt(-toMoon, up);
            _moon.DirectionalShadowMaxDistance = _look.Sun.DirectionalShadowMaxDistance;
        }
        _moon.ShadowEnabled = moonUp && toSun.Y < 0f && _look.Sun.ShadowEnabled;

        // Éclat de surface équivalent pleine lune : l'éclairement relatif contient la loi de phase, pas la surface éclairée.
        float cosPhase = Mathf.Clamp(-toSun.Dot(toMoon), -1f, 1f);
        float phaseDeg = Mathf.RadToDeg(Mathf.Acos(cosPhase));
        float phaseFactor = Mathf.Pow(10f, -0.4f * (0.026f * phaseDeg + 4e-9f * phaseDeg * phaseDeg * phaseDeg * phaseDeg));
        float surface = moonUp ? sky.MoonIlluminanceRel / Mathf.Max(phaseFactor, 1e-3f) : 0f;

        // Équatorial J2000 vers monde : colonnes = images des axes, converties en repère Godot (le ciel lit eq = Mᵀ · direction).
        System.Numerics.Quaternion q = sky.CelestialRotation;
        Vector3 cx = CoordinateConverter.ToGodotPosition(System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, q));
        Vector3 cy = CoordinateConverter.ToGodotPosition(System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, q));
        Vector3 cz = CoordinateConverter.ToGodotPosition(System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, q));

        RenderingServer.GlobalShaderParameterSet("rg_moon_direction", toMoon);
        RenderingServer.GlobalShaderParameterSet("rg_moon_color", new Vector3(sky.MoonColor.X, sky.MoonColor.Y, sky.MoonColor.Z));
        RenderingServer.GlobalShaderParameterSet("rg_moon_params", new Vector4(moonUp ? sky.MoonDisc : 0f, surface, sky.StarVisibility, sky.SkyIlluminanceRel));
        RenderingServer.GlobalShaderParameterSet("rg_cel_x", cx);
        RenderingServer.GlobalShaderParameterSet("rg_cel_y", cy);
        RenderingServer.GlobalShaderParameterSet("rg_cel_z", cz);
    }

    private static bool Same(in SkyView a, in SkyView b) => a.SunDirection == b.SunDirection && a.SunDisc == b.SunDisc
        && a.SunTransmittance == b.SunTransmittance && a.SkyIlluminanceRel == b.SkyIlluminanceRel && a.ExposureOffsetEv == b.ExposureOffsetEv
        && a.MoonDirection == b.MoonDirection && a.MoonDisc == b.MoonDisc && a.MoonIlluminanceRel == b.MoonIlluminanceRel && a.MoonColor == b.MoonColor
        && a.StarVisibility == b.StarVisibility && a.CelestialRotation == b.CelestialRotation;

    private void Restore()
    {
        _active = false; DateMode = false; _transition = 1f; _gain = 1f; _targetSun = 1f; _targetSky = 1f; _targetMoon = 0f; _targetGain = 1f;
        SunEnergyScale = 1f; SunTint = Colors.White; SkyIlluminanceScale = 1f; MoonEnergyScale = 0f; MoonTint = Colors.White; DominantDirection = Vector3.Up; Revision++;
        _moon.ShadowEnabled = false;
        RenderingServer.GlobalShaderParameterSet(SunDirectionParameter, Vector3.Zero);
        RenderingServer.GlobalShaderParameterSet("rg_moon_direction", Vector3.Zero);
        RenderingServer.GlobalShaderParameterSet("rg_moon_color", Vector3.Zero);
        RenderingServer.GlobalShaderParameterSet("rg_moon_params", Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet("rg_night_params", new Vector4(1f, 0f, 0f, 0f));
        RenderingServer.GlobalShaderParameterSet("rg_cel_x", Vector3.Right);
        RenderingServer.GlobalShaderParameterSet("rg_cel_y", Vector3.Up);
        RenderingServer.GlobalShaderParameterSet("rg_cel_z", Vector3.Back);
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
