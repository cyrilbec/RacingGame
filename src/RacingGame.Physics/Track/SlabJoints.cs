using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Un joint de dalle : trace, marche signée (Δ) en mètres.</summary>
public sealed record SlabJointDefinition(string Id, float StepMeters, float[][] Points);

/// <summary>Contenu de <c>slabs.json</c>.</summary>
public sealed record SlabsDefinition(int SchemaVersion, float RelaxMeters, SlabJointDefinition[] Joints);

/// <summary>Hauteur ajoutée et pente (vecteur horizontal) moyennées sur l'empreinte du pneu.</summary>
public readonly record struct SlabJointSample(float HeightMeters, Vector2 SlopeXY);

/// <summary>Piste qui porte un champ de joints de dalles.</summary>
public interface ITrackSlabJoints
{
    SlabJointField? SlabJoints { get; }
}

/// <summary>Champ de joints : traces en polyligne, index en grille de 2 m, requête sans allocation.</summary>
public sealed class SlabJointField
{
    private const float CellMeters = 2f;
    private const float Margin = 1f;
    private const float EndMeters = .3f;

    private readonly float _relax;
    private readonly float[] _step;
    private readonly float[] _length;
    private readonly Vector2[] _start;
    private readonly Vector2[] _tangent;
    private readonly float[] _segLength;
    private readonly float[] _segS0;
    private readonly int[] _segJoint;
    private readonly Dictionary<long, int[]> _cells;

    public SlabJointField(SlabsDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!float.IsFinite(definition.RelaxMeters) || definition.RelaxMeters < .5f || definition.RelaxMeters > 5f)
            throw new InvalidDataException("relaxMeters hors de 0,5 à 5 m.");
        if (definition.Joints is null) throw new InvalidDataException("joints requis.");
        _relax = definition.RelaxMeters;
        SlabJointDefinition[] joints = definition.Joints;
        _step = new float[joints.Length];
        _length = new float[joints.Length];
        List<Vector2> start = [], tangent = [];
        List<float> segLength = [], segS0 = [];
        List<int> segJoint = [];
        for (int i = 0; i < joints.Length; i++)
        {
            SlabJointDefinition joint = joints[i];
            string name = $"joint '{joint.Id}'";
            if (!float.IsFinite(joint.StepMeters) || MathF.Abs(joint.StepMeters) > .02f)
                throw new InvalidDataException($"{name} : marche hors de ±0,02 m.");
            if (joint.Points is null || joint.Points.Length < 2)
                throw new InvalidDataException($"{name} : au moins 2 points requis.");
            for (int p = 0; p < joint.Points.Length; p++)
                if (joint.Points[p] is not { Length: 2 } pt || !float.IsFinite(pt[0]) || !float.IsFinite(pt[1]))
                    throw new InvalidDataException($"{name} : point {p} invalide.");
            _step[i] = joint.StepMeters;
            float s = 0;
            for (int p = 0; p + 1 < joint.Points.Length; p++)
            {
                Vector2 a = new(joint.Points[p][0], joint.Points[p][1]), b = new(joint.Points[p + 1][0], joint.Points[p + 1][1]);
                float len = Vector2.Distance(a, b);
                if (len > 1.0001f) throw new InvalidDataException($"{name} : points espacés de plus de 1 m (segment {p}).");
                if (len < 1e-6f) continue;
                start.Add(a);
                tangent.Add((b - a) / len);
                segLength.Add(len);
                segS0.Add(s);
                segJoint.Add(i);
                s += len;
            }
            if (s <= 0f) throw new InvalidDataException($"{name} : longueur nulle.");
            _length[i] = s;
        }
        _start = [.. start];
        _tangent = [.. tangent];
        _segLength = [.. segLength];
        _segS0 = [.. segS0];
        _segJoint = [.. segJoint];

        Dictionary<long, List<int>> build = [];
        float reach = _relax + Margin;
        for (int g = 0; g < _start.Length; g++)
        {
            Vector2 a = _start[g], b = a + _tangent[g] * _segLength[g];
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

    public int JointCount => _step.Length;

    private static int Cell(float v) => (int)MathF.Floor(v / CellMeters);
    private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

    /// <summary>Hauteur et pente sommées des joints sous l'empreinte (demi-longueur, demi-largeur) orientée par le cap. Faux si aucun apport.</summary>
    public bool TrySample(Vector2 positionXY, Vector2 headingXY, float halfLength, float halfWidth, out SlabJointSample sample)
    {
        sample = default;
        if (!_cells.TryGetValue(Key(Cell(positionXY.X), Cell(positionXY.Y)), out int[]? candidates)) return false;

        float hl = headingXY.LengthSquared();
        Vector2 heading = hl > 1e-12f ? headingXY / MathF.Sqrt(hl) : new(1f, 0f);
        float a = MathF.Max(0f, halfLength), w = MathF.Max(0f, halfWidth);

        float height = 0f;
        Vector2 slope = default;
        bool any = false;
        for (int c = 0; c < candidates.Length; c++)
        {
            int g = candidates[c];
            Vector2 t = _tangent[g];
            Vector2 rel = positionXY - _start[g];
            float along = Vector2.Dot(rel, t);
            // Demi-ouvert : un point sur un sommet n'est compté que par un segment.
            if (along < 0f || along >= _segLength[g]) continue;
            int j = _segJoint[g];
            float s = _segS0[g] + along, len = _length[j];
            float e = Smooth(s / EndMeters) * Smooth((len - s) / EndMeters);
            if (e <= 0f) continue;

            Vector2 n = new(-t.Y, t.X);
            float d = Vector2.Dot(rel, n);
            float cosT = MathF.Abs(Vector2.Dot(heading, n));
            float sinT = MathF.Abs(heading.X * n.Y - heading.Y * n.X);
            float q = a * cosT + w * sinT;
            float delta = _step[j];
            float hm, gr;
            if (q < 1e-6f)
            {
                hm = Point(d, delta);
                gr = d > 0f && d < _relax ? -delta / _relax : 0f;
            }
            else
            {
                hm = (Primitive(d + q, delta) - Primitive(d - q, delta)) / (2f * q);
                gr = (Point(d + q, delta) - Point(d - q, delta)) / (2f * q);
            }
            if (hm == 0f && gr == 0f) continue;
            any = true;
            height += e * hm;
            slope += n * (e * gr);
        }
        if (!any) return false;
        sample = new(height, slope);
        return true;
    }

    private float Point(float d, float delta) => d > 0f && d < _relax ? delta * (1f - d / _relax) : 0f;

    private float Primitive(float d, float delta) =>
        d <= 0f ? 0f : d < _relax ? delta * (d - d * d / (2f * _relax)) : delta * _relax * .5f;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }
}
