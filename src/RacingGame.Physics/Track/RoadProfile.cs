namespace RacingGame.Physics.Track;

/// <summary>Amplitudes efficaces (m) d'un tronçon de station <c>[FromStationMeters, ToStationMeters)</c>, une par bande de longueur d'onde
/// (0,2-1 m, 1-3 m, 3-10 m, 10-30 m). Une bande que le maillage contient déjà vaut 0.</summary>
public sealed record RoadProfileSectionDefinition(float FromStationMeters, float ToStationMeters, float[] AmplitudesMeters);

/// <summary>Bande de chaussée : à chaque station <c>StationsMeters[i]</c>, décalages latéraux (gauche positif) où le relief s'applique.</summary>
public sealed record RoadProfileLateralDefinition(float[] StationsMeters, float[] MinOffsetMeters, float[] MaxOffsetMeters);

/// <summary>Modulation lente de l'intensité du relief le long de la piste : un nœud tous les <c>WavelengthMeters</c> (20 à 2 000 m), écart-type <c>Depth</c> (0 à 1,2) du
/// logarithme du multiplicateur de variance. Moyenne des variances conservée sur le tour.</summary>
public sealed record RoadProfileVariationDefinition(float WavelengthMeters, float Depth);

/// <summary>Raccord ou rapiéçage : plaque de <c>LengthMeters</c> à partir de <c>StationMeters</c>, entre les décalages <c>MinOffsetMeters</c> et <c>MaxOffsetMeters</c> (gauche positif),
/// de hauteur signée <c>HeightMillimeters</c> (±20 mm), aux bords en marche lissée de <c>RampMeters</c> prise dans la plaque. <c>Placement</c> : « ribbons » (position lue des
/// rubans du circuit) ou « estimation » (tirée d'une graine) ; la hauteur est toujours une estimation.</summary>
public sealed record RoadProfilePatchDefinition(float StationMeters, float LengthMeters, float MinOffsetMeters, float MaxOffsetMeters, float HeightMillimeters,
    float RampMeters, string? Placement = null);

/// <summary>Contenu de <c>road_profile.json</c> (facultatif, voisin de <c>stage.json</c>). <c>Estimation</c> : amplitudes tirées d'une classe ISO 8608,
/// non mesurées sur la chaussée réelle. Sans <c>Lateral</c>, le relief couvre ±<c>HalfWidthMeters</c> (6 m par défaut) autour de l'axe. <c>Variation</c> et
/// <c>Patches</c> sont facultatifs : absents, ni modulation d'intensité ni raccord.</summary>
public sealed record RoadProfileDefinition(int SchemaVersion, bool Estimation, string? Source, int Seed, float? FadeMeters, float? TransitionMeters,
    float? HalfWidthMeters, RoadProfileLateralDefinition? Lateral, RoadProfileSectionDefinition[] Sections,
    RoadProfileVariationDefinition? Variation = null, RoadProfilePatchDefinition[]? Patches = null);

/// <summary>Piste qui porte un relief fin de chaussée.</summary>
public interface ITrackRoadProfile
{
    RoadProfileField? RoadProfile { get; }
}

/// <summary>
/// Relief fin de la chaussée, fonction de la seule position (station, décalage latéral) : somme d'ondes sinusoïdales (<see cref="RoadProfileWaves"/> : 8, 7, 6 et
/// 5 ondes par bande de longueur d'onde, nombres d'onde incommensurables, dérive lente de phase, amplitudes suivant la pente ISO 8608, RMS de bande conservé), d'amplitude lue par tronçon
/// et fondue entre tronçons, modulée lentement le long de la piste (<see cref="RoadProfileVariation"/>) puis augmentée de raccords et rapiéçages
/// (<see cref="RoadProfilePatches"/>). Il complète les longueurs d'onde que le maillage de contact ne contient pas.
/// <para>Chaque onde a un nombre d'onde latéral propre, tiré pour que la cohérence entre deux traces de roues décroisse de façon monotone avec l'écart
/// (≈ exp(−σ²d²/2), σ par bande) : presque égale aux grandes longueurs d'onde, proche de 0 sans lobe négatif marqué aux courtes. Sur une piste fermée les longueurs
/// d'onde sont ajustées pour que le profil se referme à la ligne d'arrivée. L'empreinte du pneu filtre chaque onde par un passe-bas rationnel qui approche
/// sinc(k·a) sur sa longueur (2a) et sa largeur (2w), et chaque plaque par sa moyenne exacte. Aucune allocation, aucun état : sûr entre fils et rejeu.</para>
/// </summary>
public sealed class RoadProfileField
{
    public const int BandCount = RoadProfileWaves.BandCount;
    private const float DefaultFadeMeters = 1f;
    private const float DefaultTransitionMeters = 60f;
    private const float DefaultHalfWidthMeters = 6f;
    private const float MaxAmplitudeMeters = .02f;

    private readonly float _fade;
    private readonly float _transition;
    private readonly float _length;
    private readonly float[] _from;
    private readonly float[] _to;
    private readonly float[] _amplitude;
    private readonly float[] _latStation;
    private readonly float[] _latMin;
    private readonly float[] _latMax;
    private readonly RoadProfileWaves _waves;
    private readonly RoadProfileVariation? _variation;
    private readonly RoadProfilePatches? _patches;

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

        _waves = new RoadProfileWaves(definition.Seed, _length, _to[^1]);
        if (definition.Variation is { } variation) _variation = new RoadProfileVariation(variation, definition.Seed, _length, _to[^1]);
        if (definition.Patches is { Length: > 0 } patches) _patches = new RoadProfilePatches(patches, _length, _to[^1]);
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

        int first = 0, second = 0;
        float variationWeight = 0f;
        _variation?.Locate(station, out first, out second, out variationWeight);

        double s = station;
        double o = offset;
        float height = 0f;
        for (int b = 0; b < BandCount; b++)
        {
            float amplitude = _amplitude[section * BandCount + b];
            if (other >= 0) amplitude += mix * (_amplitude[other * BandCount + b] - amplitude);
            if (amplitude < 1e-7f) continue;
            if (_variation is not null) amplitude *= _variation.Gain(b, first, second, variationWeight);
            height += amplitude * _waves.BandHeight(b, s, o, halfLength, halfWidth);
        }
        if (_patches is not null) height += _patches.Sample(station, offset, halfLength, halfWidth);
        heightMeters = weight * height;
        return true;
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
}
