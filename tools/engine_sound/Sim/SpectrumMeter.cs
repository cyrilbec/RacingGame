using System.Numerics;

namespace EngineSound.Sim;

/// <summary>Spectre d'un son sur une échelle logarithmique de fréquences, avec retombée freinée.</summary>
public sealed class SpectrumMeter
{
    public const int Columns = 120;
    public const double Low = 30, High = 8000, Floor = -84, Ceiling = -14;
    private const int Size = 4096;
    private static readonly double[] Window = Enumerable.Range(0, Size).Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / Size)).ToArray();
    private readonly Complex[] _bins = new Complex[Size];

    /// <summary>Niveau de chaque colonne, en dB.</summary>
    public double[] Level { get; } = Enumerable.Repeat(Floor, Columns).ToArray();
    /// <summary>Niveau efficace du dernier son lu.</summary>
    public double Rms { get; private set; }

    /// <summary>Fréquence la plus présente à l'oreille, qui entend moins bien les graves (pondération A).</summary>
    public double MainHz()
    {
        double best = double.MinValue, at = 0;
        for (int c = 0; c < Columns; c++)
        {
            double hz = Low * Math.Pow(High / Low, (c + .5) / Columns), f = hz * hz;
            double weight = 148693636 * f * f / ((f + 424.36) * Math.Sqrt((f + 11599.29) * (f + 544496.41)) * (f + 148693636));
            double level = Level[c] + 20 * Math.Log10(weight);
            if (level > best) (best, at) = (level, hz);
        }
        return at;
    }

    public void Clear()
    {
        Array.Fill(Level, Floor);
        Rms = 0;
    }

    public void Read(float[] sound)
    {
        int from = sound.Length - Size;
        double power = 0;
        for (int i = 0; i < Size; i++)
        {
            _bins[i] = sound[from + i] * Window[i];
            power += (double)sound[from + i] * sound[from + i];
        }
        Rms = Math.Sqrt(power / Size);
        Fft(_bins);
        double perHz = (double)Size / AudioOut.Rate;
        for (int c = 0; c < Columns; c++)
        {
            double a = Low * Math.Pow(High / Low, c / (double)Columns) * perHz, b = Low * Math.Pow(High / Low, (c + 1.0) / Columns) * perHz, peak = 0;
            if (b - a < 1)
            {
                // Dans les graves une colonne est plus fine qu'une raie : on interpole.
                int k = (int)a;
                double t = a - k;
                peak = _bins[k].Magnitude * (1 - t) + _bins[k + 1].Magnitude * t;
            }
            else
                for (int k = (int)a; k < b; k++) peak = Math.Max(peak, _bins[k].Magnitude);
            double db = 20 * Math.Log10(4 * peak / Size + 1e-9);
            Level[c] = Math.Max(Math.Clamp(db, Floor, Ceiling), Level[c] - 2.4);
        }
    }

    /// <summary>Transformée de Fourier rapide en place, sur une taille puissance de deux.</summary>
    private static void Fft(Complex[] x)
    {
        for (int i = 1, j = 0; i < x.Length; i++)
        {
            int bit = x.Length >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j |= bit;
            if (i < j) (x[i], x[j]) = (x[j], x[i]);
        }
        for (int length = 2; length <= x.Length; length <<= 1)
        {
            Complex turn = Complex.FromPolarCoordinates(1, -2 * Math.PI / length);
            for (int start = 0; start < x.Length; start += length)
            {
                Complex w = Complex.One;
                for (int k = start; k < start + length / 2; k++, w *= turn)
                {
                    Complex a = x[k], b = x[k + length / 2] * w;
                    (x[k], x[k + length / 2]) = (a + b, a - b);
                }
            }
        }
    }
}
