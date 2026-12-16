using System.Globalization;
using System.Text;

namespace RacingGame.Harness.References;

public static class ReferenceComparer
{
    public static IReadOnlyList<ReferenceDeviation> Compare(ReferenceTrace expected, ReferenceTrace actual)
    {
        var result = new List<ReferenceDeviation>();
        if (expected.Hz != actual.Hz || expected.SampleHz != actual.SampleHz)
            result.Add(new ReferenceDeviation("@hz", "-", -1, 0, actual.Hz * 1000.0 + actual.SampleHz, expected.Hz * 1000.0 + expected.SampleHz, 0, double.PositiveInfinity, 1));
        foreach (ReferenceChannel e in expected.Channels)
        {
            ReferenceChannel? a = actual.Channels.FirstOrDefault(c => c.Name == e.Name);
            if (a is null || a.Values.Length != e.Values.Length)
            {
                result.Add(new ReferenceDeviation(e.Name, e.Unit, -1, 0, a?.Values.Length ?? double.NaN, e.Values.Length, 0, double.PositiveInfinity, 1));
                continue;
            }
            ReferenceDeviation? first = null;
            int count = 0;
            for (int k = 0; k < e.Values.Length; k++)
            {
                double tolerance = e.Abs + e.Rel * Math.Abs(e.Values[k]);
                double diff = Math.Abs(a.Values[k] - e.Values[k]);
                bool nan = double.IsNaN(a.Values[k]);
                if (!nan && diff <= tolerance) continue;
                count++;
                first ??= new ReferenceDeviation(e.Name, e.Unit, k, k / (double)expected.SampleHz, a.Values[k], e.Values[k], tolerance,
                    nan ? double.PositiveInfinity : diff - tolerance, 0);
            }
            if (first is not null) result.Add(first with { Count = count });
        }
        foreach (ReferenceChannel a in actual.Channels)
            if (!expected.Channels.Any(c => c.Name == a.Name))
                result.Add(new ReferenceDeviation("+" + a.Name, a.Unit, -1, 0, double.NaN, double.NaN, 0, double.PositiveInfinity, 1));
        return result;
    }

    public static string Format(string id, IReadOnlyList<ReferenceDeviation> deviations)
    {
        var inv = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.Append(id).Append(" : ").Append(deviations.Count.ToString(inv)).Append(" canal(aux) hors tolérance");
        foreach (ReferenceDeviation d in deviations)
            text.Append("\n  ").Append(d.Channel).Append(" à t=").Append(d.TimeSeconds.ToString("0.###", inv))
                .Append(" s : obtenu ").Append(d.Actual.ToString("G6", inv)).Append(' ').Append(d.Unit)
                .Append(", attendu ").Append(d.Expected.ToString("G6", inv))
                .Append(", tolérance ±").Append(d.Tolerance.ToString("G3", inv))
                .Append(", excès ").Append(d.Excess.ToString("G3", inv))
                .Append(" (").Append(d.Count.ToString(inv)).Append(" échantillon(s))");
        return text.ToString();
    }
}
