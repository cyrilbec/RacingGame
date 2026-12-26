using System.Collections.Concurrent;
using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <param name="Key">Identifiant stable « essai.mesure », pour les options et les fichiers.</param>
/// <param name="Hint">Ce que la mesure dit au volant.</param>
public sealed record Metric(string Key, string Name, string Unit, double Value, string Hint, int Decimals = 2);

/// <summary>Courbe d'un essai à tracer ; <c>Spectrum</c> : abscisse en Hz.</summary>
public sealed record Curve(string XName, string YName, float[] X, float[] Y);

public sealed record Result(string Trial, string Name, Metric[] Metrics, Curve Curve, IReadOnlyList<WorkshopPoint> Log);

/// <summary>
/// Essais normalisés, volant commandé par un script : ils isolent chacun un trait du retour de force et se comparent d'un réglage à l'autre.
/// </summary>
public static class Bench
{
    private sealed record Trial(string Key, string Name, string What, Func<Built, Player, Result> Run);

    private static readonly Trial[] Trials =
    [
        new("limite", "Montée à la limite", "100 km/h, volant braqué de plus en plus jusqu'au sous-virage", Limit),
        new("centre", "Autour du centre", "100 km/h, volant balancé doucement de part et d'autre (0,2 Hz, ± 0,2 g)", Centre),
        new("lache", "Volant lâché", "volant lâché en virage à 60 puis 160 km/h", Released),
        new("vibreur", "Vibreur", "roues droites sur un vibreur du jeu à 110 km/h", Kerb),
        new("bosses", "Route bosselée", "160 km/h sur une route de classe A à B", Bumps),
        new("freinage", "Freinage en virage", "0,5 g à 140 km/h, puis freinage à fond", Braking),
        new("survirage", "Décrochage arrière", "0,7 g à 100 km/h, puis frein à main", Oversteer),
        new("arret", "Manœuvre à l'arrêt", "voiture arrêtée, volant ± 180°", Standstill)
    ];

    public static IReadOnlyList<(string Key, string Name, string What)> All { get; } = [.. Trials.Select(t => (t.Key, t.Name, t.What))];

    /// <summary>Lance les essais demandés, tous par défaut ; les résultats gardent l'ordre de la liste.</summary>
    public static Result[] Run(Built car, Player player, IReadOnlyCollection<string>? only = null, int threads = -1)
    {
        Trial[] chosen = [.. Trials.Where(t => only is not { Count: > 0 } || only.Contains(t.Key))];
        Result[] results = new Result[chosen.Length];
        Parallel.For(0, chosen.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => results[i] = chosen[i].Run(car, player));
        return results;
    }

    private static readonly ConcurrentDictionary<TerrainKind, Terrain> Grounds = new();
    private static Terrain Ground(TerrainKind kind) => Grounds.GetOrAdd(kind, k => new Terrain(k));
    private static float[] Column(IEnumerable<WorkshopPoint> log, Func<WorkshopPoint, float> read) => [.. log.Select(read)];

    private static Result Limit(Built car, Player player)
    {
        Runner run = new(car.WithoutAids(), player, Ground(TerrainKind.Pad), 100);
        float stop = WheelLock(car), wheel = 0;
        // Assez lent pour que l'établissement du pneu ne compte pas ; plus vite dans une direction démultipliée.
        float rate = stop / 14;
        while (wheel < stop && run.Log.Count < 16 * Runner.Hz)
        {
            wheel += rate * Runner.Step;
            run.Advance(wheel, run.Hold(.6f), 0);
        }
        float[] ay = Signals.Smooth(Column(run.Log, p => p.Ay), 3, Runner.Hz), column = Signals.Smooth(Column(run.Log, p => p.Column), 3, Runner.Hz), output = Signals.Smooth(Column(run.Log, p => p.Output), 3, Runner.Hz);
        float[] back = [.. output.Select(MathF.Abs)];
        // La voiture ralentit en sous-virant : la limite est le premier passage à 98 % de l'accélération maximale.
        float most = ay.Max();
        int limit = Array.FindIndex(ay, a => a >= .98f * most), peak = 0;
        for (int i = 0; i < back.Length; i++) if (back[i] > back[peak]) peak = i;
        int early = Array.FindIndex(ay, a => a >= .3f), beyond = Array.FindIndex(run.Log.ToArray(), p => p.Wheel >= 1.4f * run.Log[limit].Wheel);
        double strongest = back[peak];
        return new("limite", "Montée à la limite",
        [
            new("limite.colonne", "Couple de colonne maximal", "N·m", column.Max(MathF.Abs), "effort réel dans la voiture, avant le poids"),
            new("limite.base", "Consigne maximale à la base", "N·m", strongest, "à comparer au couple de ta base ; au plafond, les pics sont écrêtés"),
            new("limite.pente", "Couple à 0,3 g", "N·m", back[early], "poids en virage léger"),
            new("limite.annonce", "Couple maximal atteint à", "% de la limite", 100 * ay[peak] / most, "plus c'est bas, plus tôt le volant prévient ; à 100 %, il ne prévient pas", 1),
            new("limite.allegement", "Allègement à la limite", "%", 100 * (1 - back[limit] / strongest), "chute du couple quand l'avant atteint son maximum ; faible : limite difficile à sentir", 1),
            new("limite.audela", "Allègement au-delà", "%", beyond < 0 ? double.NaN : 100 * (1 - back[beyond] / strongest), "chute du couple si l'on braque 40 % de trop", 1),
            new("limite.g", "Accélération latérale maximale", "g", most, "pour vérifier que l'adhérence n'a pas changé")
        ], new("accélération latérale (g)", "consigne (N·m)", ay, output), run.Log);
    }

    private static Result Centre(Built car, Player player)
    {
        const float Frequency = .2f, Wanted = .2f;
        Terrain ground = Ground(TerrainKind.Pad);
        float amplitude = .15f;
        // Un premier passage mesure la réponse, le second balance le volant à ± 0,2 g.
        Runner run = Weave(amplitude, 1);
        amplitude *= Wanted / Signals.Smooth(Column(run.Log, p => p.Ay), 5, Runner.Hz).Max();
        run = Weave(amplitude, 3);
        WorkshopPoint[] log = [.. run.Log.Skip((int)(Runner.Hz / Frequency))];
        float[] ay = Signals.Smooth(Column(log, p => p.Ay), 8, Runner.Hz), output = Signals.Smooth(Column(log, p => p.Output), 8, Runner.Hz), wheel = Column(log, p => p.Wheel);
        // Deux branches : volant qui part à gauche, volant qui revient à droite.
        var left = Branch(true);
        var right = Branch(false);
        double slope = (left.Slope + right.Slope) / 2, gap = Math.Abs(left.Offset - right.Offset) / 2;
        return new("centre", "Autour du centre",
        [
            new("centre.pente", "Pente au centre", "N·m/g", Math.Abs(slope), "fermeté du point milieu ; trop faible : volant flou en ligne droite"),
            new("centre.hysteresis", "Hystérésis", "N·m", gap, "écart entre l'aller et le retour, à accélération nulle : frottement et amortissement ressentis", 3),
            new("centre.zone", "Zone sans information", "g", gap / Math.Abs(slope), "accélération masquée par l'hystérésis ; plus petit : centre plus précis", 3)
        ], new("accélération latérale (g)", "consigne (N·m)", ay, output), log);

        Runner Weave(float size, int periods)
        {
            Runner r = new(car, player, ground, 100);
            for (int i = 0; i < periods * Runner.Hz / Frequency; i++) r.Advance(size * MathF.Sin(2 * MathF.PI * Frequency * i * Runner.Step), r.Hold(), 0);
            return r;
        }

        (double Slope, double Offset) Branch(bool opening) =>
            Signals.Line(Enumerable.Range(1, ay.Length - 1).Where(i => wheel[i] > wheel[i - 1] == opening && Math.Abs(ay[i]) < Wanted / 3).Select(i => (ay[i], output[i])));
    }

    /// <summary>Inertie d'un volant lâché : jante, moyeu et rotor de la base ; celle des essais du dépôt.</summary>
    public const float RimInertia = .035f;

    private static Result Released(Built car, Player player)
    {
        List<Metric> metrics = [];
        Runner? shown = null;
        foreach (int kmh in new[] { 60, 160 })
        {
            Runner run = new(car, player, Ground(TerrainKind.Pad), kmh);
            float wheel = 0, speed = 0;
            for (int i = 0; i < 4 * Runner.Hz && run.Last.Ay < .35f; i++) run.Advance(wheel += .35f * Runner.Step, run.Hold(), 0);
            for (int i = 0; i < Runner.Hz; i++) run.Advance(wheel, run.Hold(), 0);
            run.Log.Clear();
            float start = wheel;
            for (int i = 0; i < 6 * Runner.Hz; i++)
            {
                float torque = run.Advance(wheel, run.Hold(), 0).Output;
                speed += torque / RimInertia * Runner.Step;
                wheel += speed * Runner.Step;
                if (MathF.Abs(wheel) > 20) break;
            }
            float[] angle = Column(run.Log, p => p.Wheel);
            int back = Array.FindIndex(angle, a => a < .1f * start), last = Array.FindLastIndex(angle, a => MathF.Abs(a) > .1f * start);
            float over = Math.Max(0, -angle.Min() / start), rest = MathF.Abs(angle[^500..].Average());
            string at = $"{kmh} km/h";
            metrics.Add(new($"lache.retour{kmh}", $"Retour au centre, {at}", "s", back < 0 ? double.NaN : back * Runner.Step, "temps pour revenir à 10 % de l'angle ; « - » : il ne revient pas"));
            metrics.Add(new($"lache.depassement{kmh}", $"Dépassement, {at}", "%", 100 * over, "part de l'angle de départ reprise de l'autre côté : au-delà de 30 %, le volant bat", 0));
            metrics.Add(new($"lache.calme{kmh}", $"Calme après, {at}", "s", last >= angle.Length - 10 ? double.NaN : last * Runner.Step, "« - » : oscille encore après 6 s"));
            metrics.Add(new($"lache.reste{kmh}", $"Angle restant, {at}", "°", rest * 180 / MathF.PI, "le frottement laisse le volant de travers", 1));
            shown = run;
        }
        return new("lache", "Volant lâché", [.. metrics], new("temps après le lâcher (s)", "volant (°)", Column(shown!.Log, p => p.Time), Column(shown.Log, p => p.Wheel * 180 / MathF.PI)), shown.Log);
    }

    private static Result Kerb(Built car, Player player)
    {
        Runner run = new(car, player, Ground(TerrainKind.Kerb), 110);
        for (int i = 0; i < 3 * Runner.Hz; i++) run.Advance(0, run.Hold(), 0);
        return Shaken("vibreur", "Vibreur", run, "cogne au passage du vibreur");
    }

    private static Result Bumps(Built car, Player player)
    {
        Runner run = new(car, player, Ground(TerrainKind.Bumps), 160);
        for (int i = 0; i < 6 * Runner.Hz; i++) run.Advance(0, run.Hold(), 0);
        return Shaken("bosses", "Route bosselée", run, "remue sur les bosses longues");
    }

    private static Result Shaken(string key, string name, Runner run, string slow)
    {
        float[] output = Column(run.Log, p => p.Output);
        var spectrum = Signals.Spectrum(output, Runner.Hz);
        float mean = output.Average();
        return new(key, name,
        [
            new($"{key}.crete", "Crête", "N·m", output.Max(o => MathF.Abs(o - mean)), "plus fort coup dans les mains"),
            new($"{key}.lent", "Mouvements, 1 à 10 Hz", "N·m eff.", Signals.Band(spectrum, 1, 10), slow, 3),
            new($"{key}.moyen", "Secousses, 10 à 40 Hz", "N·m eff.", Signals.Band(spectrum, 10, 40), "relief que l'on sent nettement", 3),
            new($"{key}.fin", "Vibrations, 40 à 250 Hz", "N·m eff.", Signals.Band(spectrum, 40, 250), "grain fin ; une base Direct Drive le rend, un volant à courroie l'efface", 3),
            new($"{key}.frequence", "Fréquence dominante", "Hz", Signals.Peak(spectrum, 5), "", 0)
        ], Drawn(spectrum), run.Log);
    }

    private static Curve Drawn((float[] Rms, float StepHz) spectrum)
    {
        int count = Math.Min(spectrum.Rms.Length, (int)(200 / spectrum.StepHz));
        return new("fréquence (Hz)", "consigne (N·m eff. par raie)", [.. Enumerable.Range(0, count).Select(i => i * spectrum.StepHz)], spectrum.Rms[..count]);
    }

    /// <summary>Braque jusqu'à l'accélération latérale voulue puis attend une seconde ; rend l'angle du volant.</summary>
    private static float Settle(Runner run, float g)
    {
        float wheel = 0;
        for (int i = 0; i < 6 * Runner.Hz && run.Last.Ay < g; i++) run.Advance(wheel += .5f * Runner.Step, run.Hold(), 0);
        for (int i = 0; i < Runner.Hz; i++) run.Advance(wheel, run.Hold(), 0);
        run.Log.Clear();
        return wheel;
    }

    private static Result Braking(Built car, Player player)
    {
        Runner run = new(car, player, Ground(TerrainKind.Pad), 140);
        float wheel = Settle(run, .5f);
        for (int i = 0; i < 500; i++) run.Advance(wheel, run.Hold(), 0);
        for (int i = 0; i < 3 * Runner.Hz && run.Last.Speed > 8; i++) run.Advance(wheel, 0, Math.Min(1, i * Runner.Step / .15f));
        float[] output = Column(run.Log, p => p.Output);
        float before = output[..500].Average();
        float[] during = output[650..], slow = Signals.Smooth(during, 5, Runner.Hz);
        var spectrum = Signals.Spectrum(during, Runner.Hz);
        return new("freinage", "Freinage en virage",
        [
            new("freinage.reste", "Couple gardé au freinage", "%", 100 * slow[..Math.Min(slow.Length, 800)].Average() / before, "au-dessus de 100 % le volant durcit ; proche de 0 ou négatif : l'avant est perdu", 0),
            new("freinage.vibration", "Vibration, 5 à 100 Hz", "N·m eff.", Signals.Band(spectrum, 5, 100), "ABS ou blocage ressenti", 3),
            new("freinage.frequence", "Fréquence dominante", "Hz", Signals.Peak(spectrum, 5), "cycle de l'ABS s'il y en a un", 0)
        ], new("temps (s)", "consigne (N·m)", Column(run.Log, p => p.Time), output), run.Log);
    }

    private static Result Oversteer(Built car, Player player)
    {
        const float Degree = MathF.PI / 180;
        const int Calm = 300;
        Runner run = new(car.WithoutAids(), player, Ground(TerrainKind.Pad), 100);
        float wheel = Settle(run, .7f);
        for (int i = 0; i < Calm; i++) run.Advance(wheel, run.Hold(), 0);
        // Frein à main : l'arrière décroche sur toutes les voitures, quels que soient le moteur et le différentiel.
        for (int i = 0; i < 2 * Runner.Hz && MathF.Abs(run.Last.RearSlip) < .4f; i++) run.Advance(wheel, 0, 0, Math.Min(1, i * Runner.Step / .1f));
        float[] output = Signals.Smooth(Column(run.Log, p => p.Output), 20, Runner.Hz), slip = Signals.Smooth(Column(run.Log, p => MathF.Abs(p.RearSlip)), 20, Runner.Hz);
        float before = output[..250].Average(), steady = slip[..250].Average();
        // L'arrière part quand sa dérive dépasse de 2° celle du virage établi ; le contre-braquage est jugé à 8° de plus.
        int gone = Array.FindIndex(slip, Calm, s => s > steady + 2 * Degree), wide = Array.FindIndex(slip, Calm, s => s > steady + 8 * Degree);
        int felt = Array.FindIndex(output, Calm, o => MathF.Abs(o - before) > .25f * MathF.Abs(before));
        return new("survirage", "Décrochage arrière",
        [
            new("survirage.alerte", "Alerte", "ms", felt < 0 || gone < 0 ? double.NaN : 1000 * (felt - gone) * Runner.Step, "couple changé d'un quart, compté depuis +2° de dérive arrière ; négatif : le volant prévient avant", 0),
            new("survirage.rappel", "Rappel à 8° de glisse", "N·m", wide < 0 ? double.NaN : (before - output[wide]) * MathF.Sign(before), "force qui aide à contre-braquer"),
            new("survirage.pente", "Rappel par degré", "N·m/°", wide < 0 || gone < 0 ? double.NaN : (output[gone] - output[wide]) * MathF.Sign(before) / 6, "netteté du décrochage", 3)
        ], new("temps (s)", "consigne (N·m)", Column(run.Log, p => p.Time), output), run.Log);
    }

    private static Result Standstill(Built car, Player player)
    {
        Runner run = new(car, player, Ground(TerrainKind.Pad), 0);
        const float Turn = MathF.PI, Rate = MathF.PI / 2;
        float quarter = Turn / Rate;
        for (int i = 0; i < 6 * quarter * Runner.Hz; i++)
        {
            float phase = i * Runner.Step / quarter % 4;
            run.Advance(Turn * (phase < 1 ? phase : phase < 3 ? 2 - phase : phase - 4), 0, 1);
        }
        WorkshopPoint[] log = [.. run.Log.Skip((int)(2 * quarter * Runner.Hz))];
        float[] output = Column(log, p => p.Output);
        float[] sorted = [.. output.Select(MathF.Abs).Order()];
        return new("arret", "Manœuvre à l'arrêt",
        [
            new("arret.effort", "Effort médian", "N·m", sorted[sorted.Length / 2], "poids du volant à l'arrêt"),
            new("arret.crete", "Effort maximal", "N·m", sorted[^1], "")
        ], new("volant (°)", "consigne (N·m)", Column(log, p => p.Wheel * 180 / MathF.PI), output), log);
    }

    private static float WheelLock(Built car) => car.Specs.SteeringRatio * car.Specs.EffectiveMaximumRoadWheelAngleRadians;
}
