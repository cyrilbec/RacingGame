namespace CarWorkshop;

/// <summary>Filtres et spectres des relevés.</summary>
public static class Signals
{
    /// <summary>Passe-bas sans retard (aller puis retour).</summary>
    public static float[] Smooth(float[] x, float cutoffHz, float rateHz)
    {
        float k = 1 - MathF.Exp(-2 * MathF.PI * cutoffHz / rateHz);
        float[] y = [.. x];
        for (int i = 1; i < y.Length; i++) y[i] = y[i - 1] + k * (x[i] - y[i - 1]);
        for (int i = y.Length - 2; i >= 0; i--) y[i] = y[i + 1] + k * (y[i] - y[i + 1]);
        return y;
    }

    /// <summary>Amplitude efficace par raie (Welch, fenêtres de Hann à moitié recouvertes), sans la moyenne. Le carré de chaque raie s'additionne.</summary>
    public static (float[] Rms, float StepHz) Spectrum(ReadOnlySpan<float> x, float rateHz, int size = 1024)
    {
        while (size > x.Length && size > 16) size /= 2;
        double[] power = new double[size / 2];
        if (x.Length < size) return (new float[size / 2], rateHz / size);
        double[] re = new double[size], im = new double[size];
        int windows = 0;
        for (int start = 0; start + size <= x.Length; start += size / 2, windows++)
        {
            double mean = 0;
            for (int i = 0; i < size; i++) mean += x[start + i] / (double)size;
            for (int i = 0; i < size; i++) (re[i], im[i]) = ((x[start + i] - mean) * (.5 - .5 * Math.Cos(2 * Math.PI * i / size)), 0);
            Transform(re, im);
            // 8/3 : puissance perdue par la fenêtre de Hann ; 2 : fréquences négatives.
            for (int i = 1; i < size / 2; i++) power[i] += (re[i] * re[i] + im[i] * im[i]) * 2 * 8 / 3 / ((double)size * size);
        }
        return ([.. power.Select(p => (float)Math.Sqrt(p / windows))], rateHz / size);
    }

    public static float Band((float[] Rms, float StepHz) spectrum, float from, float to)
    {
        double sum = 0;
        for (int i = 1; i < spectrum.Rms.Length; i++)
            if (i * spectrum.StepHz >= from && i * spectrum.StepHz < to) sum += spectrum.Rms[i] * (double)spectrum.Rms[i];
        return (float)Math.Sqrt(sum);
    }

    /// <summary>Raie la plus forte au-dessus d'une fréquence.</summary>
    public static float Peak((float[] Rms, float StepHz) spectrum, float from)
    {
        int best = 0;
        for (int i = 1; i < spectrum.Rms.Length; i++)
            if (i * spectrum.StepHz >= from && (best == 0 || spectrum.Rms[i] > spectrum.Rms[best])) best = i;
        return best * spectrum.StepHz;
    }

    /// <summary>Droite des moindres carrés : pente et ordonnée à l'origine.</summary>
    public static (double Slope, double Offset) Line(IEnumerable<(float X, float Y)> points)
    {
        double n = 0, sx = 0, sy = 0, sxx = 0, sxy = 0;
        foreach (var (x, y) in points) (n, sx, sy, sxx, sxy) = (n + 1, sx + x, sy + y, sxx + (double)x * x, sxy + (double)x * y);
        double slope = (n * sxy - sx * sy) / (n * sxx - sx * sx);
        return (slope, (sy - slope * sx) / n);
    }

    private static void Transform(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (re[i], re[j], im[i], im[j]) = (re[j], re[i], im[j], im[i]);
        }
        for (int length = 2; length <= n; length <<= 1)
        {
            double angle = -2 * Math.PI / length;
            for (int k = 0; k < length / 2; k++)
            {
                (double s, double c) = Math.SinCos(angle * k);
                for (int i = k; i < n; i += length)
                {
                    int o = i + length / 2;
                    double r = re[o] * c - im[o] * s, m = re[o] * s + im[o] * c;
                    (re[o], im[o], re[i], im[i]) = (re[i] - r, im[i] - m, re[i] + r, im[i] + m);
                }
            }
        }
    }
}
