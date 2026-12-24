using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Une bande de vibreur : axe, pas, hauteur et phase des dents.</summary>
public sealed record KerbStripDefinition(string Id, float HalfWidthMeters, float PitchMeters, float HeightMeters,
    float PhaseMeters, float[][] Points);

/// <summary>Contenu de <c>kerbs.json</c>.</summary>
public sealed record KerbTeethDefinition(int SchemaVersion, KerbStripDefinition[] Strips);

/// <summary>Hauteur et pente moyennées sur l'empreinte du pneu, direction de la bande et couverture latérale (0 à 1).</summary>
public readonly record struct KerbTeethSample(float HeightMeters, float Slope, Vector2 AlongXY, float Coverage);

/// <summary>Piste qui porte un champ de dents de vibreur.</summary>
public interface ITrackKerbTeeth
{
    KerbTeethField? KerbTeeth { get; }
}

/// <summary>Champ de dents : bandes en polyligne, index en grille, requête sans allocation.</summary>
public sealed class KerbTeethField
{
    private const float CellMeters = 2f;
    private const float Margin = 1f;

    private readonly KerbStripDefinition[] _strips;
    private readonly float[] _length;
    private readonly Vector2[] _start;
    private readonly Vector2[] _tangent;
    private readonly float[] _segLength;
    private readonly float[] _segS0;
    private readonly int[] _segStrip;
    private readonly Dictionary<long, int[]> _cells;

    public KerbTeethField(KerbStripDefinition[] strips)
    {
        ArgumentNullException.ThrowIfNull(strips);
        _strips = strips;
        _length = new float[strips.Length];
        List<Vector2> start = [], tangent = [];
        List<float> segLength = [], segS0 = [];
        List<int> segStrip = [];
        for (int i = 0; i < strips.Length; i++)
        {
            KerbStripDefinition strip = strips[i];
            string name = $"bande '{strip.Id}'";
            if (!float.IsFinite(strip.PitchMeters) || strip.PitchMeters < .05f || strip.PitchMeters > 2f)
                throw new InvalidDataException($"{name} : pas hors de 0,05 à 2 m.");
            if (!float.IsFinite(strip.HeightMeters) || strip.HeightMeters < 0f || strip.HeightMeters > .05f)
                throw new InvalidDataException($"{name} : hauteur hors de 0 à 0,05 m.");
            if (!float.IsFinite(strip.HalfWidthMeters) || strip.HalfWidthMeters <= 0f || strip.HalfWidthMeters > 3f)
                throw new InvalidDataException($"{name} : demi-largeur hors de ]0 ; 3] m.");
            if (!float.IsFinite(strip.PhaseMeters)) throw new InvalidDataException($"{name} : phase non finie.");
            if (strip.Points is null || strip.Points.Length < 2)
                throw new InvalidDataException($"{name} : au moins 2 points requis.");
            float s = 0;
            for (int p = 0; p < strip.Points.Length; p++)
                if (strip.Points[p] is not { Length: 2 } pt || !float.IsFinite(pt[0]) || !float.IsFinite(pt[1]))
                    throw new InvalidDataException($"{name} : point {p} invalide.");
            for (int p = 0; p + 1 < strip.Points.Length; p++)
            {
                Vector2 a = new(strip.Points[p][0], strip.Points[p][1]), b = new(strip.Points[p + 1][0], strip.Points[p + 1][1]);
                float len = Vector2.Distance(a, b);
                if (len > 1.0001f) throw new InvalidDataException($"{name} : points espacés de plus de 1 m (segment {p}).");
                if (len < 1e-6f) continue;
                start.Add(a);
                tangent.Add((b - a) / len);
                segLength.Add(len);
                segS0.Add(s);
                segStrip.Add(i);
                s += len;
            }
            if (s <= 0f) throw new InvalidDataException($"{name} : longueur nulle.");
            _length[i] = s;
        }
        _start = [.. start];
        _tangent = [.. tangent];
        _segLength = [.. segLength];
        _segS0 = [.. segS0];
        _segStrip = [.. segStrip];

        Dictionary<long, List<int>> build = [];
        for (int g = 0; g < _start.Length; g++)
        {
            Vector2 a = _start[g], b = a + _tangent[g] * _segLength[g];
            float reach = _strips[_segStrip[g]].HalfWidthMeters + Margin;
            int x0 = Cell(MathF.Min(a.X, b.X) - reach), x1 = Cell(MathF.Max(a.X, b.X) + reach);
            int y0 = Cell(MathF.Min(a.Y, b.Y) - reach), y1 = Cell(MathF.Max(a.Y, b.Y) + reach);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    long key = Key(x, y);
                    if (!build.TryGetValue(key, out List<int>? list)) build[key] = list = [];
                    list.Add(g);
                }
        }
        _cells = new(build.Count);
        foreach ((long key, List<int> list) in build) _cells[key] = [.. list];
    }

    public int StripCount => _strips.Length;

    private static int Cell(float v) => (int)MathF.Floor(v / CellMeters);
    private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

    /// <summary>Échantillon moyenné sur l'empreinte (demi-longueur, demi-largeur) orientée par le cap. Faux si couverture nulle.</summary>
    public bool TrySample(Vector2 positionXY, Vector2 headingXY, float halfLength, float halfWidth, out KerbTeethSample sample)
    {
        sample = default;
        if (!_cells.TryGetValue(Key(Cell(positionXY.X), Cell(positionXY.Y)), out int[]? candidates)) return false;

        float hl = headingXY.LengthSquared();
        Vector2 heading = hl > 1e-12f ? headingXY / MathF.Sqrt(hl) : new(1f, 0f);
        float a = MathF.Max(0f, halfLength), w = MathF.Max(0f, halfWidth);

        float bestCoverage = 0f, bestAbsD = float.MaxValue;
        int best = -1;
        float bestS = 0f;
        foreach (int g in candidates)
        {
            Vector2 t = _tangent[g];
            Vector2 rel = positionXY - _start[g];
            float along = Math.Clamp(Vector2.Dot(rel, t), 0f, _segLength[g]);
            Vector2 closest = _start[g] + t * along;
            Vector2 off = positionXY - closest;
            float dist = off.Length();
            Vector2 n = new(-t.Y, t.X);
            float d = Vector2.Dot(off, n) >= 0f ? dist : -dist;
            float s = _segS0[g] + along;
            float len = _length[_segStrip[g]];
            if (s <= 0f || s >= len) continue;

            KerbStripDefinition strip = _strips[_segStrip[g]];
            float cosT = MathF.Abs(Vector2.Dot(heading, t));
            float sinT = MathF.Abs(heading.X * t.Y - heading.Y * t.X);
            float q = a * sinT + w * cosT;
            float W = strip.HalfWidthMeters;
            float c = q < 1e-6f
                ? (MathF.Abs(d) <= W ? 1f : 0f)
                : Math.Clamp((MathF.Min(d + q, W) - MathF.Max(d - q, -W)) / (2f * q), 0f, 1f);
            if (c <= 0f) continue;
            float absD = MathF.Abs(d);
            if (c > bestCoverage + 1e-6f || (MathF.Abs(c - bestCoverage) <= 1e-6f && absD < bestAbsD))
            {
                bestCoverage = c;
                bestAbsD = absD;
                best = g;
                bestS = s;
            }
        }
        if (best < 0) return false;

        KerbStripDefinition st = _strips[_segStrip[best]];
        Vector2 tb = _tangent[best];
        float cosB = MathF.Abs(Vector2.Dot(heading, tb));
        float sinB = MathF.Abs(heading.X * tb.Y - heading.Y * tb.X);
        float lam = st.PitchMeters;
        float k = Sinc(2f * a * cosB / lam) * Sinc(2f * w * sinB / lam);
        float phase = 2f * MathF.PI * (bestS + st.PhaseMeters) / lam;
        float hm = st.HeightMeters * .5f * (1f - k * MathF.Cos(phase));
        float g2 = st.HeightMeters * k * (MathF.PI / lam) * MathF.Sin(phase);
        float len2 = _length[_segStrip[best]];
        float e = Smooth(bestS / lam) * Smooth((len2 - bestS) / lam);
        float f = bestCoverage * e;
        sample = new(f * hm, f * g2, tb, bestCoverage);
        return true;
    }

    /// <summary>Pas et hauteur des dents de la bande la plus proche, pour le son : sans effet sur la physique. Faux hors de toute bande.</summary>
    public bool TryTeethAt(Vector2 positionXY, out float pitchMeters, out float heightMeters)
    {
        (pitchMeters, heightMeters) = (0f, 0f);
        if (!_cells.TryGetValue(Key(Cell(positionXY.X), Cell(positionXY.Y)), out int[]? candidates)) return false;
        float best = float.MaxValue;
        foreach (int g in candidates)
        {
            KerbStripDefinition strip = _strips[_segStrip[g]];
            Vector2 rel = positionXY - _start[g];
            float distance = Vector2.Distance(rel, _tangent[g] * Math.Clamp(Vector2.Dot(rel, _tangent[g]), 0f, _segLength[g])) - strip.HalfWidthMeters;
            if (distance >= best || distance > .25f) continue;
            (best, pitchMeters, heightMeters) = (distance, strip.PitchMeters, strip.HeightMeters);
        }
        return best < float.MaxValue;
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static float Sinc(float x)
    {
        if (MathF.Abs(x) < 1e-6f) return 1f;
        float px = MathF.PI * x;
        return MathF.Sin(px) / px;
    }
}
