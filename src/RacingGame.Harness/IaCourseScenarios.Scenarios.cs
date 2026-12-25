using System.Globalization;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>Scénarios C1 à C5 et R1 à R8 (voir <see cref="IaCourseScenarios"/>). Chacun rend un <see cref="Outcome"/> : les mesures du contrat, et les invariants sûrs qu'il viole (aucun si tout va bien).</summary>
public sealed partial class IaCourseScenarios
{
    /// <summary>Résultat d'un scénario.</summary>
    /// <param name="Values">Les mesures, par nom ; <c>NaN</c> : non mesurée.</param>
    /// <param name="Lines">Le détail, pour le rapport.</param>
    /// <param name="Violations">Invariants sûrs violés : calcul non fini, peloton arrêté (course non terminée), déterminisme. Vide : rien à signaler.</param>
    public sealed record Outcome(string Id, string Name, IReadOnlyDictionary<string, double> Values, IReadOnlyList<string> Lines, IReadOnlyList<string> Violations, IReadOnlyList<CourseResult> Runs)
    {
        public double this[string key] => Values[key];

        public override string ToString() =>
            $"{Id} {Name} : {string.Join(", ", Values.Select(v => $"{v.Key}={v.Value.ToString("0.###", CultureInfo.InvariantCulture)}"))}"
            + (Violations.Count == 0 ? "" : " | INVARIANTS : " + string.Join("; ", Violations));
    }

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static List<string> Safety(CourseResult run, string label)
    {
        List<string> violations = [];
        if (run.NonFinite) violations.Add($"{label} : position ou vitesse non finie");
        if (!run.Completed) violations.Add($"{label} : course non terminée en {F(run.EndSeconds - run.GreenSeconds)} s après le vert ({run.Finishers} arrivée(s) sur {run.Spec.AiCount + 1})");
        return violations;
    }

    /// <summary>Le détail d'une course pour le rapport.</summary>
    public static IEnumerable<string> Describe(CourseResult run)
    {
        yield return $"contacts : {run.ContactEpisodes} épisode(s)" + (run.Episodes.Count == 0 ? "" : " à " + string.Join(", ", run.Episodes.Take(40).Select(t => F(t - run.GreenSeconds) + " s"))
            + (run.Episodes.Count > 40 ? ", …" : "") + " après le vert") + (run.PlayerContacts > 0 ? $" ; dont {run.PlayerContacts} avec le joueur" : "") + (run.EpisodesBeforeGreen > 0 ? $" ; {run.EpisodesBeforeGreen} avant le vert" : "");
        yield return $"pertes de contrôle {run.Losses}, voitures immobilisées {run.Stopped}, arrivées {run.Finishers}/{run.Spec.AiCount + 1}, tour médian (2 à 5) {F(run.LapMedian)} s";
        yield return $"fin {F(run.EndSeconds - run.GreenSeconds)} s après le vert ({run.Steps} pas, {F(run.RealMicroseconds / 1e6)} s réelles), empreinte {run.Fingerprint[..16]}";
        foreach (CourseEvent e in run.Events.OrderBy(e => e.Seconds).Take(60))
            yield return e.Other is { } other
                ? $"  {F(e.Seconds - run.GreenSeconds)} s contact {e.Car} et {other}, écart {F(e.Along)} m"
                : $"  {F(e.Seconds - run.GreenSeconds)} s perte {e.Car}";
    }

    private Outcome Make(string id, string name, IEnumerable<(string, double)> values, IEnumerable<string> lines, IEnumerable<string> violations, params CourseResult[] runs) =>
        new(id, name, values.ToDictionary(v => v.Item1, v => v.Item2), [.. lines], [.. violations], runs);

    // ---- C1 à C5 ---------------------------------------------------------------------------------------------------------------------------

    /// <summary>C1 : 16 IA et le joueur, <paramref name="laps"/> tours, avec perception. <paramref name="soloLapSeconds"/> : <c>T_seul</c> (<see cref="SoloLapSeconds"/>), pour le rapport au rythme ; NaN : non mesuré.</summary>
    public Outcome CourseSeizeIa(int laps = 5, ulong seed = 1, double soloLapSeconds = double.NaN, bool avoidance = true, int aiCount = 16, string stageId = DefaultStageId, string vehicleId = DefaultVehicleId)
    {
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, avoidance, StageId: stageId, VehicleId: vehicleId));
        return Make("C1", "CourseSeizeIa",
            [("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses), ("Stopped", run.Stopped), ("Finishers", run.Finishers), ("Cars", aiCount + 1),
                ("LapMedian", run.LapMedian), ("SoloLap", soloLapSeconds), ("LapRatio", run.LapMedian / soloLapSeconds),
                // Un joueur plus lent que la grille la retient : sans son tour, on lit un rythme d'IA trop haut sans en voir la cause.
                ("PlayerLap", Median([.. run.LapSeconds[0].Skip(1)])), ("RealSeconds", run.RealMicroseconds / 1e6)],
            Describe(run), Safety(run, $"C1 graine {seed}"), run);
    }

    /// <summary>C2 (et R6) : la même grille, la fenêtre <c>W</c> seulement, pour chaque graine.</summary>
    public Outcome PremierVirage(IEnumerable<ulong> seeds, bool avoidance = true, int aiCount = 16, string stageId = DefaultStageId, string vehicleId = DefaultVehicleId)
    {
        ulong[] all = [.. seeds];
        CourseResult[] runs = new CourseResult[all.Length];
        // Les courses sont indépendantes ; trois à la fois au plus, chacune a déjà ses fils.
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 },
            i => runs[i] = Run(new CourseSpec(aiCount, 1, all[i], avoidance, StageId: stageId, VehicleId: vehicleId, FirstCornerWindow: true)));
        List<string> lines = [], violations = [];
        foreach (CourseResult run in runs)
        {
            ulong seed = run.Spec.Seed;
            lines.Add($"graine {seed} : fenêtre W = {F(run.WindowSeconds)} s, épisodes dans la fenêtre {run.EpisodesInWindow}, pertes {run.Losses}, immobilisées {run.Stopped}");
            lines.AddRange(Describe(run).Select(l => "  " + l));
            violations.AddRange(Safety(run, $"C2 graine {seed}"));
            if (double.IsNaN(run.WindowSeconds)) violations.Add($"C2 graine {seed} : premier virage introuvable ou non passé par toutes les voitures");
        }
        return Make("C2", "PremierVirage",
            [("MaxEpisodesInWindow", runs.Max(r => r.EpisodesInWindow)), ("MaxLosses", runs.Max(r => r.Losses)), ("MaxStopped", runs.Max(r => r.Stopped)),
                ("MaxWindow", runs.Max(r => r.WindowSeconds)), ("Seeds", runs.Length)],
            lines, violations, [.. runs]);
    }

    /// <summary>Contacts de l'humain (pilote de rythme 0,7 de la ligne, sans évitement) avec 8 IA d'<see cref="AiRoster"/> sur <see cref="NetworkRig"/>, sans ou avec <paramref name="latencyMs"/> de latence, pendant <paramref name="seconds"/>.</summary>
    public int HumanContacts(bool avoidance, double latencyMs, double seconds = 90, int raceLaps = 50, ulong seed = 1)
    {
        NetworkConditions conditions = latencyMs > 0 ? new NetworkConditions(latencyMs, 0, 0, 60, 1) : NetworkConditions.None;
        AiDriver human = HumanLikeDriver(DefaultStageId, DefaultVehicleId, seed, .7f);
        NetworkRigSetup setup = new(DefaultStageId, DefaultVehicleId, 1000, 8, 1, conditions, [0], HumanDriver: _ => human, ComposeNetwork: true, RaceLaps: raceLaps,
            AiDriver: Grid(DefaultStageId, DefaultVehicleId, 8, seed, avoidance));
        using NetworkRig rig = new(setup);
        rig.RunFor(seconds);
        return (int)rig.Clients[0].Session.CarContactCount;
    }

    /// <summary>C3 : contacts de l'humain avec une IA, sans puis avec 100 ms de latence. <c>Reference*</c> : sans perception (la mesure du prompt 07).</summary>
    public Outcome HumainCentMs(bool withReference = true)
    {
        int without = HumanContacts(true, 0), with = HumanContacts(true, 100);
        List<(string, double)> values = [("ContactsNoLatency", without), ("ContactsLatency100", with)];
        List<string> lines = [$"avec perception : {without} contact(s) sans latence, {with} à 100 ms"];
        if (withReference)
        {
            int referenceWithout = HumanContacts(false, 0), referenceWith = HumanContacts(false, 100);
            values.AddRange([("ReferenceNoLatency", referenceWithout), ("ReferenceLatency100", referenceWith)]);
            lines.Add($"référence sans perception : {referenceWithout} contact(s) sans latence, {referenceWith} à 100 ms");
        }
        return Make("C3", "HumainCentMs", values, lines, []);
    }

    /// <summary>C4 (et R8) : la même course deux fois ; l'empreinte des poses et les épisodes de contact doivent être identiques.</summary>
    public Outcome MemeGraineCourse(ulong seed = 2, int aiCount = 8, int laps = 1, string id = "C4", string name = "MemeGraineCourse")
    {
        CourseResult a = Run(new CourseSpec(aiCount, laps, seed)), b = Run(new CourseSpec(aiCount, laps, seed));
        bool samePoses = a.Fingerprint == b.Fingerprint, sameEpisodes = a.Episodes.SequenceEqual(b.Episodes);
        List<string> violations = [.. Safety(a, $"{id} course 1"), .. Safety(b, $"{id} course 2")];
        if (!samePoses) violations.Add($"{id} : empreintes différentes ({a.Fingerprint[..16]} contre {b.Fingerprint[..16]})");
        if (!sameEpisodes) violations.Add($"{id} : épisodes différents ({a.ContactEpisodes} contre {b.ContactEpisodes})");
        return Make(id, name, [("SamePoses", samePoses ? 1 : 0), ("SameEpisodes", sameEpisodes ? 1 : 0), ("ContactEpisodes", a.ContactEpisodes)],
            Describe(a).Concat(Describe(b).Select(l => "2e course : " + l)), violations, a, b);
    }

    /// <summary>C5 : un monde d'IA sans évitement. Aucune IA ne lit la vue de course ; l'empreinte d'une course de 8 IA et du joueur sur l'ovale (1 tour, graine 1) est rendue pour être comparée à la constante du plan 141.</summary>
    public Outcome SansVueIdentique(ulong seed = 1)
    {
        List<bool> readsView = [];
        CourseResult run = Run(new CourseSpec(8, 1, seed, Avoidance: false, StageId: "oval", WrapAi: (_, driver) => { readsView.Add(driver.UsesRaceView); return driver; }));
        List<string> violations = [.. Safety(run, "C5")];
        if (readsView.Any(r => r)) violations.Add("C5 : une IA lit la vue de course alors que l'évitement est coupé");
        return Make("C5", "SansVueIdentique", [("DriversReadingView", readsView.Count(r => r)), ("Drivers", readsView.Count)],
            [.. Describe(run), $"empreinte complète : {run.Fingerprint}"], violations, run);
    }

    // ---- D1 --------------------------------------------------------------------------------------------------------------------------------

    /// <summary>D1 (plan 145) : C1 en court. Le joueur part devant <paramref name="aiCount"/> IA ; combien le passent avant qu'il ait fini son 2e tour, et ce qui retient les autres.</summary>
    public Outcome VoitureLente(int aiCount = 8, int laps = 3, ulong seed = 1)
    {
        const int Player = 0;
        AiDriver[] drivers = new AiDriver[aiCount];
        double[] follow = new double[aiCount], passedAt = new double[aiCount];
        Array.Fill(passedAt, double.NaN);
        AttackAbort[] abortCauses = Enum.GetValues<AttackAbort>();
        AttackRefusal[] refusalCauses = Enum.GetValues<AttackRefusal>();
        int[] attacks = new int[aiCount];
        int[,] aborts = new int[aiCount, abortCauses.Length], refusals = new int[aiCount, refusalCauses.Length];
        // Chaque attaque : son début, et ce qui l'a suivie ; chaque côte-à-côte : comment il a fini.
        RacecraftMode[] mode = new RacecraftMode[aiCount];
        double[] since = new double[aiCount], startGap = new double[aiCount];
        int[] targets = new int[aiCount];
        List<string> episodes = [];
        int passed = -1, alongside = 0, alongsidePassed = 0;
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, WrapAi: (i, driver) => drivers[i] = driver, Observe: s =>
        {
            if (!s.Green) return;
            if (passed < 0 && s.Progress[Player] >= 2d * s.LapMeters) passed = Enumerable.Range(1, aiCount).Count(c => s.Progress[c] > s.Progress[Player]);
            for (int i = 0; i < aiCount; i++)
            {
                RacecraftPlanner race = drivers[i].Racecraft!;
                double gap = s.Progress[Player] - s.Progress[i + 1];
                if (double.IsNaN(passedAt[i]) && gap < 0) passedAt[i] = s.SecondsSinceGreen;
                RacecraftMode now = s.Mode[i + 1];
                if (now == RacecraftMode.Follow && race.TargetId == Player && double.IsNaN(passedAt[i])) follow[i] += .05;
                attacks[i] = race.Attacks(Player);
                string cause = "";
                for (int k = 0; k < abortCauses.Length; k++)
                {
                    int count = race.Aborts(Player, abortCauses[k]);
                    if (count > aborts[i, k]) cause = " " + abortCauses[k];
                    aborts[i, k] = count;
                }
                for (int k = 0; k < refusalCauses.Length; k++) refusals[i, k] = race.Refusals(Player, refusalCauses[k]);
                if (now == mode[i]) continue;
                // Attaques et côte-à-côte avec le joueur seulement, pas entre IA.
                bool onPlayer = targets[i] == Player;
                if (mode[i] == RacecraftMode.Alongside && onPlayer)
                {
                    alongside++;
                    if (gap < 0) alongsidePassed++;
                }
                if (onPlayer && mode[i] is RacecraftMode.Attack or RacecraftMode.Alongside && double.IsNaN(passedAt[i]))
                    episodes.Add($"IA{i + 1} {mode[i]} de {F(since[i])} à {F(s.SecondsSinceGreen)} s, à {F((s.Progress[i + 1] % s.LapMeters + s.LapMeters) % s.LapMeters)} m, "
                        + $"écart {F(startGap[i])} puis {F(gap)} m, {F(s.Speed[i + 1] * 3.6)} contre {F(s.Speed[Player] * 3.6)} km/h, suite {now}{cause}");
                (mode[i], since[i], startGap[i], targets[i]) = (now, s.SecondsSinceGreen, gap, race.TargetId);
            }
        }));
        int Sum(int[,] table, int k) => Enumerable.Range(0, aiCount).Sum(i => table[i, k]);
        List<string> lines = [.. Enumerable.Range(0, aiCount).Select(i =>
            $"IA{i + 1} : passe {(double.IsNaN(passedAt[i]) ? "jamais" : "à " + F(passedAt[i]) + " s")}, Follow {F(follow[i])} s, attaques {attacks[i]}, "
            + $"abandons {string.Join(" ", abortCauses.Select((c, k) => $"{c}={aborts[i, k]}"))}, refus {string.Join(" ", refusalCauses.Select((c, k) => $"{c}={refusals[i, k]}"))}")];
        lines.Add($"tours du joueur : {string.Join(" ", run.LapSeconds[Player].Select(F))} s ; côte-à-côte terminés {alongside}, dont le joueur passé {alongsidePassed}");
        lines.AddRange(episodes.Take(80));
        return Make("D1", "VoitureLente",
            [("Passed", Math.Max(passed, 0)), ("FollowSeconds", follow.Sum()), ("Attacks", attacks.Sum()),
                .. abortCauses.Select((c, k) => ($"Aborts{c}", (double)Sum(aborts, k))), .. refusalCauses.Select((c, k) => ($"Refused{c}", (double)Sum(refusals, k))),
                ("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses)],
            [.. lines, .. Describe(run)], Safety(run, "D1"), run);
    }

    // ---- R1 à R8 ---------------------------------------------------------------------------------------------------------------------------

    /// <summary>R1 : le joueur tient 95 % du rythme ; combien d'IA le dépassent, et en combien de tours.</summary>
    public Outcome Depassement(int laps = 3, int aiCount = 6, ulong seed = 1)
    {
        bool[] behind = new bool[aiCount + 1];
        List<double> passLaps = [];
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, PlayerPace: .95f, Observe: s =>
        {
            for (int j = 1; j < s.Count; j++)
            {
                double gap = s.Progress[j] - s.Progress[0];
                if (gap < -2) behind[j] = true;
                else if (gap > 2 && behind[j]) { behind[j] = false; passLaps.Add(s.Progress[0] / s.LapMeters); }
            }
        }));
        return Make("R1", "Depassement",
            [("Passes", passLaps.Count), ("FirstPassLaps", passLaps.Count == 0 ? double.NaN : passLaps.Min()), ("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses), ("Finishers", run.Finishers)],
            [$"dépassements du joueur (95 %) : {passLaps.Count}, le premier après {(passLaps.Count == 0 ? "-" : F(passLaps.Min()))} tour(s) du joueur", .. Describe(run)], Safety(run, "R1"), run);
    }

    /// <summary>R2 : le joueur et une IA de même rythme, côte à côte au départ (3,5 m d'écart), sur <paramref name="laps"/> tour(s).</summary>
    public Outcome CoteACote(int laps = 1, ulong seed = 1)
    {
        CourseResult run = Run(new CourseSpec(1, laps, seed, Grid: (stage, player, _) =>
        {
            float station = stage.Course.Road.Project(new System.Numerics.Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
            return [AdversairesScenarios.RoadPose(stage, player, station, 3.5f)];
        }));
        return Make("R2", "CoteACote", [("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses), ("Finishers", run.Finishers)], Describe(run), Safety(run, "R2"), run);
    }

    /// <summary>R3 : défense. Par pilote et par épisode du mode <see cref="RacecraftMode.Defend"/>, les allers-retours de plus de 1 m du décalage ; au plus un par ligne droite, que l'épisode approche (la ligne droite n'est pas relevée : un épisode en tient lieu).</summary>
    public Outcome Defense(int laps = 3, int aiCount = 8, ulong seed = 1)
    {
        int cars = aiCount + 1;
        bool[] inDefend = new bool[cars];
        float[] extremum = new float[cars];
        int[] direction = new int[cars], swings = new int[cars];
        int episodes = 0, maxSwings = 0;
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, Observe: s =>
        {
            if (!s.Green) return;
            for (int c = 1; c < cars; c++)
            {
                bool defend = s.Mode[c] == RacecraftMode.Defend;
                if (defend && !inDefend[c]) { episodes++; swings[c] = 0; direction[c] = 0; extremum[c] = s.Shift[c]; }
                if (!defend && inDefend[c]) maxSwings = Math.Max(maxSwings, swings[c]);
                inDefend[c] = defend;
                if (!defend) continue;
                float shift = s.Shift[c], delta = shift - extremum[c];
                if (direction[c] >= 0 && delta < -1f) { if (direction[c] > 0) swings[c]++; direction[c] = -1; extremum[c] = shift; }
                else if (direction[c] <= 0 && delta > 1f) { if (direction[c] < 0) swings[c]++; direction[c] = 1; extremum[c] = shift; }
                else if ((direction[c] < 0 && shift < extremum[c]) || (direction[c] > 0 && shift > extremum[c])) extremum[c] = shift;
                else if (direction[c] == 0 && Math.Abs(delta) <= 1f) { }
                maxSwings = Math.Max(maxSwings, swings[c]);
            }
        }));
        return Make("R3", "Defense", [("DefendEpisodes", episodes), ("MaxSwingsPerEpisode", maxSwings), ("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses)],
            [$"épisodes de défense {episodes}, au plus {maxSwings} aller(s)-retour(s) de plus de 1 m dans un épisode", .. Describe(run)], Safety(run, "R3"), run);
    }

    /// <summary>R4 : drapeau bleu. Une IA bridée à <paramref name="slowShare"/> de la vitesse moyenne du tour est doublée ; mesure, pour chaque dépassement qui la prend un tour, le temps passé à moins de 40 m derrière elle.</summary>
    public Outcome DrapeauBleu(int laps = 5, int aiCount = 8, double slowShare = .7, ulong seed = 1)
    {
        int slow = aiCount - 1, cars = aiCount + 1;
        float cap = (float)(slowShare * LapMeters() / ReferenceLapSeconds());
        double[] index = new double[cars], enter = new double[cars];
        Array.Fill(index, 0);
        Array.Fill(enter, double.NaN);
        List<double> holds = [];
        double yieldSeconds = 0;
        int lapping = 0;
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, WrapAi: (i, driver) => i == slow ? new SpeedCapped(driver, cap) : driver, Excluded: [slow], Observe: s =>
        {
            if (!s.Green) return;
            int slowCar = slow + 1;
            if (s.Mode[slowCar] == RacecraftMode.Yield) yieldSeconds += .05;
            for (int f = 0; f < cars; f++)
            {
                if (f == slowCar) continue;
                double gap = (s.Progress[f] - s.Progress[slowCar]) / s.LapMeters, whole = Math.Floor(gap);
                double behindMeters = (1 - (gap - whole)) * s.LapMeters;
                if (behindMeters < 40 && double.IsNaN(enter[f])) enter[f] = s.Seconds;
                if (whole > index[f])
                {
                    if (whole >= 1) { lapping++; holds.Add(double.IsNaN(enter[f]) ? 0 : s.Seconds - enter[f]); }
                    index[f] = whole;
                    enter[f] = double.NaN;
                }
                else if (behindMeters > 80) enter[f] = double.NaN;
            }
        }));
        return Make("R4", "DrapeauBleu",
            [("LappingPasses", lapping), ("MaxHoldSeconds", holds.Count == 0 ? double.NaN : holds.Max()), ("YieldSeconds", yieldSeconds), ("ReferenceLapSeconds", ReferenceLapSeconds()), ("ContactEpisodes", run.ContactEpisodes), ("Losses", run.Losses)],
            [$"dépassements qui prennent un tour à la voiture lente : {lapping}, attente au plus {(holds.Count == 0 ? "-" : F(holds.Max()))} s, mode Yield {F(yieldSeconds)} s", .. Describe(run)], Safety(run, "R4"), run);
    }

    /// <summary>R5 : drapeau jaune. Une IA s'arrête sur la piste ; dépassements entre les autres voitures dans la zone (250 m avant, 30 m après) depuis l'arrêt.</summary>
    public Outcome DrapeauJaune(int laps = 2, int aiCount = 8, int stoppedAi = 3, double stopAfterSeconds = 35, ulong seed = 1)
    {
        int cars = aiCount + 1, stoppedCar = stoppedAi + 1;
        double[,] last = new double[cars, cars];
        for (int i = 0; i < cars; i++) for (int j = 0; j < cars; j++) last[i, j] = double.NaN;
        double stopProgress = double.NaN, stopSeconds = double.NaN;
        int swaps = 0;
        List<string> passes = [];
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, WrapAi: (i, driver) => i == stoppedAi ? new StopsAt(driver, stopAfterSeconds) : driver, Excluded: [stoppedAi], Observe: s =>
        {
            if (!s.Green || s.SecondsSinceGreen < 20) return;
            if (double.IsNaN(stopSeconds))
            {
                if (s.Speed[stoppedCar] < 1) { stopSeconds = s.Seconds; stopProgress = s.Progress[stoppedCar]; }
                return;
            }
            double lap = s.LapMeters;
            bool InZone(int c) { double rel = ((s.Progress[c] - stopProgress) % lap + lap) % lap; return rel > lap - 250 || rel < 30; }
            for (int i = 0; i < cars; i++)
            {
                if (i == stoppedCar) continue;
                for (int j = i + 1; j < cars; j++)
                {
                    if (j == stoppedCar) continue;
                    double gap = Wrap(s.Progress[i] - s.Progress[j], lap);
                    if (InZone(i) && InZone(j) && Math.Abs(gap) < 50 && !double.IsNaN(last[i, j]) && Math.Sign(last[i, j]) != Math.Sign(gap) && Math.Abs(last[i, j]) < 50)
                    {
                        swaps++;
                        int by = gap > 0 ? i : j, passed = gap > 0 ? j : i;
                        passes.Add($"  dépassement en zone jaune à {F(s.SecondsSinceGreen)} s : {(by == 0 ? "joueur" : $"IA{by}")} ({s.Speed[by] * 3.6:0} km/h) devant {(passed == 0 ? "joueur" : $"IA{passed}")} ({s.Speed[passed] * 3.6:0} km/h)");
                    }
                    last[i, j] = gap;
                }
            }
        }));
        int afterStop = double.IsNaN(stopSeconds) ? 0 : run.Episodes.Count(t => t >= stopSeconds);
        return Make("R5", "DrapeauJaune",
            [("Stopped", double.IsNaN(stopSeconds) ? 0 : 1), ("StopSeconds", stopSeconds - run.GreenSeconds), ("OvertakesInZone", swaps), ("EpisodesAfterStop", afterStop), ("Losses", run.Losses)],
            [double.IsNaN(stopSeconds) ? "la voiture ne s'est pas arrêtée" : $"arrêt à {F(stopSeconds - run.GreenSeconds)} s après le vert ; dépassements dans la zone {swaps} ; épisodes de contact depuis l'arrêt {afterStop}", .. passes.Take(20), .. Describe(run)],
            [.. Safety(run, "R5"), .. (double.IsNaN(stopSeconds) ? new[] { "R5 : la voiture n'a pas été arrêtée" } : Array.Empty<string>())], run);
    }

    /// <summary>R7 : retour en piste. Une IA part en sortie de piste provoquée (volant braqué <paramref name="steerRad"/> rad pendant <paramref name="seconds"/> s) ; épisodes de contact dans les 30 s qui suivent. La sortie doit dépasser 4 m : sinon la mesure n'a pas eu lieu (réglage à faire).</summary>
    public Outcome RetourEnPiste(int laps = 2, int aiCount = 8, int faultyAi = 5, double afterSeconds = 35, double seconds = 1.2, float steerRad = .9f, ulong seed = 1)
    {
        int faultyCar = faultyAi + 1;
        double excursionAt = double.NaN, maxOffLine = 0;
        bool rejoin = false;
        Excursion? excursion = null;
        CourseResult run = Run(new CourseSpec(aiCount, laps, seed, WrapAi: (i, driver) => i == faultyAi ? excursion = new Excursion(driver, afterSeconds, seconds, steerRad) : driver, Excluded: [faultyAi], Observe: s =>
        {
            // Avant la sortie provoquée, l'écart à la ligne est celui de la case de grille.
            if (!s.Green || excursion is not { Started: true }) return;
            float off = Math.Abs(s.OffLine[faultyCar]);
            if (off > LossOffLineMeters && double.IsNaN(excursionAt)) excursionAt = s.Seconds;
            if (!double.IsNaN(excursionAt)) maxOffLine = Math.Max(maxOffLine, off);
            if (s.Mode[faultyCar] == RacecraftMode.Rejoin) rejoin = true;
        }));
        bool happened = !double.IsNaN(excursionAt);
        int after = happened ? run.Episodes.Count(t => t >= excursionAt && t <= excursionAt + 30) : 0;
        return Make("R7", "RetourEnPiste",
            [("ExcursionHappened", happened ? 1 : 0), ("MaxOffLineMeters", maxOffLine), ("RejoinSeen", rejoin ? 1 : 0), ("EpisodesAfter30s", after), ("Losses", run.Losses)],
            [happened ? $"sortie à {F(excursionAt - run.GreenSeconds)} s après le vert, écart maximal {F(maxOffLine)} m, mode Rejoin {(rejoin ? "vu" : "non vu")}, épisodes de contact dans les 30 s : {after}"
                : "la voiture n'a pas dépassé 4 m d'écart : régler volant et durée de la sortie", .. Describe(run)], Safety(run, "R7"), run);
    }

    /// <summary>R6 : le départ de 16 voitures, premier virage sans carambolage : c'est <see cref="PremierVirage"/> (C2).</summary>
    public Outcome DepartSeizeVoitures(IEnumerable<ulong> seeds) => PremierVirage(seeds) with { Id = "R6", Name = "DepartSeizeVoitures" };

    /// <summary>R8 : même graine, même course : c'est <see cref="MemeGraineCourse"/> avec la graine 3.</summary>
    public Outcome MemeCourse() => MemeGraineCourse(3, 8, 1, "R8", "MemeCourse");

    /// <summary>Les identifiants des scénarios que <see cref="RunScenario"/> sait lancer.</summary>
    public static readonly string[] ScenarioIds = ["C1", "C2", "C3", "C4", "C5", "D1", "R1", "R2", "R3", "R4", "R5", "R6", "R7", "R8"];

    /// <summary>Lance un scénario par son identifiant, avec ses paramètres du contrat.</summary>
    public Outcome RunScenario(string id) => id.ToUpperInvariant() switch
    {
        "C1" => CourseSeizeIa(soloLapSeconds: SoloLapSeconds()),
        "C2" => PremierVirage([1UL, 2UL, 3UL, 4UL]),
        "C3" => HumainCentMs(),
        "C4" => MemeGraineCourse(),
        "C5" => SansVueIdentique(),
        "D1" => VoitureLente(),
        "R1" => Depassement(),
        "R2" => CoteACote(),
        "R3" => Defense(),
        "R4" => DrapeauBleu(),
        "R5" => DrapeauJaune(),
        "R6" => DepartSeizeVoitures([1UL, 2UL, 3UL, 4UL]),
        "R7" => RetourEnPiste(),
        "R8" => MemeCourse(),
        _ => throw new ArgumentException($"scénario inconnu : {id} (attendus : {string.Join(", ", ScenarioIds)})", nameof(id)),
    };
}
