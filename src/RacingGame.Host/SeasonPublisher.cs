using RacingGame.Host.Features;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>
/// Saison de la végétation publiée dans <see cref="FrameView.Season"/> (version 20). Mode 1 seulement si le ciel est en mode Date,
/// l'option « Selon la date » et l'effet « Végétation saisonnière » sont actifs ; sinon les valeurs du mode 0.
/// Recalculée une fois par jour local (jour fourni par <see cref="DayNumberSource"/>), jamais à chaque image.
/// </summary>
internal sealed class SeasonPublisher : IHostFeature, IResettableFeature
{
    public string Name => "seasons";

    private const int MaxSpecies = SeasonView.MaxSpecies;

    /// <summary>Jour local courant du circuit (<c>DateOnly.DayNumber</c>), fourni par le ciel de l'hôte.</summary>
    public Func<int> DayNumberSource { get; set; } = () => 0;

    private SpeciesPhenology?[] _species = [];
    private double[]? _grass;
    private double _latitudeDeg;
    private bool _enabled;
    private SeasonView _published = Today;
    private int _day = int.MinValue;

    /// <summary>
    /// Réglage lu au départ de la séance. <paramref name="speciesIds"/> : ordre de <c>species.json</c> ; les décalages et remplacements de
    /// <paramref name="season"/> sont appliqués une fois ici. Sans site, sans table de phénologie ou désactivé : mode 0.
    /// </summary>
    public void Configure(SiteInfo? site, SiteSeasonInfo? season, IReadOnlyList<string> speciesIds,
        IReadOnlyDictionary<string, SpeciesPhenology>? phenology, bool enabled)
    {
        _enabled = enabled && site is not null && phenology is not null;
        _day = int.MinValue;
        _published = Today;
        _latitudeDeg = site?.LatitudeDeg ?? 0;
        _grass = season?.GrassGreen01;
        _species = new SpeciesPhenology?[Math.Min(speciesIds.Count, MaxSpecies)];
        if (!_enabled) return;
        for (int i = 0; i < _species.Length; i++)
        {
            if (!phenology!.TryGetValue(speciesIds[i], out SpeciesPhenology p)) continue;
            if (season is not null)
            {
                if (season.Overrides.TryGetValue(speciesIds[i], out SpeciesOverride o)) p = p with { Habit = o.Habit ?? p.Habit, MinLeaf = o.MinLeaf ?? p.MinLeaf };
                p = Shifted(p, (int)Math.Round(season.SpringShiftDays), (int)Math.Round(season.AutumnShiftDays));
            }
            _species[i] = p;
        }
    }

    public void Reset() => _day = int.MinValue;

    public void Publish(in FrameContext context, ref FrameView view)
    {
        if (!_enabled || view.Sky.Mode != 1)
        {
            view.Season = Today;
            return;
        }
        int day = DayNumberSource();
        if (day != _day)
        {
            _day = day;
            Compute(day);
        }
        view.Season = _published;
    }

    private void Compute(int dayNumber)
    {
        double doy = DateOnly.FromDayNumber(dayNumber).DayOfYear;
        SeasonView s = default;
        s.Mode = 1;
        s.GrassGreen01 = _grass is null ? 1f : (float)Math.Clamp(SeasonModel.GrassGreen(_grass, doy), 0, 1);
        for (int i = 0; i < MaxSpecies; i++)
        {
            if (i < _species.Length && _species[i] is { } p)
            {
                s.Leaf[i] = Quantize(SeasonModel.Leaf(p, doy, _latitudeDeg));
                s.Autumn[i] = Quantize(SeasonModel.Autumn(p, doy, _latitudeDeg));
                s.Bloom[i] = Quantize(SeasonModel.Bloom(p, doy, _latitudeDeg));
                s.SpringFlush[i] = Quantize(SeasonModel.SpringFlush(p, doy, _latitudeDeg));
            }
            else s.Leaf[i] = 255;
        }
        _published = s;
    }

    private static byte Quantize(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

    private static SpeciesPhenology Shifted(in SpeciesPhenology p, int spring, int autumn) => p with
    {
        BudBreakDoy = p.BudBreakDoy + spring, FullLeafDoy = p.FullLeafDoy + spring,
        BloomStartDoy = p.BloomStartDoy + spring, BloomPeakDoy = p.BloomPeakDoy + spring, BloomEndDoy = p.BloomEndDoy + spring,
        SpringFlushStartDoy = p.SpringFlushStartDoy + spring, SpringFlushEndDoy = p.SpringFlushEndDoy + spring,
        ColorStartDoy = p.ColorStartDoy + autumn, ColorPeakDoy = p.ColorPeakDoy + autumn, LeafFallEndDoy = p.LeafFallEndDoy + autumn,
    };

    /// <summary>Valeurs du mode 0 : végétation d'aujourd'hui.</summary>
    public static SeasonView Today
    {
        get
        {
            SeasonView s = default;
            s.GrassGreen01 = 1f;
            for (int i = 0; i < MaxSpecies; i++) s.Leaf[i] = 255;
            return s;
        }
    }
}
