using RacingGame.Physics;
using System.Globalization;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Rapport « texture FFB » (plan 119, contrat-mesure-texture.md) : allègement, ripage et volant lâché sur le couple de colonne physique,
/// sans assertion (seule une exception ou une valeur non finie échoue). Construit à la fréquence du jeu (1 000 Hz).
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    private static string TextureLine(string key, float value, string unit)
    {
        if (!float.IsFinite(value)) throw new InvalidOperationException($"texture FFB : {key} non fini");
        string line = (string.Create(CultureInfo.InvariantCulture, $"{key} = {value:G5} ") + unit).TrimEnd();
        Console.WriteLine("  " + line);
        return line;
    }

    private static void TextureNa(string key, string reason) => Console.WriteLine($"  {key} = n/a ({reason})");

    public void TextureReport()
    {
        VehicleSpecs pure = PhysicsOnlySpecs(vehicle);

        // Rampe : allègement (R98) et Mz(alpha) de la roue extérieure (MzRatio).
        float vSat = float.NaN;
        try
        {
            List<RampSample> ramp = RampToLimit(pure, 24f, 11.5f, "texture_rampe", launchTimeoutSeconds: 20f);
            int first = ramp.FindIndex(x => x.Utilization >= .985f);
            if (ramp.Count <= Hz || first < 0) throw new InvalidOperationException("l'essieu avant ne sature pas sur la rampe");
            vSat = ramp[first].Speed;
            float fy = ramp.Max(x => x.FrontForce), columnMax = ramp.Max(x => x.Align);
            int peak = Math.Max(0, ramp.FindIndex(x => x.FrontForce >= .98f * fy));
            TextureLine("R98", ramp[peak].Align / columnMax * 100f, "%");
            TextureLine("v_sat", vSat, "m/s");
            float outerFy = ramp.Max(x => x.OuterFy);
            int outerFyIndex = Math.Max(0, ramp.FindIndex(x => x.OuterFy >= .98f * outerFy));
            int mzIndex = 0;
            for (int i = 0; i < ramp.Count; i++) if (ramp[i].OuterMz > ramp[mzIndex].OuterMz) mzIndex = i;
            TextureLine("MzRatio", ramp[mzIndex].OuterAlphaDeg / ramp[outerFyIndex].OuterAlphaDeg, "");
        }
        catch (InvalidOperationException ex)
        {
            TextureNa("R98", ex.Message);
            TextureNa("MzRatio", ex.Message);
        }

        // Ripage : texture haute fréquence du couple physique, avant sous la limite puis en glissement.
        if (float.IsFinite(vSat))
        {
            (float rms, float freq)? under = TextureHighFrequency(pure, .90f * vSat, "texture_sous");
            (float rms, float freq)? slide = TextureHighFrequency(pure, 1.05f * vSat, "texture_ripage");
            if (under is { } u) TextureLine("HF_sous", u.rms, "N·m");
            else TextureNa("HF_sous", "vitesse non tenue");
            if (slide is { } s)
            {
                TextureLine("HF_ripage", s.rms, "N·m");
                TextureLine("f_HF", s.freq, "Hz");
                if (under is { } u2) TextureLine("H", s.rms / MathF.Max(u2.rms, 1e-4f), "");
                else TextureNa("H", "HF_sous absent");
            }
            else
            {
                TextureNa("HF_ripage", "vitesse non tenue");
                TextureNa("f_HF", "HF_ripage absent");
                TextureNa("H", "HF_ripage absent");
            }
        }
        else
        {
            foreach (string key in new[] { "HF_sous", "HF_ripage", "f_HF", "H" }) TextureNa(key, "v_sat absent");
        }

        // Volant lâché, mécanique de direction de la voiture active.
        foreach (float kmh in new[] { 50f, 150f, 243f })
        {
            string key = $"Lache{kmh:F0}";
            try
            {
                (float Early, float Late, float Speed, float Reached) r;
                try { r = Variant(false, specs => ReleasedWheel(specs, kmh)); }
                catch (InvalidOperationException ex) when (ex.Message.Contains("n’est pas atteinte")) { r = Variant(false, specs => ReleasedWheel(specs, kmh, true)); }
                if (r.Reached < kmh - 1f) TextureNa(key, $"vitesse atteinte {r.Reached:F0} km/h");
                else TextureLine(key, r.Late, "rad");
            }
            catch (InvalidOperationException ex) when (!ex.Message.Contains("non fini"))
            {
                TextureNa(key, ex.Message);
            }
        }
    }

    /// <summary>RMS et fréquence dominante de T − PB20(T) sur 3 s, rayon 24 m, vitesse tenue ; null si la vitesse n'est pas tenue.</summary>
    private (float Rms, float Frequency)? TextureHighFrequency(VehicleSpecs specs, float speed, string name)
    {
        Trial trial;
        try
        {
            trial = new(WithoutSyntheticRoughness(specs), new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), name, trace, Dt, Hz);
            trial.Accelerate(11.5f, gear: 1, timeoutSeconds: 20f);
        }
        catch (InvalidOperationException) { return null; }
        System.Numerics.Vector2 center = XY(trial.Frame.State.PositionMeters) + new System.Numerics.Vector2(0f, 24f);
        int ramp = (int)(MathF.Max(0f, speed - 11.5f) / .6f * Hz);
        float k = 1f - MathF.Exp(-2f * MathF.PI * 20f * Dt);
        float low = 0f;
        bool primed = false;
        double sum = 0;
        int count = 0, crossings = 0, measured = 3 * Hz;
        float previous = 0f;
        for (int tick = 0; tick < ramp + Hz + measured; tick++)
        {
            float target = tick < ramp ? 11.5f + tick * Dt * .6f : speed;
            CircleStep(trial, center, 24f, target, 1f);
            float t = trial.Torque;
            if (!float.IsFinite(t)) throw new InvalidOperationException("texture FFB : couple non fini");
            if (!primed) { low = t; primed = true; }
            low += k * (t - low);
            if (tick < ramp + Hz) continue;
            float high = t - low;
            sum += high * high;
            if (count > 0 && high * previous < 0f) crossings++;
            previous = high;
            count++;
        }
        if (MathF.Abs(trial.Speed - speed) > .1f * speed) return null;
        return (MathF.Sqrt((float)(sum / count)), crossings / (2f * 3f));
    }
}
