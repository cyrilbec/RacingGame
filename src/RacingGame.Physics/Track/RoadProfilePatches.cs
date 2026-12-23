namespace RacingGame.Physics.Track;

/// <summary>
/// Raccords et rapiéçages de la chaussée : plaques rectangulaires (station × décalage latéral) de hauteur signée, aux bords en marche lissée.
/// Hauteur : H · A(station) · L(décalage), A = ramp(station − début) − ramp(station − (fin − rampe)), L de même en travers, ramp = smoothstep sur
/// <c>RampMeters</c> : continue et dérivable. L'empreinte du pneu (demi-longueur, demi-largeur) la moyenne <b>exactement</b> : la moyenne d'une marche lissée
/// sur une fenêtre se calcule avec sa primitive en forme fermée, et la moyenne d'un produit séparable est le produit des moyennes. Les plaques sont triées par
/// station de début : recherche binaire, puis remontée bornée par la plus longue plaque. Sans allocation à l'échantillonnage.
/// </summary>
internal sealed class RoadProfilePatches
{
    public const int MaxCount = 5000;
    private const float MaxHeightMillimeters = 20f;

    private readonly float[] _start;
    private readonly float[] _end;
    private readonly float[] _min;
    private readonly float[] _max;
    private readonly float[] _height;
    private readonly float[] _ramp;
    private readonly float _longest;

    public RoadProfilePatches(RoadProfilePatchDefinition[] patches, float loopLengthMeters, float trackEndMeters)
    {
        if (patches.Length > MaxCount) throw new InvalidDataException($"patches : {MaxCount} au plus.");
        int n = patches.Length;
        float limit = loopLengthMeters > 0f ? loopLengthMeters : trackEndMeters;
        float[] start = new float[n];
        int[] order = new int[n];
        for (int i = 0; i < n; i++)
        {
            RoadProfilePatchDefinition p = patches[i];
            string name = $"patch {i}";
            if (!float.IsFinite(p.StationMeters) || p.StationMeters < 0f) throw new InvalidDataException($"{name} : stationMeters invalide.");
            if (!float.IsFinite(p.LengthMeters) || p.LengthMeters < .04f || p.LengthMeters > 200f) throw new InvalidDataException($"{name} : lengthMeters hors de 0,04 à 200 m.");
            if (p.StationMeters + p.LengthMeters > limit + 1f) throw new InvalidDataException($"{name} : dépasse la fin de la piste ({limit:0.#} m).");
            if (!float.IsFinite(p.MinOffsetMeters) || !float.IsFinite(p.MaxOffsetMeters) || MathF.Abs(p.MinOffsetMeters) > 50f || MathF.Abs(p.MaxOffsetMeters) > 50f ||
                p.MaxOffsetMeters - p.MinOffsetMeters < .04f)
                throw new InvalidDataException($"{name} : décalages invalides (min < max, à ±50 m, au moins 0,04 m de large).");
            if (!float.IsFinite(p.RampMeters) || p.RampMeters < .01f || p.RampMeters > 2f) throw new InvalidDataException($"{name} : rampMeters hors de 0,01 à 2 m.");
            if (p.LengthMeters < 2f * p.RampMeters || p.MaxOffsetMeters - p.MinOffsetMeters < 2f * p.RampMeters)
                throw new InvalidDataException($"{name} : longueur et largeur d'au moins deux rampes.");
            if (!float.IsFinite(p.HeightMillimeters) || MathF.Abs(p.HeightMillimeters) > MaxHeightMillimeters)
                throw new InvalidDataException($"{name} : heightMillimeters hors de ±{MaxHeightMillimeters:0} mm.");
            if (p.Placement is not (null or "ribbons" or "estimation")) throw new InvalidDataException($"{name} : placement « ribbons » ou « estimation ».");
            start[i] = p.StationMeters;
            order[i] = i;
        }
        Array.Sort(start, order);
        _start = new float[n];
        _end = new float[n];
        _min = new float[n];
        _max = new float[n];
        _height = new float[n];
        _ramp = new float[n];
        for (int k = 0; k < n; k++)
        {
            RoadProfilePatchDefinition p = patches[order[k]];
            _start[k] = p.StationMeters;
            _end[k] = p.StationMeters + p.LengthMeters;
            _min[k] = p.MinOffsetMeters;
            _max[k] = p.MaxOffsetMeters;
            _height[k] = p.HeightMillimeters * .001f;
            _ramp[k] = p.RampMeters;
            _longest = MathF.Max(_longest, p.LengthMeters);
        }
    }

    public int Count => _start.Length;

    /// <summary>Hauteur (m) des plaques sous l'empreinte centrée à (<paramref name="station"/>, <paramref name="offset"/>).</summary>
    public float Sample(float station, float offset, float halfLength, float halfWidth)
    {
        float sum = 0f;
        int hi = UpperBound(station + halfLength);
        for (int j = hi - 1; j >= 0; j--)
        {
            if (_start[j] < station - halfLength - _longest) break;
            if (_end[j] < station - halfLength) continue;
            if (offset + halfWidth < _min[j] || offset - halfWidth > _max[j]) continue;
            float r = _ramp[j];
            float along = StepAverage(station, _start[j], r, halfLength) - StepAverage(station, _end[j] - r, r, halfLength);
            float across = StepAverage(offset, _min[j], r, halfWidth) - StepAverage(offset, _max[j] - r, r, halfWidth);
            sum += _height[j] * along * across;
        }
        return sum;
    }

    /// <summary>Nombre de plaques dont le début est ≤ <paramref name="x"/> (les débuts sont triés).</summary>
    private int UpperBound(float x)
    {
        int lo = 0, hi = _start.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_start[mid] <= x) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>Moyenne sur [x − half, x + half] de la marche lissée S((· − edge) / ramp), S(u) = 3u² − 2u³ bornée à [0, 1].</summary>
    private static float StepAverage(float x, float edge, float ramp, float half)
    {
        float d = x - edge; // écart au bord d'abord : près du bord il est exact, loin il est saturé
        if (half < 1e-4f)
        {
            float u = Math.Clamp(d / ramp, 0f, 1f);
            return u * u * (3f - 2f * u);
        }
        return ramp / (2f * half) * (StepIntegral((d + half) / ramp) - StepIntegral((d - half) / ramp));
    }

    /// <summary>Primitive de la marche lissée : 0 pour u ≤ 0, u³ − u⁴/2 sur [0, 1], u − ½ au-delà.</summary>
    private static float StepIntegral(float u) => u <= 0f ? 0f : u >= 1f ? u - .5f : u * u * u * (1f - .5f * u);
}
