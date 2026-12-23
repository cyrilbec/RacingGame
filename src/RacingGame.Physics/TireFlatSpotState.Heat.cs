namespace RacingGame.Physics;

using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

/// <summary>
/// Effets locaux d'un plat profond : le profil de rayon sous l'empreinte (répartition de la pression et longueur d'empreinte) et la chaleur
/// retenue par la gomme amincie. La chaleur d'un plat vient de l'énergie de glissement du modèle thermique existant : la part détournée
/// (<c>profondeur / profondeur maximale</c> de la case) en est retirée avant l'intégration des couches, puis rendue aux masses de bande ou perdue à l'air,
/// jamais comptée deux fois. Sans plat de profondeur utile (<see cref="LocalDepthMeters"/>), rien de tout cela ne s'exécute.
/// </summary>
public sealed partial class TireFlatSpotState
{
    /// <summary>Profondeur (m) à partir de laquelle un plat agit sur l'empreinte et la chaleur : 0,02 mm, soit moins de 0,5 % de l'écrasement d'une roue chargée.</summary>
    internal const float LocalDepthMeters = 2e-5f;
    /// <summary>Capacité thermique résiduelle (part de la capacité d'une case) d'une case dont toute la gomme utile est partie : estimation de simulation.</summary>
    internal const float MinimumThickness = .25f;
    /// <summary>Surchauffe retenue pour l'adhérence (K) : au-delà, la loi de température est déjà à son plancher.</summary>
    internal const float MaxGripExcessC = 150f;
    // Chaleur sous plat (J) par case, surchauffe (°C) de chaque case et son intégrale cumulée (°C·rad) ; reconstruites à chaque pas de chaleur.
    private readonly float[] _depthCache = new float[4];
    private readonly float[] _heatJ = new float[4 * Bins];
    private readonly float[] _excessC = new float[4 * Bins];
    private readonly float[] _excessCumulative = new float[4 * (Bins + 1)];
    private readonly bool[] _heatLive = new bool[4];

    private void ResetHeat()
    {
        Array.Clear(_depthCache);
        Array.Clear(_heatJ);
        Array.Clear(_excessC);
        Array.Clear(_excessCumulative);
        Array.Clear(_heatLive);
    }

    private void SaveHeat(ref StateWriter w)
    {
        w.WriteArray(_depthCache); w.WriteArray(_heatJ); w.WriteArray(_excessC); w.WriteArray(_excessCumulative); w.WriteArray(_heatLive);
    }

    private void LoadHeat(ref StateReader r)
    {
        r.ReadArray(_depthCache); r.ReadArray(_heatJ); r.ReadArray(_excessC); r.ReadArray(_excessCumulative); r.ReadArray(_heatLive);
    }

    /// <summary>Profondeur du plat le plus creux de la roue (m) au dernier relevé du profil ; 0 sans plat. Le coût d'un accès est celui d'une lecture.</summary>
    internal float LocalDepth(int wheel) => _active[wheel] ? _depthCache[wheel] : 0f;

    /// <summary>Vrai si le plat de la roue est assez profond pour agir sur l'empreinte et la chaleur.</summary>
    internal bool IsLocalActive(int wheel) => _active[wheel] && _depthCache[wheel] >= LocalDepthMeters;

    /// <summary>Surchauffe (°C) de la case sous l'angle matière donné (lecture pour les essais et la télémétrie).</summary>
    internal float ExcessCelsius(int wheel, float angleRad) =>
        _excessC[wheel * Bins + Math.Min((int)(Wrap(angleRad) * InverseBinWidth), Bins - 1)];

    /// <summary>Chaleur retenue par les cases de la roue (J).</summary>
    internal double StoredHeatJoules(int wheel)
    {
        double total = 0d;
        for (int i = 0; i < Bins; i++) total += _heatJ[wheel * Bins + i];
        return total;
    }

    /// <summary>
    /// Échantillonne le profil sous l'empreinte pour la brosse : pour chaque élément <c>i</c> (position <c>xi[i]</c> dans [-1, 1], + vers l'avant), l'excès de
    /// rayon par rapport à la moyenne de l'empreinte (<paramref name="relief"/>, m, + = moins de déficit que la moyenne, donc plus chargé) et la surchauffe
    /// (<paramref name="excessC"/>, °C). Chaque valeur est moyennée sur l'arc que l'élément balaie pendant le pas (<c>|spinFrom - spinTo|</c> plus son
    /// propre angle), pas sur un point : à 300 km/h et 1 000 Hz la roue avance de 0,25 rad par pas, plus que deux cases de 0,098 rad, aucune ne peut être sautée.
    /// Le matériau à l'abscisse <c>x</c> de l'empreinte a pour angle matière celui du centre moins <c>x / R</c> (le bord d'attaque arrive le premier au centre).
    /// Renvoie faux, sorties intactes, quand le plat n'est pas assez profond.
    /// </summary>
    internal bool SampleElements(int wheel, float spinFrom, float spinTo, float meanDeficit, float halfFootprintRad, ReadOnlySpan<double> xi, int count,
        Span<double> relief, Span<double> excessC)
    {
        if (!IsLocalActive(wheel) || !(halfFootprintRad > 0f)) return false;
        double middle = .5 * ((double)spinFrom + spinTo), halfSweep = .5 * Math.Abs((double)spinFrom - spinTo), element = (double)halfFootprintRad / count;
        if (!ArcTouchesFlat(wheel, middle, halfSweep + halfFootprintRad + element)) return false;
        for (int i = 0; i < count; i++)
        {
            double centre = middle - xi[i] * halfFootprintRad;
            relief[i] = meanDeficit - MeanDeficit(wheel, centre - halfSweep, centre + halfSweep, element);
            excessC[i] = _heatLive[wheel] ? MeanExcess(wheel, centre - halfSweep - element, centre + halfSweep + element) : 0d;
        }
        return true;
    }

    /// <summary>Profondeur (m) sous laquelle une case est tenue pour sans plat : 0,2 µm, un dixième du seuil d'action, bien au-dessus des dépôts de roulage en attente de normalisation.</summary>
    private const float FlatFloorMeters = 2e-7f;

    // Faux quand l'arc [centre - demi, centre + demi] ne recouvre que des cases sans plat : le relief et la surchauffe y sont nuls, rien à lire élément par élément.
    private bool ArcTouchesFlat(int wheel, double centre, double half)
    {
        if (2.0 * half >= 2.0 * Math.PI) return true;
        double lo = Wrap(centre - half);
        int first = (int)(lo * InverseBinWidth), last = (int)((lo + 2.0 * half) * InverseBinWidth), start = wheel * Bins;
        for (int b = first; b <= last; b++)
            if (_profileMeters[start + (b >= Bins ? b - Bins : b)] > FlatFloorMeters) return true;
        return false;
    }

    // Moyenne de la surchauffe sur l'arc [fromRad, toRad] (tour complet : moyenne de la roue).
    private double MeanExcess(int wheel, double fromRad, double toRad)
    {
        double length = toRad - fromRad;
        int cumulativeStart = wheel * (Bins + 1);
        if (length >= 2.0 * Math.PI) return _excessCumulative[cumulativeStart + Bins] / (2.0 * Math.PI);
        double lo = Wrap(fromRad);
        if (length < 1e-9) return _excessC[wheel * Bins + Math.Min((int)(lo * InverseBinWidth), Bins - 1)];
        double hi = lo + length, integral;
        if (hi <= 2.0 * Math.PI) integral = ExcessAntiderivative(wheel, hi) - ExcessAntiderivative(wheel, lo);
        else integral = ExcessAntiderivative(wheel, 2.0 * Math.PI) - ExcessAntiderivative(wheel, lo) + ExcessAntiderivative(wheel, hi - 2.0 * Math.PI);
        return integral / length;
    }

    private double ExcessAntiderivative(int wheel, double angle)
    {
        int bin = Math.Min((int)(angle * InverseBinWidth), Bins - 1);
        return _excessCumulative[wheel * (Bins + 1) + bin] + _excessC[wheel * Bins + bin] * (angle - bin * BinWidth);
    }

    /// <summary>
    /// Pas de chaleur d'une roue sur la durée <paramref name="dt"/> de la sous-cadence. <paramref name="slipHeatJoules"/> est la chaleur de glissement que le
    /// modèle thermique donnerait à la bande ; la part <c>profondeur / profondeurMax</c> de chaque case balayée (arc de <paramref name="fromRad"/> à
    /// <paramref name="toRad"/> élargi de la demi-empreinte, comme le dépôt d'usure) est détournée vers la case, qui la garde dans une gomme plus mince
    /// (capacité réduite jusqu'à <see cref="MinimumThickness"/>). Chaque case cède ensuite sa chaleur à la masse de bande
    /// (<paramref name="surfaceToBulkWPerC"/> / 64) et à l'air (<paramref name="surfaceToAirWPerC"/> / 64), en solution exacte du pas (stable pour tout dt).
    /// Renvoie l'énergie détournée du modèle thermique (J) ; la chaleur rendue à la masse et celle perdue à l'air sont sorties :
    /// <c>détourné + stock avant = stock après + masse + air</c> à l'arrondi flottant près.
    /// </summary>
    internal float StepHeat(int wheel, double dt, float fromRad, float toRad, float halfPatchRad, float slipHeatJoules, float surfaceCapacityJPerC,
        float surfaceToBulkWPerC, float surfaceToAirWPerC, float maxDepthMm, out float toBulkJoules, out float toAirJoules)
    {
        toBulkJoules = 0f;
        toAirJoules = 0f;
        int start = wheel * Bins;
        float diverted = 0f;
        Span<float> intake = stackalloc float[Bins];
        float maxDepth = maxDepthMm * 1e-3f;
        if (slipHeatJoules > 0f && maxDepth > 0f && halfPatchRad > 0f)
        {
            if (toRad < fromRad) (fromRad, toRad) = (toRad, fromRad);
            double width = (double)toRad - fromRad + 2.0 * halfPatchRad;
            if (width < 2.0 * Math.PI)
            {
                double lo = Wrap((double)fromRad - halfPatchRad), hi = lo + width;
                int first = (int)(lo * InverseBinWidth), last = (int)(hi * InverseBinWidth);
                for (int b = first; b <= last; b++)
                {
                    double binLo = b * BinWidth, overlap = Math.Min(hi, binLo + BinWidth) - Math.Max(lo, binLo);
                    if (overlap <= 0.0) continue;
                    int bin = b >= Bins ? b - Bins : b;
                    float thinned = MathF.Min(1f, _profileMeters[start + bin] / maxDepth);
                    float share = (float)(slipHeatJoules * overlap / width) * thinned;
                    intake[bin] += share;
                    diverted += share;
                }
            }
        }
        float bulkConductance = surfaceToBulkWPerC / Bins, airConductance = surfaceToAirWPerC / Bins, conductance = bulkConductance + airConductance;
        double cumulative = 0d;
        bool live = false;
        int cumulativeStart = wheel * (Bins + 1);
        _excessCumulative[cumulativeStart] = 0f;
        for (int i = 0; i < Bins; i++)
        {
            float stored = _heatJ[start + i], added = intake[i];
            float excess = 0f;
            if (stored > 0f || added > 0f)
            {
                float thinned = maxDepth > 0f ? MathF.Min(1f, _profileMeters[start + i] / maxDepth) : 0f;
                double capacity = surfaceCapacityJPerC / Bins * MathF.Max(MinimumThickness, 1f - (1f - MinimumThickness) * thinned);
                double x = conductance * dt / capacity, decay = Math.Exp(-x);
                // Apport constant sur dt, stock initial : Q' = Q e^-x + E (1 - e^-x) / x ; ce qui manque a été cédé, à la masse et à l'air au prorata des conductances.
                double next = stored * decay + (x > 1e-9 ? added * (1d - decay) / x : added);
                if (next < 1e-3) next = 0d;
                double given = (double)stored + added - next;
                double toBulk = conductance > 0f ? given * bulkConductance / conductance : 0d;
                toBulkJoules += (float)toBulk;
                toAirJoules += (float)(given - toBulk);
                _heatJ[start + i] = (float)next;
                excess = (float)(next / capacity);
                live |= next > 0d;
            }
            _excessC[start + i] = excess;
            cumulative += excess * BinWidth;
            _excessCumulative[cumulativeStart + i + 1] = (float)cumulative;
        }
        _heatLive[wheel] = live;
        return diverted;
    }
}
