namespace RacingGame.Physics.Track;

/// <summary>
/// Modulation lente et déterministe de l'intensité du relief le long de la piste : certains passages lisses, d'autres bosselés. Un multiplicateur de
/// variance v par nœud (un nœud tous les <c>WavelengthMeters</c> environ), v = exp(Depth·z), z gaussien tiré de la graine, en partie commun aux quatre bandes
/// (corrélation 0,5 : un passage bosselé l'est à plusieurs longueurs d'onde) ; interpolé entre nœuds par une marche lissée (dérivable). L'amplitude d'une
/// bande est multipliée par √v. La moyenne des v sur le tour est ramenée à 1 : sur une piste fermée la variance (donc le RMS quadratique moyen) de
/// chaque bande est conservée exactement, sur une piste ouverte à la précision de la dernière maille près. Aucun état, aucune allocation à l'échantillonnage.
/// </summary>
internal sealed class RoadProfileVariation
{
    private const double SharedWeight = .70710678118654752;
    private readonly float[] _nodes;
    private readonly int _count;
    private readonly bool _closed;
    private readonly double _spacing;

    public RoadProfileVariation(RoadProfileVariationDefinition definition, int seed, float loopLengthMeters, float trackEndMeters)
    {
        if (!float.IsFinite(definition.WavelengthMeters) || definition.WavelengthMeters < 20f || definition.WavelengthMeters > 2000f)
            throw new InvalidDataException("variation : wavelengthMeters hors de 20 à 2000 m.");
        if (!float.IsFinite(definition.Depth) || definition.Depth < 0f || definition.Depth > 1.2f)
            throw new InvalidDataException("variation : depth hors de 0 à 1,2.");
        _closed = loopLengthMeters > 0f;
        if (_closed)
        {
            _count = Math.Max(2, (int)Math.Round(loopLengthMeters / definition.WavelengthMeters));
            _spacing = loopLengthMeters / _count;
        }
        else
        {
            _spacing = definition.WavelengthMeters;
            _count = (int)Math.Ceiling(Math.Max(trackEndMeters, 1f) / _spacing) + 2;
        }

        _nodes = new float[RoadProfileWaves.BandCount * _count];
        ulong state = RoadProfileWaves.SplitMixSeed(seed) ^ 0x5BD1E9955BD1E995UL;
        double[] shared = new double[_count];
        for (int i = 0; i < _count; i++) shared[i] = Gauss(ref state);
        for (int b = 0; b < RoadProfileWaves.BandCount; b++)
        {
            double sum = 0;
            for (int i = 0; i < _count; i++)
            {
                double v = Math.Exp(definition.Depth * SharedWeight * (shared[i] + Gauss(ref state)));
                _nodes[b * _count + i] = (float)v;
                sum += v;
            }
            double mean = sum / _count;
            for (int i = 0; i < _count; i++) _nodes[b * _count + i] = (float)(_nodes[b * _count + i] / mean);
        }
    }

    /// <summary>Nœuds encadrant la station et poids lissé du second.</summary>
    public void Locate(float station, out int first, out int second, out float weight)
    {
        double x = station / _spacing;
        double cell = Math.Floor(x);
        float t = (float)(x - cell);
        weight = t * t * (3f - 2f * t);
        int i = (int)cell;
        if (_closed)
        {
            first = ((i % _count) + _count) % _count;
            second = first + 1 == _count ? 0 : first + 1;
        }
        else
        {
            first = Math.Clamp(i, 0, _count - 2);
            second = first + 1;
        }
    }

    /// <summary>Multiplicateur d'amplitude (√v) de la bande entre les nœuds <paramref name="first"/> et <paramref name="second"/>.</summary>
    public float Gain(int band, int first, int second, float weight)
    {
        float a = _nodes[band * _count + first], b = _nodes[band * _count + second];
        return MathF.Sqrt(a + weight * (b - a));
    }

    /// <summary>Gaussienne centrée réduite approchée (somme de 4 uniformes, bornée à ±2,2).</summary>
    private static double Gauss(ref ulong state)
    {
        double sum = RoadProfileWaves.Uniform(ref state) + RoadProfileWaves.Uniform(ref state) + RoadProfileWaves.Uniform(ref state) + RoadProfileWaves.Uniform(ref state);
        return Math.Clamp((sum - 2.0) * 1.7320508075688772, -2.2, 2.2);
    }
}
