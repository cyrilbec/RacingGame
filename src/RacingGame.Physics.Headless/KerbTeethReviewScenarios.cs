using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Revue du plan 58 : continuité à 1 ms de déplacement (22 mm), signe de la pente, cap en travers et cap dégénéré.</summary>
internal static class KerbTeethReviewScenarios
{
    private const float Step = .022f;

    public static void Verify()
    {
        float[][] points = [.. Enumerable.Range(0, 11).Select(i => new[] { (float)i, 0f })];
        KerbTeethField field = new([new("revue", .45f, .30f, .008f, 0f, points)]);
        Vector2 along = new(1f, 0f), across = new(0f, 1f);

        // Bord latéral, empreinte 0,10 × 0,12 : couverture linéaire, saut par pas de 22 mm borné.
        foreach (Vector2 heading in new[] { along, across })
        {
            float worst = Sweep(field, from: new(2.1f, -.7f), to: new(2.1f, .7f), heading, .10f, .12f);
            Require(worst < .001f, $"bord latéral, cap {heading} : saut {worst * 1000f:F3} mm par 22 mm (< 1 mm attendu).");
        }
        // Bouts : la hauteur part de 0 et revient à 0 sans marche.
        foreach (float[] range in new float[][] { [-.3f, .6f], [9.4f, 10.3f] })
        {
            float worst = Sweep(field, new(range[0], .05f), new(range[1], .05f), along, .10f, .12f);
            Require(worst < .0015f, $"bout [{range[0]} ; {range[1]}] : saut {worst * 1000f:F3} mm par 22 mm (< 1,5 mm attendu).");
        }
        // Roue au bord (d à ±W) : même continuité des deux côtés (signe de d).
        foreach (float y in new[] { .45f, -.45f })
        {
            float worst = Sweep(field, new(4f, y - .2f), new(4f, y + .2f), along, .10f, .12f);
            Require(worst < .001f, $"bord à y = {y} : saut {worst * 1000f:F3} mm (< 1 mm attendu).");
        }

        // Signe de la pente : dérivée de la hauteur selon s (différence finie), couverture 1.
        for (float s = 2f; s < 2.3f; s += .0173f)
        {
            bool ok = field.TrySample(new(s - .0005f, 0f), along, .10f, .12f, out KerbTeethSample before);
            ok &= field.TrySample(new(s + .0005f, 0f), along, .10f, .12f, out KerbTeethSample after);
            ok &= field.TrySample(new(s, 0f), along, .10f, .12f, out KerbTeethSample middle);
            Require(ok, $"s {s} : échantillon attendu.");
            float finite = (after.HeightMeters - before.HeightMeters) / .001f;
            Require(MathF.Abs(finite - middle.Slope) < 2e-4f, $"s {s} : pente {middle.Slope:F5} pour différence finie {finite:F5}.");
            Require(middle.AlongXY.X > .99f, $"s {s} : direction {middle.AlongXY} attendue vers +X.");
        }

        // Cap en travers, empreinte large : sinc négatif, hauteur toujours dans [0 ; H].
        for (float s = 1f; s < 1.6f; s += .01f)
        {
            Require(field.TrySample(new(s, 0f), across, .05f, .20f, out KerbTeethSample m), "cap en travers : échantillon attendu.");
            Require(m.HeightMeters >= -1e-7f && m.HeightMeters <= .008f + 1e-7f, $"cap en travers s {s} : hauteur {m.HeightMeters} hors de [0 ; H].");
        }
        // Cap nul ou non fini : repli sans NaN.
        foreach (Vector2 heading in new Vector2[] { default, new(1e-9f, 0f) })
        {
            Require(field.TrySample(new(1.65f, 0f), heading, .10f, .12f, out KerbTeethSample m) && float.IsFinite(m.HeightMeters) && float.IsFinite(m.Slope),
                $"cap {heading} : valeurs finies attendues.");
        }
    }

    private static float Sweep(KerbTeethField field, Vector2 from, Vector2 to, Vector2 heading, float a, float w)
    {
        int steps = (int)MathF.Ceiling((to - from).Length() / Step);
        float previous = float.NaN, worst = 0f;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, (float)i / steps);
            float height = field.TrySample(p, heading, a, w, out KerbTeethSample s) ? s.HeightMeters : 0f;
            if (!float.IsNaN(previous)) worst = MathF.Max(worst, MathF.Abs(height - previous));
            previous = height;
        }
        return worst;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"dents : revue, {message}");
    }
}
