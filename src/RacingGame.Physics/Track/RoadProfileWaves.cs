namespace RacingGame.Physics.Track;

/// <summary>
/// Ondes du relief fin de chaussée : <see cref="WavesPerBand"/> sinusoïdes planes par bande de longueur d'onde, tirées de la graine.
/// <para>Chaque bande couvre une plage de nombres d'onde longitudinaux n (cycles/m), découpée en tranches de même largeur logarithmique ; une onde par
/// tranche, au nombre d'onde jitteré (incommensurable avec les autres : le relief ne se répète pas). La puissance de la tranche suit la pente ISO 8608,
/// densité G(n) ∝ n⁻², soit 1/n_bas − 1/n_haut, et les gains sont normalisés pour que Σ gain² / 2 = 1 : l'amplitude efficace (RMS) de la bande, lue dans
/// <c>road_profile.json</c>, est conservée exactement (somme de sinusoïdes de gain g : variance Σ g²/2). Le nombre d'onde latéral κ de chaque onde est tiré
/// d'une loi normale d'écart-type σ de la bande (quantiles stratifiés, permutés et signés) : la cohérence entre deux points distants de d en travers vaut
/// Σ p cos(κ d) / Σ p ≈ exp(−σ²d²/2), monotone, sans lobe négatif marqué, contrairement à deux ondes d'angle fixe. Parmi <see cref="Candidates"/> tirages, la
/// graine retient celui dont la cohérence s'écarte le moins de cette loi (et ne devient pas négative) sur 0,2 à 2,6 m d'écart.</para>
/// <para>Dérive de phase : chaque onde reçoit en plus un décalage de phase β·W(station), W interpolée (marche lissée) entre des nœuds aléatoires
/// espacés de 10, 30, 100 et 300 m selon la bande (≈ 10 fois sa plus grande longueur d'onde), β de 0,22 à 0,67 cycle et de signe tiré. Un sinus pur
/// se retrouve à l'identique à chaque période, ce que la dérive supprime (autocorrélation maximale par bande de 0,99 à ≈ 0,4 sur 2 km) sans toucher au RMS, à la
/// pente du spectre ni à la cohérence entre traces (la dérive ne dépend que de la station). La fréquence instantanée varie au plus d'environ 20 %.</para>
/// <para>Sur une piste fermée chaque nombre d'onde est ramené à un nombre entier de périodes sur le tour et les nœuds de dérive se referment. Aucun état,
/// aucune allocation à l'échantillonnage ; le sinus est un polynôme en virgule flottante simple (même résultat sur toute machine).</para>
/// </summary>
internal sealed class RoadProfileWaves
{
    public const int BandCount = 4;
    private const int Candidates = 256;
    private const double JitterLow = .15, JitterSpan = .70;
    private const int GridCount = 13;
    private const double GridStep = .2;

    private static readonly float[] BandMinWavelength = [.2f, 1f, 3f, 10f];
    private static readonly float[] BandMaxWavelength = [1f, 3f, 10f, 30f];
    private static readonly int[] WavesPerBand = [8, 7, 6, 5];
    /// <summary>Écart-type σ (rad/m) du nombre d'onde latéral par bande : cohérence visée à 1,6 m ≈ 0,02 / 0,15 / 0,6 / 0,99 (estimation, pas une mesure).</summary>
    private static readonly double[] LateralSigma = [1.75, 1.2, .63, .07];
    /// <summary>Espacement (m) des nœuds de dérive de phase par bande, et amplitude de dérive β = Lo + Span·U (cycles).</summary>
    private static readonly double[] DriftSpacing = [10, 30, 100, 300];
    private const double DriftBetaLow = .22, DriftBetaSpan = .45;

    private readonly int[] _start = new int[BandCount + 1];
    private readonly double[] _alongCycles;
    private readonly double[] _acrossCycles;
    private readonly double[] _phaseCycles;
    private readonly float[] _alongRadians;
    private readonly float[] _acrossRadians;
    private readonly float[] _gain;
    private readonly double[] _betaCycles;
    private readonly float[] _driftNodes;
    private readonly int[] _driftStart = new int[BandCount];
    private readonly int[] _driftCount = new int[BandCount];
    private readonly double[] _driftSpacing = new double[BandCount];
    private readonly bool _closed;

    public RoadProfileWaves(int seed, float loopLengthMeters, float trackEndMeters)
    {
        _closed = loopLengthMeters > 0f;
        int total = 0;
        for (int b = 0; b < BandCount; b++) { _start[b] = total; total += WavesPerBand[b]; }
        _start[BandCount] = total;
        _alongCycles = new double[total];
        _acrossCycles = new double[total];
        _phaseCycles = new double[total];
        _alongRadians = new float[total];
        _acrossRadians = new float[total];
        _gain = new float[total];
        _betaCycles = new double[total];

        ulong state = SplitMixSeed(seed);
        for (int b = 0; b < BandCount; b++)
        {
            int n = WavesPerBand[b];
            double nLow = 1.0 / BandMaxWavelength[b], nHigh = 1.0 / BandMinWavelength[b], ratio = nHigh / nLow;
            double[] frequency = new double[n], power = new double[n], phase = new double[n], best = new double[n], kappa = new double[n], z = new double[n];
            double powerSum = 0;
            for (int j = 0; j < n; j++)
            {
                double e0 = nLow * Math.Pow(ratio, (double)j / n), e1 = nLow * Math.Pow(ratio, (double)(j + 1) / n);
                frequency[j] = e0 + (JitterLow + JitterSpan * Uniform(ref state)) * (e1 - e0);
                power[j] = 1.0 / e0 - 1.0 / e1;
                powerSum += power[j];
            }
            for (int j = 0; j < n; j++) phase[j] = Uniform(ref state);

            double bestError = double.MaxValue;
            for (int c = 0; c < Candidates; c++)
            {
                for (int k = 0; k < n; k++) z[k] = NormalQuantile((k + Uniform(ref state)) / n);
                for (int i = n - 1; i > 0; i--)
                {
                    int r = (int)(Uniform(ref state) * (i + 1));
                    (z[i], z[r]) = (z[r], z[i]);
                }
                for (int k = 0; k < n; k++)
                {
                    if (Uniform(ref state) < .5) z[k] = -z[k];
                    kappa[k] = LateralSigma[b] * z[k];
                }
                double error = 0;
                for (int g = 1; g <= GridCount; g++)
                {
                    double d = g * GridStep, coherence = 0;
                    for (int j = 0; j < n; j++) coherence += power[j] * Math.Cos(kappa[j] * d);
                    coherence /= powerSum;
                    double target = Math.Exp(-.5 * LateralSigma[b] * LateralSigma[b] * d * d);
                    error += (coherence - target) * (coherence - target) + (coherence < 0 ? 4 * coherence * coherence : 0);
                }
                if (error < bestError) { bestError = error; Array.Copy(kappa, best, n); }
            }

            for (int j = 0; j < n; j++)
            {
                int index = _start[b] + j;
                double along = frequency[j];
                if (loopLengthMeters > 0f) along = Math.Max(1.0, Math.Round(along * loopLengthMeters)) / loopLengthMeters;
                _alongCycles[index] = along;
                _acrossCycles[index] = best[j] / (2.0 * Math.PI);
                _phaseCycles[index] = phase[j];
                _alongRadians[index] = (float)(2.0 * Math.PI * along);
                _acrossRadians[index] = (float)best[j];
                _gain[index] = (float)Math.Sqrt(2.0 * power[j] / powerSum);
            }
        }

        // Dérive de phase (tirée après toutes les ondes : leurs paramètres ne dépendent pas d'elle).
        int nodeTotal = 0;
        for (int b = 0; b < BandCount; b++)
        {
            if (_closed)
            {
                _driftCount[b] = Math.Max(2, (int)Math.Round(loopLengthMeters / DriftSpacing[b]));
                _driftSpacing[b] = loopLengthMeters / _driftCount[b];
            }
            else
            {
                _driftSpacing[b] = DriftSpacing[b];
                _driftCount[b] = (int)Math.Ceiling(Math.Max(trackEndMeters, 1f) / DriftSpacing[b]) + 2;
            }
            _driftStart[b] = nodeTotal;
            nodeTotal += _driftCount[b];
        }
        _driftNodes = new float[nodeTotal];
        for (int b = 0; b < BandCount; b++)
        {
            for (int i = _start[b]; i < _start[b + 1]; i++)
            {
                double beta = DriftBetaLow + DriftBetaSpan * Uniform(ref state);
                _betaCycles[i] = Uniform(ref state) < .5 ? -beta : beta;
            }
            for (int i = 0; i < _driftCount[b]; i++) _driftNodes[_driftStart[b] + i] = (float)(2.0 * Uniform(ref state) - 1.0);
        }
    }

    /// <summary>Somme des ondes de la bande, de RMS 1 sans empreinte (dérive de phase comprise), sous une empreinte de demi-longueur et demi-largeur données.</summary>
    public float BandHeight(int band, double station, double offset, float halfLength, float halfWidth)
    {
        double x = station / _driftSpacing[band];
        double cell = Math.Floor(x);
        float t = (float)(x - cell);
        float weight = t * t * (3f - 2f * t);
        int count = _driftCount[band], baseIndex = _driftStart[band], cellIndex = (int)cell, first, second;
        if (_closed)
        {
            first = ((cellIndex % count) + count) % count;
            second = first + 1 == count ? 0 : first + 1;
        }
        else
        {
            first = Math.Clamp(cellIndex, 0, count - 2);
            second = first + 1;
        }
        float a = _driftNodes[baseIndex + first], b = _driftNodes[baseIndex + second];
        double drift = a + weight * (b - a);

        float sum = 0f;
        for (int i = _start[band]; i < _start[band + 1]; i++)
        {
            float filter = Footprint(_alongRadians[i] * halfLength) * Footprint(_acrossRadians[i] * halfWidth);
            double cycles = station * _alongCycles[i] + offset * _acrossCycles[i] + _phaseCycles[i] + _betaCycles[i] * drift;
            sum += _gain[i] * filter * SinCycle((float)(cycles - Math.Floor(cycles)));
        }
        return sum;
    }

    /// <summary>Passe-bas rationnel de l'empreinte, 1/(1 + x²/6 + x⁴/120) avec x = k·demi-taille : même développement que sinc(x) à l'ordre 2.</summary>
    private static float Footprint(float x)
    {
        float x2 = x * x;
        return 1f / (1f + x2 * (1f / 6f) + x2 * x2 * (1f / 120f));
    }

    /// <summary>sin(2π·f) pour f dans [0, 1[ : repli sur [−¼, ¼] puis série de Taylor d'ordre 11 (erreur &lt; 1e-7), en virgule flottante simple.</summary>
    internal static float SinCycle(float f)
    {
        float t = f > .5f ? f - 1f : f;
        if (t > .25f) t = .5f - t;
        else if (t < -.25f) t = -.5f - t;
        float x = MathF.Tau * t, x2 = x * x;
        return x * (1f + x2 * (-1f / 6f + x2 * (1f / 120f + x2 * (-1f / 5040f + x2 * (1f / 362880f + x2 * (-1f / 39916800f))))));
    }

    /// <summary>Quantile de la loi normale centrée réduite (Abramowitz et Stegun 26.2.23, erreur &lt; 4,5e-4).</summary>
    private static double NormalQuantile(double p)
    {
        double q = Math.Clamp(p < .5 ? p : 1.0 - p, 1e-6, .5);
        double t = Math.Sqrt(-2.0 * Math.Log(q));
        double z = t - (2.515517 + t * (.802853 + t * .010328)) / (1.0 + t * (1.432788 + t * (.189269 + t * .001308)));
        return p < .5 ? -z : z;
    }

    internal static ulong SplitMixSeed(int seed) => (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x1234567UL;

    /// <summary>Tirage uniforme dans [0, 1[ (53 bits de splitmix64).</summary>
    internal static double Uniform(ref ulong state) => (SplitMix(ref state) >> 11) * (1.0 / (1UL << 53));

    private static ulong SplitMix(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
