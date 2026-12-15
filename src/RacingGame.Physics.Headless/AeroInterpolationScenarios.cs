using RacingGame.Physics.Components.Aero;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>Interpolation de la carte aéro et de la polaire de lacet : cubique monotone, pente non nulle aux nœuds.</summary>
internal static class AeroInterpolationScenarios
{
    // Données monotones à pas inégaux : appui et traînée croissants (saturants) en avant, croissants en arrière.
    private static readonly float[] Front = [.03f, .07f, .11f, .15f];
    private static readonly float[] Rear = [.04f, .08f, .12f, .16f];
    private static readonly float[] FrontShape = [1f, 1.6f, 1.9f, 2f];
    private static readonly float[] RearShape = [0f, .1f, .25f, .3f];

    private static AeroMapSpec Map()
    {
        AeroMapCell[][] cells = new AeroMapCell[Front.Length][];
        for (int i = 0; i < Front.Length; i++)
        {
            cells[i] = new AeroMapCell[Rear.Length];
            for (int j = 0; j < Rear.Length; j++)
                cells[i][j] = new(FrontShape[i] + RearShape[j], .5f + .1f * FrontShape[i] + RearShape[j] * .2f, .40f + .02f * i + .03f * j);
        }
        return new AeroMapSpec
        {
            FrontHeightsMeters = Front, RearHeightsMeters = Rear, Cells = cells,
            YawPolar = [new(0f, 1f, 0f), new(10f, .96f, .01f), new(30f, .8f, .03f), new(90f, .5f, .05f), new(180f, .5f, .05f)]
        };
    }

    /// <summary>Pente non nulle à un nœud (Fritsch-Butland), valeurs exactes aux nœuds, rien hors des nœuds voisins, monotonie.</summary>
    public static void Cubic()
    {
        AeroMapSpec map = Map();
        AeroMapInterpolator interpolator = new();
        interpolator.Build(map);
        for (int i = 0; i < Front.Length; i++)
            for (int j = 0; j < Rear.Length; j++)
            {
                AeroMapCell node = interpolator.Sample(map, Front[i], Rear[j]);
                Require(MathF.Abs(node.DownforceCoefficient - map.Cells[i][j].DownforceCoefficient) < 1e-5f &&
                    MathF.Abs(node.FrontBalance - map.Cells[i][j].FrontBalance) < 1e-5f, $"valeur exacte au nœud ({i},{j})");
            }

        // Pente en hauteur avant au nœud 1, hauteur arrière au nœud 2 (milieu de grille) : moyenne harmonique pondérée des sécantes.
        int row = 1, col = 2;
        float h0 = Front[row] - Front[row - 1], h1 = Front[row + 1] - Front[row];
        float s0 = (FrontShape[row] - FrontShape[row - 1]) / h0, s1 = (FrontShape[row + 1] - FrontShape[row]) / h1;
        float w1 = 2f * h1 + h0, w2 = h1 + 2f * h0;
        float expected = (w1 + w2) / (w1 / s0 + w2 / s1);
        const float step = 2e-4f;
        float below = interpolator.Sample(map, Front[row] - step, Rear[col]).DownforceCoefficient;
        float above = interpolator.Sample(map, Front[row] + step, Rear[col]).DownforceCoefficient;
        float left = (interpolator.Sample(map, Front[row], Rear[col]).DownforceCoefficient - below) / step;
        float right = (above - interpolator.Sample(map, Front[row], Rear[col]).DownforceCoefficient) / step;
        Require(expected > .5f * MathF.Min(s0, s1), "tangente attendue non nulle");
        Require(MathF.Abs(left - expected) < .03f * expected && MathF.Abs(right - expected) < .03f * expected,
            $"pente en hauteur avant au nœud : {left:F3} / {right:F3} (attendu {expected:F3}, sécantes {s0:F3} / {s1:F3})");
        Require(MathF.Abs(left - right) < .03f * expected, "la pente doit être la même de part et d'autre du nœud");

        // Hauteur arrière : même contrôle sur une colonne au nœud 1.
        float rearSlope = (interpolator.Sample(map, Front[1], Rear[1] + step).DownforceCoefficient -
            interpolator.Sample(map, Front[1], Rear[1] - step).DownforceCoefficient) / (2f * step);
        float rearSecant0 = (RearShape[1] - RearShape[0]) / (Rear[1] - Rear[0]), rearSecant1 = (RearShape[2] - RearShape[1]) / (Rear[2] - Rear[1]);
        Require(rearSlope > MathF.Min(rearSecant0, rearSecant1) && rearSlope < MathF.Max(rearSecant0, rearSecant1),
            $"pente en hauteur arrière au nœud : {rearSlope:F3} hors des sécantes {rearSecant0:F3} / {rearSecant1:F3}");

        // Intervalle des nœuds voisins et monotonie sur une grille fine.
        float previousDown = float.NegativeInfinity;
        for (int a = 0; a <= 300; a++)
        {
            float front = float.Lerp(Front[0], Front[^1], a / 300f);
            float previousRear = float.NegativeInfinity;
            for (int b = 0; b <= 300; b++)
            {
                float rear = float.Lerp(Rear[0], Rear[^1], b / 300f);
                AeroMapCell value = interpolator.Sample(map, front, rear);
                int fi = Math.Clamp(Array.BinarySearch(Front, front) is var x && x < 0 ? ~x - 1 : x, 0, Front.Length - 2);
                int ri = Math.Clamp(Array.BinarySearch(Rear, rear) is var y && y < 0 ? ~y - 1 : y, 0, Rear.Length - 2);
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                for (int u = 0; u < 2; u++)
                    for (int v = 0; v < 2; v++)
                    {
                        float corner = map.Cells[fi + u][ri + v].DownforceCoefficient;
                        low = MathF.Min(low, corner);
                        high = MathF.Max(high, corner);
                    }
                Require(value.DownforceCoefficient >= low - 1e-5f && value.DownforceCoefficient <= high + 1e-5f,
                    $"appui hors de l'intervalle des nœuds voisins en ({front:F4}; {rear:F4})");
                Require(value.DownforceCoefficient >= previousRear - 1e-5f, $"appui non monotone en hauteur arrière ({front:F4}; {rear:F4})");
                previousRear = value.DownforceCoefficient;
                if (b == 150)
                {
                    Require(value.DownforceCoefficient >= previousDown - 1e-5f, $"appui non monotone en hauteur avant ({front:F4})");
                    previousDown = value.DownforceCoefficient;
                }
            }
        }
    }

    /// <summary>Polaire de lacet : valeurs exactes aux nœuds, pente non nulle à 30°, jamais hors des nœuds voisins.</summary>
    public static void Yaw()
    {
        AeroMapSpec map = Map();
        AeroMapInterpolator interpolator = new();
        interpolator.Build(map);
        foreach (AeroMapYawPoint point in map.YawPolar)
            Require(MathF.Abs(interpolator.Polar(map.YawPolar, point.AngleDeg).DownforceRetention - point.DownforceRetention) < 1e-5f,
                $"polaire exacte à {point.AngleDeg}°");
        float s0 = (.8f - .96f) / 20f, s1 = (.5f - .8f) / 60f;
        float w1 = 2f * 60f + 20f, w2 = 60f + 2f * 20f;
        float expected = (w1 + w2) / (w1 / s0 + w2 / s1);
        float slope = (interpolator.Polar(map.YawPolar, 30.05f).DownforceRetention - interpolator.Polar(map.YawPolar, 29.95f).DownforceRetention) / .1f;
        Require(MathF.Abs(slope - expected) < .03f * MathF.Abs(expected), $"pente de la polaire à 30° : {slope:F5} (attendu {expected:F5})");
        float previous = 1f;
        for (int i = 0; i <= 1800; i++)
        {
            float retention = interpolator.Polar(map.YawPolar, i * .1f).DownforceRetention;
            Require(retention <= previous + 1e-5f && retention >= .5f - 1e-5f, $"polaire monotone et bornée à {i * .1f:F1}°");
            previous = retention;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
