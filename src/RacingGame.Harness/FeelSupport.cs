using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>Sortie console des bancs avalée pendant un relevé ; compte les relevés simultanés (voitures en parallèle) pour ne restaurer la console qu'à la dernière sortie.</summary>
internal sealed class QuietConsole : IDisposable
{
    private static readonly object Gate = new();
    private static int _depth;
    private static TextWriter? _saved;

    private QuietConsole() { }

    public static QuietConsole Enter()
    {
        lock (Gate)
        {
            if (_depth++ == 0)
            {
                _saved = Console.Out;
                Console.SetOut(TextWriter.Null);
            }
        }
        return new QuietConsole();
    }

    public void Dispose()
    {
        lock (Gate)
        {
            if (--_depth != 0 || _saved is null) return;
            Console.SetOut(_saved);
            _saved = null;
        }
    }
}

/// <summary>Contenu fréquentiel d'un signal échantillonné à 1 000 Hz : transformée de Fourier radix 2 fenêtrée (Hann), puissance par bande par Parseval.</summary>
internal static class FeelSpectrum
{
    /// <summary>Valeur efficace (même unité que le signal) du contenu dans chaque bande <c>[edges[i], edges[i+1])</c> en Hz ; la moyenne est retirée, la longueur doit être une puissance de 2.</summary>
    public static float[] BandRms(ReadOnlySpan<float> signal, int sampleRate, ReadOnlySpan<float> edges)
    {
        int n = signal.Length;
        if (n < 8 || (n & (n - 1)) != 0) throw new ArgumentException("la longueur du signal doit être une puissance de 2");
        double[] power = Power(signal, out double windowEnergy);
        float[] result = new float[edges.Length - 1];
        for (int band = 0; band < result.Length; band++)
        {
            double sum = 0;
            for (int k = 1; k < n / 2; k++)
            {
                double frequency = (double)k * sampleRate / n;
                if (frequency >= edges[band] && frequency < edges[band + 1]) sum += power[k];
            }
            result[band] = (float)Math.Sqrt(2 * sum / (n * windowEnergy));
        }
        return result;
    }

    /// <summary>Fréquence (Hz) de la raie la plus forte entre <paramref name="low"/> et <paramref name="high"/>, et valeur efficace du contenu de la bande.</summary>
    public static (float Hertz, float Rms) Dominant(ReadOnlySpan<float> signal, int sampleRate, float low, float high)
    {
        int n = signal.Length;
        double[] power = Power(signal, out double windowEnergy);
        int best = -1;
        double sum = 0;
        for (int k = 1; k < n / 2; k++)
        {
            double frequency = (double)k * sampleRate / n;
            if (frequency < low || frequency >= high) continue;
            sum += power[k];
            if (best < 0 || power[k] > power[best]) best = k;
        }
        return best < 0 ? (float.NaN, 0f) : ((float)((double)best * sampleRate / n), (float)Math.Sqrt(2 * sum / (n * windowEnergy)));
    }

    private static double[] Power(ReadOnlySpan<float> signal, out double windowEnergy)
    {
        int n = signal.Length;
        double mean = 0;
        foreach (float value in signal) mean += value;
        mean /= n;
        double[] re = new double[n], im = new double[n];
        windowEnergy = 0;
        for (int i = 0; i < n; i++)
        {
            double w = .5 - .5 * Math.Cos(2 * Math.PI * i / n);
            re[i] = (signal[i] - mean) * w;
            windowEnergy += w * w;
        }
        Fft(re, im);
        double[] power = new double[n / 2];
        for (int k = 0; k < power.Length; k++) power[k] = re[k] * re[k] + im[k] * im[k];
        return power;
    }

    private static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i >= j) continue;
            (re[i], re[j]) = (re[j], re[i]);
            (im[i], im[j]) = (im[j], im[i]);
        }
        for (int length = 2; length <= n; length <<= 1)
        {
            double angle = -2 * Math.PI / length, wr = Math.Cos(angle), wi = Math.Sin(angle);
            for (int start = 0; start < n; start += length)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < length / 2; k++)
                {
                    int a = start + k, b = a + length / 2;
                    double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                    (cr, ci) = (cr * wr - ci * wi, cr * wi + ci * wr);
                }
            }
        }
    }
}

public sealed partial class FfbPhysicsScenarios
{
    /// <summary>Mêmes spécifications sans carrossage (réglage de garage à 0), pour <c>CAMBER_KERB</c> ; nul : la mesure est « non mesurée ».</summary>
    internal VehicleSpecs? StraightCamberVehicle { get; init; }

    private sealed partial class Trial
    {
        private readonly VehicleSpecs _specs;

        /// <summary>
        /// Lancement jusqu'à <paramref name="targetSpeed"/> avec le rapport demandé, comme <see cref="Accelerate"/> ; une voiture qui cale ou ne démarre pas dans ce rapport
        /// (moins de 2 m/s après 3 s à pleins gaz) repart par rapports successifs (<see cref="AccelerateStaged"/>), et à défaut est placée à la vitesse voulue (<see cref="SeedSpeed"/>).
        /// </summary>
        public void Launch(float targetSpeed, float timeoutSeconds, int gear)
        {
            for (int tick = 0; tick < _hz / 2; tick++) Step(new DriverInputs { RequestedGear = gear, Brake = .65f });
            int probe = 3 * _hz, total = (int)MathF.Ceiling(timeoutSeconds * _hz);
            for (int tick = 0; tick < total; tick++)
            {
                Step(new DriverInputs { RequestedGear = gear, Throttle = .68f });
                if (Speed >= targetSpeed) return;
                if (tick != probe || Speed >= 2f) continue;
                Reset("lancement_etage");
                try { AccelerateStaged(targetSpeed, gear, timeoutSeconds); }
                catch (InvalidOperationException) { SeedSpeed(targetSpeed, gear, 2f); }
                return;
            }
            throw new InvalidOperationException($"La vitesse de {targetSpeed:F1} m/s n’est pas atteinte ({Speed:F2} m/s après {timeoutSeconds:F0} s).");
        }

        /// <summary>Remise à zéro puis voiture posée à <paramref name="speed"/> en ligne droite (roues lancées à la vitesse), <paramref name="settleSeconds"/> de régulation avant de rendre la main.</summary>
        public void SeedSpeed(float speed, int gear, float settleSeconds)
        {
            Reset("pose_vitesse");
            AeroScenarios.Seed(_solver, _specs, _spawn, new Vector3(speed, 0f, 0f));
            for (int tick = 0; tick < (int)(settleSeconds * _hz); tick++)
                Step(new DriverInputs { RequestedGear = gear, Throttle = Math.Clamp(.3f + .3f * (speed - Speed), 0f, 1f) });
        }

        /// <summary>Un pas du solveur et la lecture de la télémétrie, sans le processeur de retour de force : durée en ticks de <see cref="System.Diagnostics.Stopwatch"/>.</summary>
        public long StepTimed(in DriverInputs command)
        {
            InfoTimingBench timer = InfoTimingBench.Start();
            Frame = _solver.Step(_dt, in command);
            Telemetry = _solver.ReadTelemetry();
            long ticks = timer.Ticks;
            Command = command;
            _tick++;
            _time += _dt;
            return ticks;
        }
    }
}
