using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Amplitudes efficaces (m) d'un tronçon de station <c>[FromStationMeters, ToStationMeters)</c>, une par bande de longueur d'onde
/// (0,2-1 m, 1-3 m, 3-10 m, 10-30 m). Une bande que le maillage contient déjà vaut 0.</summary>
public sealed record RoadProfileSectionDefinition(float FromStationMeters, float ToStationMeters, float[] AmplitudesMeters);

/// <summary>Bande de chaussée : à chaque station <c>StationsMeters[i]</c>, décalages latéraux (gauche positif) où le relief s'applique.</summary>
public sealed record RoadProfileLateralDefinition(float[] StationsMeters, float[] MinOffsetMeters, float[] MaxOffsetMeters);

/// <summary>Contenu de <c>road_profile.json</c> (facultatif, voisin de <c>stage.json</c>). <c>Estimation</c> : amplitudes tirées d'une classe ISO 8608,
/// non mesurées sur la chaussée réelle. Sans <c>Lateral</c>, le relief couvre ±<c>HalfWidthMeters</c> (6 m par défaut) autour de l'axe.</summary>
public sealed record RoadProfileDefinition(int SchemaVersion, bool Estimation, string? Source, int Seed, float? FadeMeters, float? TransitionMeters,
    float? HalfWidthMeters, RoadProfileLateralDefinition? Lateral, RoadProfileSectionDefinition[] Sections);

/// <summary>Piste qui porte un relief fin de chaussée.</summary>
public interface ITrackRoadProfile
{
    RoadProfileField? RoadProfile { get; }
}

/// <summary>
/// Relief fin de la chaussée, fonction de la seule position (station, décalage latéral) : somme de deux ondes sinusoïdales par bande de longueur
/// d'onde, d'amplitude lue par tronçon et fondue entre tronçons. Il complète les longueurs d'onde que le maillage de contact ne contient pas.
/// <para>Chaque onde se propage dans le repère de la route sous un angle θ propre à sa bande (presque longitudinal aux grandes longueurs d'onde,
/// presque transversal aux courtes) : les deux traces de roues voient donc le même profil aux grandes longueurs d'onde (cohérence cos(k·d·sin θ)
/// proche de 1) et des profils presque indépendants aux courtes. Sur une piste fermée les longueurs d'onde sont ajustées pour que le profil se
/// referme à la ligne d'arrivée. L'empreinte du pneu filtre chaque onde par un passe-bas rationnel qui approche sinc(k·a) sur sa longueur (2a)
/// et sa largeur (2w). Aucune allocation, aucun état : sûr entre fils et rejeu.</para>
/// </summary>
public sealed class RoadProfileField
{
    public const int BandCount = 4;
    private const int WavesPerBand = 2;
    private const int WaveCount = BandCount * WavesPerBand;
    private const float DefaultFadeMeters = 1f;
    private const float DefaultTransitionMeters = 60f;
    private const float DefaultHalfWidthMeters = 6f;
    private const float MaxAmplitudeMeters = .02f;

    private static readonly float[] BandMinWavelength = [.2f, 1f, 3f, 10f];
    private static readonly float[] BandMaxWavelength = [1f, 3f, 10f, 30f];
    private static readonly float[] BandAngleRadians = [1.25f, .9f, .4f, .1f];
    private static readonly float[] WaveFractions = [.3f, .72f];

    private readonly float _fade;
    private readonly float _transition;
    private readonly float _length;
    private readonly float[] _from;
    private readonly float[] _to;
    private readonly float[] _amplitude;
    private readonly float[] _latStation;
    private readonly float[] _latMin;
    private readonly float[] _latMax;
    private readonly double[] _alongCyclesPerMeter = new double[WaveCount];
    private readonly double[] _acrossCyclesPerMeter = new double[WaveCount];
    private readonly double[] _phaseCycles = new double[WaveCount];
    private readonly float[] _alongRadiansPerMeter = new float[WaveCount];
    private readonly float[] _acrossRadiansPerMeter = new float[WaveCount];

    /// <param name="definition">Contenu de <c>road_profile.json</c>.</param>
    /// <param name="loopLengthMeters">Longueur de la piste si elle est fermée (le profil se referme à la ligne), sinon 0.</param>
    public RoadProfileField(RoadProfileDefinition definition, float loopLengthMeters = 0f)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _fade = definition.FadeMeters ?? DefaultFadeMeters;
        _transition = definition.TransitionMeters ?? DefaultTransitionMeters;
        if (!float.IsFinite(_fade) || _fade < .05f || _fade > 5f) throw new InvalidDataException("fadeMeters hors de 0,05 à 5 m.");
        if (!float.IsFinite(_transition) || _transition < 1f || _transition > 500f) throw new InvalidDataException("transitionMeters hors de 1 à 500 m.");
        if (definition.Sections is not { Length: > 0 }) throw new InvalidDataException("sections requises.");
        if (!float.IsFinite(loopLengthMeters) || loopLengthMeters < 0f) throw new InvalidDataException("longueur de boucle invalide.");
        _length = loopLengthMeters;

        int n = definition.Sections.Length;
        _from = new float[n];
        _to = new float[n];
        _amplitude = new float[n * BandCount];
        for (int i = 0; i < n; i++)
        {
            RoadProfileSectionDefinition s = definition.Sections[i];
            string name = $"tronçon {i}";
            if (!float.IsFinite(s.FromStationMeters) || !float.IsFinite(s.ToStationMeters) || s.ToStationMeters <= s.FromStationMeters || s.FromStationMeters < 0f)
                throw new InvalidDataException($"{name} : bornes de station invalides.");
            if (i > 0 && MathF.Abs(s.FromStationMeters - definition.Sections[i - 1].ToStationMeters) > .01f)
                throw new InvalidDataException($"{name} : doit commencer où finit le précédent.");
            if (s.AmplitudesMeters is not { Length: BandCount }) throw new InvalidDataException($"{name} : {BandCount} amplitudes requises.");
            if (s.ToStationMeters - s.FromStationMeters < _transition)
                throw new InvalidDataException($"{name} : plus court que transitionMeters.");
            _from[i] = s.FromStationMeters;
            _to[i] = s.ToStationMeters;
            for (int b = 0; b < BandCount; b++)
            {
                float a = s.AmplitudesMeters[b];
                if (!float.IsFinite(a) || a < 0f || a > MaxAmplitudeMeters)
                    throw new InvalidDataException($"{name} : amplitude {b} hors de 0 à {MaxAmplitudeMeters * 1000f:0} mm.");
                _amplitude[i * BandCount + b] = a;
            }
        }
        if (_length > 0f && (_from[0] > .01f || MathF.Abs(_to[^1] - _length) > 1f))
            throw new InvalidDataException("piste fermée : les tronçons doivent couvrir toute la longueur.");

        if (definition.Lateral is { } lateral)
        {
            int m = lateral.StationsMeters?.Length ?? 0;
            if (m < 2 || lateral.MinOffsetMeters?.Length != m || lateral.MaxOffsetMeters?.Length != m)
                throw new InvalidDataException("lateral : au moins 2 stations et trois tableaux de même longueur.");
            for (int i = 0; i < m; i++)
            {
                if (!float.IsFinite(lateral.StationsMeters![i]) || !float.IsFinite(lateral.MinOffsetMeters![i]) || !float.IsFinite(lateral.MaxOffsetMeters![i]) ||
                    (i > 0 && lateral.StationsMeters[i] <= lateral.StationsMeters[i - 1]) || lateral.MaxOffsetMeters[i] < lateral.MinOffsetMeters[i])
                    throw new InvalidDataException($"lateral : station {i} invalide.");
            }
            _latStation = [.. lateral.StationsMeters!];
            _latMin = [.. lateral.MinOffsetMeters!];
            _latMax = [.. lateral.MaxOffsetMeters!];
        }
        else
        {
            float half = definition.HalfWidthMeters ?? DefaultHalfWidthMeters;
            if (!float.IsFinite(half) || half <= 0f || half > 50f) throw new InvalidDataException("halfWidthMeters hors de 0 à 50 m.");
            _latStation = [0f, MathF.Max(_to[^1], 1f)];
            _latMin = [-half, -half];
            _latMax = [half, half];
        }

        // Ondes : longueurs d'onde fixes dans chaque bande, phases tirées de la graine (splitmix), angles ±θ de la bande.
        ulong state = (ulong)(uint)definition.Seed * 0x9E3779B97F4A7C15UL + 0x1234567UL;
        for (int b = 0; b < BandCount; b++)
        {
            for (int w = 0; w < WavesPerBand; w++)
            {
                int index = b * WavesPerBand + w;
                float lambda = BandMinWavelength[b] * MathF.Pow(BandMaxWavelength[b] / BandMinWavelength[b], WaveFractions[w]);
                float theta = (w == 0 ? 1f : -1f) * BandAngleRadians[b];
                double along = Math.Cos(theta) / lambda;
                if (_length > 0f)
                {
                    // Nombre entier de périodes sur la boucle : le profil se referme à la ligne d'arrivée.
                    double periods = Math.Max(1.0, Math.Round(along * _length));
                    along = periods / _length;
                }
                _alongCyclesPerMeter[index] = along;
                _acrossCyclesPerMeter[index] = Math.Sin(theta) / lambda;
                _alongRadiansPerMeter[index] = (float)(2.0 * Math.PI * along);
                _acrossRadiansPerMeter[index] = (float)(2.0 * Math.PI * _acrossCyclesPerMeter[index]);
                _phaseCycles[index] = (SplitMix(ref state) >> 11) * (1.0 / (1UL << 53));
            }
        }
    }

    public int SectionCount => _from.Length;

    /// <summary>Hauteur du relief (m) sous une empreinte de demi-longueur <paramref name="halfLength"/> et de demi-largeur <paramref name="halfWidth"/>,
    /// centrée à (<paramref name="station"/>, <paramref name="offset"/>), et couverture [0, 1] (poids du relief : 0 hors chaussée ou hors tronçons).
    /// Faux sans apport.</summary>
    public bool TrySample(float station, float offset, float halfLength, float halfWidth, out float heightMeters, out float coverage)
    {
        heightMeters = 0f;
        coverage = 0f;
        if (_length > 0f)
        {
            station %= _length;
            if (station < 0f) station += _length;
        }
        if (station < _from[0] || station >= _to[^1]) return false;

        int k = FindIndex(_latStation, station);
        float u = (station - _latStation[k]) / (_latStation[k + 1] - _latStation[k]);
        u = Math.Clamp(u, 0f, 1f);
        float min = _latMin[k] + u * (_latMin[k + 1] - _latMin[k]);
        float max = _latMax[k] + u * (_latMax[k + 1] - _latMax[k]);
        float weight = Smooth((offset - min) / _fade) * Smooth((max - offset) / _fade);
        if (weight <= 0f) return false;
        coverage = weight;

        int section = FindSection(station);
        float half = .5f * _transition;
        float toNext = _to[section] - station, fromPrevious = station - _from[section];
        int other = -1;
        float mix = 0f;
        if (fromPrevious < half)
        {
            other = section > 0 ? section - 1 : _length > 0f ? _from.Length - 1 : -1;
            mix = .5f * (1f - Smooth(fromPrevious / half));
        }
        else if (toNext < half)
        {
            other = section + 1 < _from.Length ? section + 1 : _length > 0f ? 0 : -1;
            mix = .5f * (1f - Smooth(toNext / half));
        }
        mix = Math.Clamp(mix, 0f, .5f);

        double s = station;
        double o = offset;
        float height = 0f;
        for (int b = 0; b < BandCount; b++)
        {
            float amplitude = _amplitude[section * BandCount + b];
            if (other >= 0) amplitude += mix * (_amplitude[other * BandCount + b] - amplitude);
            if (amplitude < 1e-7f) continue;
            for (int w = 0; w < WavesPerBand; w++)
            {
                int i = b * WavesPerBand + w;
                float filter = Footprint(_alongRadiansPerMeter[i] * halfLength) * Footprint(_acrossRadiansPerMeter[i] * halfWidth);
                double cycles = s * _alongCyclesPerMeter[i] + o * _acrossCyclesPerMeter[i] + _phaseCycles[i];
                float fraction = (float)(cycles - Math.Floor(cycles));
                height += amplitude * filter * MathF.Sin(MathF.Tau * fraction);
            }
        }
        heightMeters = weight * height;
        return true;
    }

    /// <summary>Passe-bas rationnel de l'empreinte, 1/(1 + x²/6 + x⁴/120) avec x = k·demi-taille : même développement que sinc(x) à l'ordre 2.</summary>
    private static float Footprint(float x)
    {
        float x2 = x * x;
        return 1f / (1f + x2 * (1f / 6f) + x2 * x2 * (1f / 120f));
    }

    private int FindSection(float station)
    {
        int lo = 0, hi = _from.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_from[mid] <= station) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    /// <summary>Indice k tel que stations[k] ≤ station < stations[k+1] (borné à [0, n-2]).</summary>
    private static int FindIndex(float[] stations, float station)
    {
        int lo = 0, hi = stations.Length - 2;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (stations[mid] <= station) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private static ulong SplitMix(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
