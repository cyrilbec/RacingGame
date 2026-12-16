using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Physics.Configuration;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;

namespace RacingGame.DevTools;

/// <summary>Lecture du journal rF2 (table CSV, choix du tour) et trajectoire de référence de <see cref="Rf2JournalReplay"/>.</summary>
internal static partial class Rf2JournalReplay
{
    private sealed class Table(Dictionary<string, double[]> columns, int rows)
    {
        public int Rows { get; } = rows;
        public double[] this[string name] => columns.TryGetValue(name, out double[]? values) ? values : throw new KeyNotFoundException($"Colonne absente du journal : {name}.");

        public static Table Read(string path)
        {
            using StreamReader reader = File.OpenText(path);
            string[] header = (reader.ReadLine() ?? throw new InvalidDataException("Journal vide.")).Split(',');
            List<double[]> rows = [];
            for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
            {
                string[] cells = line.Split(',');
                if (cells.Length != header.Length) continue;
                double[] row = new double[cells.Length];
                for (int i = 0; i < row.Length; i++)
                    row[i] = double.TryParse(cells[i], NumberStyles.Float, C, out double value) ? value : double.NaN;
                rows.Add(row);
            }
            Dictionary<string, double[]> columns = new(StringComparer.Ordinal);
            for (int c = 0; c < header.Length; c++)
            {
                double[] values = new double[rows.Count];
                for (int r = 0; r < values.Length; r++) values[r] = rows[r][c];
                columns[header[c]] = values;
            }
            return new Table(columns, rows.Count);
        }
    }

    /// <summary>Le tour demandé ; sinon le plus rapide des tours complets : ni le premier tour du journal (démarré en cours de route), ni le dernier (coupé), boucle fermée à moins de 20 m, durée dans ±15 % de la médiane.</summary>
    private static (int Lap, int From, int To) ChooseLap(Table table, int? requested)
    {
        double[] lap = table["tour"], time = table["t_s"], x = table["pos_x_m"], z = table["pos_z_m"];
        List<(int Lap, int From, int To, double Seconds)> laps = [];
        int start = 0;
        for (int i = 1; i <= table.Rows; i++)
        {
            if (i < table.Rows && lap[i] == lap[start]) continue;
            laps.Add(((int)lap[start], start, i - 1, time[i - 1] - time[start]));
            start = i;
        }
        if (requested is { } number)
        {
            foreach (var l in laps) if (l.Lap == number) return (l.Lap, l.From, l.To);
            throw new ArgumentException($"Tour {number} absent du journal.");
        }
        List<(int Lap, int From, int To, double Seconds)> candidates = [];
        for (int k = 0; k < laps.Count; k++)
        {
            var l = laps[k];
            bool inner = l.From > 0 && k < laps.Count - 1 && l.To - l.From > 500;
            double gap = Math.Sqrt(Math.Pow(x[l.From] - x[l.To], 2) + Math.Pow(z[l.From] - z[l.To], 2));
            if (inner && gap < 20) candidates.Add(l);
        }
        if (candidates.Count == 0) throw new InvalidDataException("Aucun tour complet dans le journal.");
        double median = candidates.Select(l => l.Seconds).OrderBy(v => v).ElementAt(candidates.Count / 2);
        var best = candidates.Where(l => Math.Abs(l.Seconds - median) <= .15 * median).OrderBy(l => l.Seconds).First();
        return (best.Lap, best.From, best.To);
    }

    // ---- référence -------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Tour rF2 rééchantillonné par abscisse curviligne, s = 0 au point le plus lent. Tous les tableaux ont N points cycliques, au pas Ds.</summary>
    private sealed class Reference
    {
        public int N, Sign;
        public double Ds, Length, LapSeconds;
        public double[] X = [], Y = [], Psi = [], Kappa = [], V = [], Gear = [], Throttle = [], Brake = [], Time = [];

        public static Reference Build(Table table, int from, int to)
        {
            double[] tx = table["pos_x_m"], tz = table["pos_z_m"], tv = table["vitesse_kmh"], tg = table["rapport"], tgaz = table["gaz"], tbrake = table["frein"], tt = table["t_s"], tw = table["angle_volant_deg"];
            List<int> keep = [from];
            for (int i = from + 1; i <= to; i++)
            {
                int last = keep[^1];
                if (Math.Sqrt(Math.Pow(tx[i] - tx[last], 2) + Math.Pow(tz[i] - tz[last], 2)) >= .02) keep.Add(i);
            }
            int n = keep.Count;
            double[] px = keep.Select(i => tx[i]).ToArray(), pz = keep.Select(i => tz[i]).ToArray(), steer = keep.Select(i => tw[i]).ToArray();
            double lapSeconds = tt[to] - tt[from] + MedianStep(tt, from, to);

            // Sens : corrélation entre l'angle volant et la rotation locale (produit vectoriel sur ±5 points, plan (x, z)).
            double sxy = 0, sxx = 0, syy = 0;
            for (int i = 5; i < n - 5; i++)
            {
                double c = (px[i] - px[i - 5]) * (pz[i + 5] - pz[i]) - (pz[i] - pz[i - 5]) * (px[i + 5] - px[i]);
                sxy += steer[i] * c; sxx += steer[i] * steer[i]; syy += c * c;
            }
            int sign = sxy / Math.Sqrt(sxx * syy + 1e-30) < 0 ? 1 : -1;

            int slow = 0;
            for (int i = 1; i < n; i++) if (tv[keep[i]] < tv[keep[slow]]) slow = i;
            // Points tournés pour partir du plus lent, fermés par le premier ; temps relatif au point lent.
            double[] rx = new double[n + 1], ry = new double[n + 1], rs = new double[n + 1], rv = new double[n + 1], rg = new double[n + 1], rgaz = new double[n + 1], rb = new double[n + 1], rt = new double[n + 1];
            for (int j = 0; j <= n; j++)
            {
                int k = (slow + j) % n, src = keep[k];
                rx[j] = px[k]; ry[j] = sign * pz[k];
                rv[j] = tv[src] / 3.6; rg[j] = tg[src]; rgaz[j] = tgaz[src]; rb[j] = tbrake[src];
                rt[j] = tt[src] - tt[keep[slow]] + (k < slow ? lapSeconds : 0d);
                if (j == n) rt[j] = lapSeconds;
            }
            // Raccord de la ligne d'arrivée : le dernier point du tour n'est pas dans le prolongement du premier (la voiture ne passe pas deux fois au même endroit,
            // quelques mètres d'écart). Le décalage g entre le premier point et le point suivant le dernier, extrapolé, est résorbé sur les 100 m qui précèdent (lissage en S).
            int wrap = n - slow;
            if (wrap > 1 && wrap < n)
            {
                double gx = rx[wrap] - (2 * rx[wrap - 1] - rx[wrap - 2]), gy = ry[wrap] - (2 * ry[wrap - 1] - ry[wrap - 2]);
                double travelled = 0;
                for (int j = wrap - 1; j >= 0 && travelled < BlendMeters; j--)
                {
                    double u = 1 - travelled / BlendMeters, w = u * u * (3 - 2 * u);
                    rx[j] += gx * w; ry[j] += gy * w;
                    if (j > 0) travelled += Math.Sqrt(Math.Pow(px[(slow + j) % n] - px[(slow + j - 1) % n], 2) + Math.Pow(pz[(slow + j) % n] - pz[(slow + j - 1) % n], 2));
                }
            }
            for (int j = 1; j <= n; j++) rs[j] = rs[j - 1] + Math.Sqrt(Math.Pow(rx[j] - rx[j - 1], 2) + Math.Pow(ry[j] - ry[j - 1], 2));
            double length = rs[n];
            int count = (int)Math.Round(length / TargetStepMeters);
            double ds = length / count;
            Reference r = new() { N = count, Ds = ds, Length = length, LapSeconds = lapSeconds, Sign = sign, X = new double[count], Y = new double[count], V = new double[count], Gear = new double[count], Throttle = new double[count], Brake = new double[count], Time = new double[count] };
            int seg = 0;
            for (int j = 0; j < count; j++)
            {
                double s = j * ds;
                while (seg < n - 1 && rs[seg + 1] < s) seg++;
                double span = rs[seg + 1] - rs[seg], f = span > 0 ? (s - rs[seg]) / span : 0;
                r.X[j] = rx[seg] + f * (rx[seg + 1] - rx[seg]);
                r.Y[j] = ry[seg] + f * (ry[seg + 1] - ry[seg]);
                r.V[j] = rv[seg] + f * (rv[seg + 1] - rv[seg]);
                r.Gear[j] = rg[seg];
                r.Throttle[j] = rgaz[seg] + f * (rgaz[seg + 1] - rgaz[seg]);
                r.Brake[j] = rb[seg] + f * (rb[seg + 1] - rb[seg]);
                r.Time[j] = rt[seg] + f * (rt[seg + 1] - rt[seg]);
            }
            for (int pass = 0; pass < 3; pass++) { r.X = Box(r.X, 7); r.Y = Box(r.Y, 7); }
            r.Psi = new double[count]; r.Kappa = new double[count];
            for (int j = 0; j < count; j++)
                r.Psi[j] = Math.Atan2(r.Y[(j + 1) % count] - r.Y[(j + count - 1) % count], r.X[(j + 1) % count] - r.X[(j + count - 1) % count]);
            double[] curvature = new double[count];
            for (int j = 0; j < count; j++)
                curvature[j] = Wrap(r.Psi[(j + 1) % count] - r.Psi[(j + count - 1) % count]) / (2 * ds);
            r.Kappa = Box(curvature, 5);
            return r;
        }

        private static double MedianStep(double[] t, int from, int to)
        {
            double[] steps = new double[to - from];
            for (int i = from + 1; i <= to; i++) steps[i - from - 1] = t[i] - t[i - 1];
            Array.Sort(steps);
            return steps.Length == 0 ? 0 : steps[steps.Length / 2];
        }

        private static double[] Box(double[] values, int width)
        {
            int n = values.Length, half = width / 2;
            double[] result = new double[n];
            for (int i = 0; i < n; i++)
            {
                double sum = 0;
                for (int k = -half; k <= half; k++) sum += values[((i + k) % n + n) % n];
                result[i] = sum / width;
            }
            return result;
        }

        /// <summary>Valeur interpolée d'un tableau cyclique à l'abscisse <paramref name="s"/> (modulo la longueur).</summary>
        public double At(double[] values, double s)
        {
            double u = s / Ds;
            double w = Math.Floor(u / N) * N;
            u -= w;
            int j = (int)u;
            if (j >= N) j = N - 1;
            double f = u - j;
            return values[j] + f * (values[(j + 1) % N] - values[j]);
        }

        public double AtGear(double s) => Gear[((int)Math.Round(s / Ds) % N + N) % N];

        public double AtAngle(double s)
        {
            double u = s / Ds;
            u -= Math.Floor(u / N) * N;
            int j = (int)u;
            double f = u - j;
            return Psi[j % N] + f * Wrap(Psi[(j + 1) % N] - Psi[j % N]);
        }
    }
}
