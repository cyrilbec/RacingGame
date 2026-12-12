using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Prompt 08 du plan 109 : déploiement des quatre voitures basculées en grille mixte. Chaque voiture est chargée avec chacune de ses
/// montes, dans son mode livré (bloc <c>physicsModel</c>) et dans son mode d'origine (copie <c>variants/&lt;id&gt;.historique.json</c>,
/// retour arrière) ; les grilles mêlent les deux modes. Les références sont structurelles (égalité au bit série/parallèle, voitures
/// historiques identiques à une grille historique, signatures, empreintes enregistrées), jamais une mesure comparée à un littéral.
/// </summary>
/// <summary>Modes des 31 adversaires du peloton du banc.</summary>
internal enum PackMode { Mixed, AllModern, AllHistorical }

internal static class ParcGrilleMixte
{
    private static readonly string[] Cars = ["indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", "2024_porsche_992_gt3_r"];

    internal static void Register(Action<string, Action> run, string packagesDirectory, Func<StageSetup> sebring)
    {
        run("parc : grille mixte montes : chaque voiture avec chacune de ses montes, mode livré et mode d'origine, sans dérive du pas",
            () => Montes(packagesDirectory));
        run("parc : grille mixte quatre voitures : série = parallèle au bit, historiques = grille historique, joueur de chaque voiture",
            () => Coexistence(packagesDirectory));
        run("parc : grille mixte retour arrière : une voiture revient à son manifeste d'origine, les autres gardent leurs bits, empreintes enregistrées",
            () => RetourArriere(packagesDirectory));
        run("parc : grille mixte Reset et LoadState : état du mode de chaque voiture, refus croisé entre modes",
            () => ResetEtat(packagesDirectory));
        run("parc : grille mixte rejeu : signature de grille, refus croisé, rejeu d'avant le bloc, empreinte de configuration",
            () => Rejeu(packagesDirectory));
        run("parc : grille mixte trajectoires optimales : signature par voiture, fichier d'un autre mode ignoré avec AVERT, aucun fichier livré périmé",
            () => Trajectoires(packagesDirectory));
        run("parc : grille mixte circuit mouillé : 31 adversaires des quatre voitures en modes alternés, série = parallèle au bit",
            () => Circuit(packagesDirectory, sebring()));
    }

    // ---- chargement ----------------------------------------------------------------------------------------------------

    private static string Manifest(string packagesDirectory, string id) => Path.Combine(packagesDirectory, id, "vehicle.json");

    private static string HistoricalManifest(string id) =>
        Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "..", "variants", id + ".historique.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    /// <summary>Une voiture dans un mode : manifeste livré (nouveau) ou copie d'origine (historique).</summary>
    private static (VehicleConfiguration Configuration, VehicleSpecs Specs) Load(string packagesDirectory, string id, bool modern, string? compound = null)
    {
        VehicleConfiguration configuration = Configuration(modern ? Manifest(packagesDirectory, id) : HistoricalManifest(id));
        return (configuration, configuration.ToVehicleSpecs(tireCompound: compound));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : grille mixte : " + message);
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static string Short(string id) => id switch
    {
        "indycar_2026_road" => "IndyCar",
        "mercedes_amg_gt3" => "AMG",
        "porsche_992_gt3_cup" => "Cup",
        _ => "GT3 R"
    };

    // ---- montes --------------------------------------------------------------------------------------------------------

    private static void Montes(string packagesDirectory)
    {
        var maneuver = AdversairesScenarios.Find("acceleration-en-virage-antipatinage");
        foreach (string id in Cars)
        {
            VehicleConfiguration modern = Configuration(Manifest(packagesDirectory, id)), historical = Configuration(HistoricalManifest(id));
            Require(PhysicsModelConfiguration.RevisionOf(modern) == PhysicsModelRevision.Current && PhysicsModelConfiguration.RevisionOf(historical) == 0,
                $"{Short(id)} : le manifeste livré doit porter la révision {PhysicsModelRevision.Current}, la copie d'origine la révision 0");
            string[] compounds = modern.TireCompoundOptions.Select(o => o.Name).ToArray();
            Require(compounds.Length > 0 && compounds.SequenceEqual(historical.TireCompoundOptions.Select(o => o.Name)),
                $"{Short(id)} : montes {string.Join(", ", compounds)} différentes de celles de la copie d'origine ({string.Join(", ", historical.TireCompoundOptions.Select(o => o.Name))})");
            foreach (string compound in compounds)
                foreach (bool isModern in new[] { true, false })
                {
                    VehicleSpecs specs = (isModern ? modern : historical).ToVehicleSpecs(tireCompound: compound);
                    Require(specs.IsValid, $"{Short(id)} {compound} ({(isModern ? "livré" : "origine")}) : spécifications invalides");
                    Require((specs.PhysicsModel is not null) == isModern, $"{Short(id)} {compound} : le bloc physicsModel ne suit pas le manifeste ({(isModern ? "livré" : "origine")})");
                    using PhysicsSession session = new(AdversairesScenarios.Solver(specs, opponent: false), new AdversairesScenarios.ManeuverDriver(maneuver, specs.SteeringRatio), rate: new SimulationRate(1000));
                    session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
                    PublishedStep last = default;
                    for (int tick = 0; tick < 3000; tick++) last = session.Advance();
                    VehicleState state = last.Vehicle.State;
                    Require(IsFinite(state.PositionMeters) && IsFinite(state.LinearVelocityMps),
                        $"{Short(id)} {compound} ({(isModern ? "livré" : "origine")}) : état non fini après 3 s");
                    Console.WriteLine($"  ~ {Short(id)} {compound} ({(isModern ? "livré" : "origine")}) : {state.LinearVelocityMps.Length():F1} m/s après 3 s");
                    Require(state.LinearVelocityMps.Length() > 1f && state.LinearVelocityMps.Length() < 120f,
                        $"{Short(id)} {compound} ({(isModern ? "livré" : "origine")}) : vitesse {state.LinearVelocityMps.Length():F1} m/s hors de 1 à 120 m/s après 3 s de la manœuvre d'accélération en virage");
                }
            Console.WriteLine($"  {Short(id)} : {compounds.Length} monte(s) ({string.Join(", ", compounds)}), livré et origine chargés et avancés sans dérive");
        }
    }

    // ---- coexistence ---------------------------------------------------------------------------------------------------

    private static PhysicsSession Grid((VehicleSpecs Specs, bool Modern)[] cars, int workers, int hz = 1000)
    {
        var maneuver = AdversairesScenarios.Find("acceleration-en-virage-antipatinage");
        IDriverCommandSource Driver(VehicleSpecs specs) => new AdversairesScenarios.ManeuverDriver(maneuver, specs.SteeringRatio);
        PhysicsSession session = new(AdversairesScenarios.Solver(cars[0].Specs, opponent: false), Driver(cars[0].Specs), rate: new SimulationRate(hz));
        for (int car = 1; car < cars.Length; car++)
            session.AddOpponent(AdversairesScenarios.Solver(cars[car].Specs, opponent: true), Driver(cars[car].Specs), AdversairesScenarios.Pose(cars[car].Specs, 0f, 200f * car));
        session.ConfigureOpponentWorkers(workers);
        session.Reset(AdversairesScenarios.Pose(cars[0].Specs, 0f, 0f));
        return session;
    }

    private sealed record GridRun(List<string> Hashes, List<byte[]> Opponents, List<string> Players, byte[] State, long Parallel, OpponentScheduler? Scheduler);

    private static GridRun Advance(PhysicsSession session, int ticks)
    {
        List<string> hashes = [], players = [];
        List<byte[]> opponents = [];
        for (int tick = 0; tick < ticks; tick++)
        {
            PublishedStep step = session.Advance();
            players.Add(PasLegerScenarios.Hash(in step));
            hashes.Add(players[^1] + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
            opponents.Add(PasLegerScenarios.OpponentBytes(in step));
        }
        byte[] state = new byte[session.StateSizeBytes];
        session.SaveState(state);
        return new GridRun(hashes, opponents, players, state, session.ParallelOpponentSteps, session.Scheduler);
    }

    private static void Coexistence(string packagesDirectory)
    {
        const int ticks = 1200, opponentCount = 8;
        Dictionary<(string, bool), VehicleSpecs> specsOf = [];
        VehicleSpecs Specs(string id, bool modern) =>
            specsOf.TryGetValue((id, modern), out VehicleSpecs known) ? known : specsOf[(id, modern)] = Load(packagesDirectory, id, modern).Specs;

        for (int player = 0; player < Cars.Length; player++)
            foreach (bool playerModern in new[] { true, false })
            {
                // Joueur d'une des quatre voitures ; adversaires 0, 2, 4, 6 en mode nouveau et 1, 3, 5, 7 en mode d'origine, voitures tournantes.
                string label = $"joueur {Short(Cars[player])} {(playerModern ? "livré" : "origine")}";
                (VehicleSpecs, bool)[] mixed = new (VehicleSpecs, bool)[1 + opponentCount], allHistorical = new (VehicleSpecs, bool)[1 + opponentCount];
                mixed[0] = (Specs(Cars[player], playerModern), playerModern);
                allHistorical[0] = (Specs(Cars[player], false), false);
                for (int k = 0; k < opponentCount; k++)
                {
                    string id = Cars[(player + 1 + k) % Cars.Length];
                    bool modern = k % 2 == 0;
                    mixed[1 + k] = (Specs(id, modern), modern);
                    allHistorical[1 + k] = (Specs(id, false), false);
                }
                GridRun serial = Advance(Grid(mixed, 0), ticks), parallel = Advance(Grid(mixed, 2), ticks), reference = Advance(Grid(allHistorical, 0), ticks);
                OpponentScheduler scheduler = serial.Scheduler ?? throw new InvalidOperationException($"parc : grille mixte : {label} : aucun adversaire planifié");
                for (int k = 0; k < opponentCount; k++)
                    Require(scheduler.IsScheduled(k) == (k % 2 == 0), $"{label} : l'adversaire {k} ({Short(Cars[(player + 1 + k) % Cars.Length])}) est {(scheduler.IsScheduled(k) ? "planifié" : "historique")} contre le mode attendu");
                Require(reference.Scheduler is null, $"{label} : une grille historique ne doit pas porter de planification");
                Require(parallel.Parallel > 0, $"{label} : le passage à 2 travailleurs n'a fait aucun pas parallèle");
                for (int tick = 0; tick < ticks; tick++)
                    Require(serial.Hashes[tick] == parallel.Hashes[tick], $"{label} : série et parallèle diffèrent au tick {tick + 1}");
                if (!serial.State.AsSpan().SequenceEqual(parallel.State))
                {
                    // Les octets de remplissage de DriverInputs (SaveState copie la structure brute) dépendent du niveau de compilation JIT :
                    // deux passes en série d'un même processus peuvent différer. Seuls comptent les écarts hors de ce bruit.
                    byte[] again = Advance(Grid(mixed, 0), ticks).State;
                    int real = Enumerable.Range(0, serial.State.Length).Count(o => serial.State[o] != parallel.State[o] && serial.State[o] == again[o]);
                    Require(real == 0, $"{label} : état final différent entre série et parallèle ({real} octet(s) hors remplissage ; {Difference(serial.State, parallel.State, mixed.Select(c => AdversairesScenarios.Solver(c.Item1, false).StateSizeBytes))})");
                }
                if (!playerModern)
                    for (int tick = 0; tick < ticks; tick++)
                        Require(serial.Players[tick] == reference.Players[tick], $"{label} : le joueur historique diffère d'une grille historique au tick {tick + 1}");
                int stride = serial.Opponents[0].Length / opponentCount;
                bool modeDiffers = false;
                for (int tick = 0; tick < ticks; tick++)
                    for (int k = 0; k < opponentCount; k++)
                    {
                        bool same = serial.Opponents[tick].AsSpan(k * stride, stride).SequenceEqual(reference.Opponents[tick].AsSpan(k * stride, stride));
                        if (k % 2 == 1) Require(same, $"{label} : l'adversaire historique {k} ({Short(Cars[(player + 1 + k) % Cars.Length])}) diffère de la grille historique au tick {tick + 1}");
                        else modeDiffers |= !same;
                    }
                Require(modeDiffers, $"{label} : les adversaires du mode nouveau avancent comme des historiques (planification à 550 Hz sans effet)");
                Console.WriteLine($"  {label} : 8 adversaires (0, 2, 4, 6 livrés), série = parallèle sur {ticks} ticks, historiques = grille historique");
            }
    }

    /// <summary>Premier octet qui diffère entre deux états de session, rapporté à la voiture qui le porte (ordre de la grille, joueur d'abord).</summary>
    private static string Difference(byte[] a, byte[] b, IEnumerable<int> carSizes)
    {
        int first = -1, count = 0;
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            if (a[i] != b[i]) { if (first < 0) first = i; count++; }
        int car = 0, start = 0;
        foreach (int size in carSizes)
        {
            if (first < start + size) break;
            start += size;
            car++;
        }
        return $"{count} octet(s), premier à {first} (voiture {car} de la grille, déplacement {first - start}), tailles {a.Length}/{b.Length}";
    }

    // ---- retour arrière ------------------------------------------------------------------------------------------------

    private static void RetourArriere(string packagesDirectory)
    {
        JsonNode oldFingerprints = JsonNode.Parse(File.ReadAllText(SolverFingerprintScenarios.ReferenceFile()))!;
        JsonNode newFingerprints = JsonNode.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "solver-m1.json")))!;
        Require(newFingerprints["physicsModelRevision"]?.GetValue<int>() == PhysicsModelRevision.Current, "solver-m1.json ne porte pas la révision courante du mode nouveau");
        Require(SolverRevision.Current == 10, $"SolverRevision {SolverRevision.Current} au lieu de 10");
        var maneuver = AdversairesScenarios.Find("acceleration-en-virage-antipatinage");
        const int hz = 1000;
        foreach (string id in Cars)
            foreach ((bool modern, JsonNode reference) in new[] { (true, newFingerprints), (false, oldFingerprints) })
            {
                SolverFingerprintScenarios.Result result = SolverFingerprintScenarios.Fingerprint(Load(packagesDirectory, id, modern).Specs, maneuver, hz);
                JsonNode? entry = reference["fingerprints"]?.AsArray().FirstOrDefault(e =>
                    (string?)e?["vehicle"] == id && (int?)e?["hz"] == hz && (string?)e?["maneuver"] == maneuver.Name);
                Require(entry is not null && (string?)entry["sha256"] == result.Sha256 && (int?)entry["steps"] == result.Steps,
                    $"{Short(id)} {(modern ? "livré" : "retour arrière")} : empreinte {maneuver.Name} à {hz} Hz différente de {(modern ? "solver-m1.json" : "solver.json")}");
            }

        // Grille de quatre voitures : joueur GT3 R livré, les trois autres livrées. Chaque retour arrière ramène une voiture à son bit d'origine.
        const int ticks = 1000;
        string[] opponents = [Cars[0], Cars[1], Cars[2]];
        (VehicleSpecs, bool)[] Build(Func<string, bool> modernOf) =>
            [(Load(packagesDirectory, Cars[3], modernOf(Cars[3])).Specs, modernOf(Cars[3])), .. opponents.Select(id => (Load(packagesDirectory, id, modernOf(id)).Specs, modernOf(id)))];
        GridRun full = Advance(Grid(Build(_ => true), 0), ticks), none = Advance(Grid(Build(_ => false), 0), ticks);
        int stride = full.Opponents[0].Length / opponents.Length;
        Require(PhysicsModelSignature.Build(Cars.Select(id => new PhysicsModelCar(id, 0)).ToArray()) == PhysicsModelSignature.Legacy, "la grille d'origine doit porter la signature legacy");
        for (int back = 0; back < opponents.Length; back++)
        {
            GridRun rolled = Advance(Grid(Build(id => id != opponents[back]), 0), ticks);
            for (int tick = 0; tick < ticks; tick++)
                for (int k = 0; k < opponents.Length; k++)
                {
                    ReadOnlySpan<byte> expected = (k == back ? none : full).Opponents[tick].AsSpan(k * stride, stride);
                    Require(rolled.Opponents[tick].AsSpan(k * stride, stride).SequenceEqual(expected),
                        $"retour arrière de la {Short(opponents[back])} : {Short(opponents[k])} {(k == back ? "n'a pas les bits d'une voiture d'origine" : "a changé alors qu'elle n'a pas été touchée")} (tick {tick + 1})");
                }
            string signature = PhysicsModelSignature.Build([new(Cars[3], 1), .. opponents.Select((id, k) => new PhysicsModelCar(id, k == back ? 0 : 1))]);
            Require(signature.Contains($"{opponents[back]}:0", StringComparison.Ordinal) && signature.Count(c => c == '1') >= 3, $"signature après retour arrière de la {Short(opponents[back])} : {signature}");
            Console.WriteLine($"  retour arrière {Short(opponents[back])} : bits d'origine, autres voitures inchangées ({signature})");
        }
    }

    // ---- Reset et LoadState ---------------------------------------------------------------------------------------------

    private static void ResetEtat(string packagesDirectory)
    {
        foreach (string id in Cars)
        {
            (_, VehicleSpecs modern) = Load(packagesDirectory, id, true);
            (_, VehicleSpecs old) = Load(packagesDirectory, id, false);
            VehicleSimulator car = AdversairesScenarios.Solver(modern, opponent: false), twin = AdversairesScenarios.Solver(modern, opponent: false), before = AdversairesScenarios.Solver(old, opponent: false);
            Require(car.ModelState is { Revision: 1 } && car.PhysicsModelRevision == 1 && before.ModelState is null && before.PhysicsModelRevision == 0,
                $"{Short(id)} : le mode du solveur ne suit pas son manifeste");
            VehicleSpawn spawn = AdversairesScenarios.Pose(modern, 0f, 0f);
            car.Reset(spawn); twin.Reset(spawn); before.Reset(AdversairesScenarios.Pose(old, 0f, 0f));
            Require(PhysiqueModeleScenarios.AllZero(car.ModelState!), $"{Short(id)} : les états du mode nouveau ne sont pas à leur valeur initiale après Reset");
            car.ModelState!.WheelTravelMeters[1] = .012f; car.ModelState.CarcassTwistRadians[2] = .01f; car.ModelState.SubRatePhase = 3;
            byte[] saved = new byte[car.StateSizeBytes];
            car.SaveState(saved);
            car.Reset(spawn);
            Require(PhysiqueModeleScenarios.AllZero(car.ModelState!), $"{Short(id)} : Reset ne remet pas les états du mode nouveau à zéro");
            car.LoadState(saved);
            byte[] restored = new byte[car.StateSizeBytes];
            car.SaveState(restored);
            Require(saved.AsSpan().SequenceEqual(restored), $"{Short(id)} : LoadState ne restitue pas l'état au bit près");
            twin.LoadState(saved);
            byte[] oldBefore = new byte[before.StateSizeBytes];
            before.SaveState(oldBefore);
            Require(Throws<InvalidDataException>(() => before.LoadState(saved)), $"{Short(id)} : la voiture d'origine doit refuser l'état du mode nouveau");
            byte[] oldAfter = new byte[before.StateSizeBytes];
            before.SaveState(oldAfter);
            Require(oldBefore.AsSpan().SequenceEqual(oldAfter), $"{Short(id)} : le refus a modifié la voiture d'origine");
            Require(Throws<ArgumentException>(() => car.LoadState(oldBefore)), $"{Short(id)} : la voiture livrée doit refuser l'état d'une voiture d'origine");
        }

        // Session des quatre voitures, modes alternés : Reset, sauvegarde et restauration de chaque voiture et de la planification.
        (VehicleSpecs, bool)[] grid = [.. Cars.Select((id, i) => (Load(packagesDirectory, id, i % 2 == 0).Specs, i % 2 == 0)), (Load(packagesDirectory, Cars[3], true).Specs, true)];
        PhysicsSession session = Grid(grid, 0);
        GridRun first = Advance(session, 300);
        byte[] snapshot = new byte[session.StateSizeBytes];
        session.SaveState(snapshot);
        List<string> expected = Advance(session, 200).Hashes;
        session.LoadState(snapshot);
        byte[] restoredSnapshot = new byte[session.StateSizeBytes];
        session.SaveState(restoredSnapshot);
        Require(snapshot.AsSpan().SequenceEqual(restoredSnapshot), "LoadState de la session ne restitue pas l'état sauvegardé au bit près");
        List<string> replayed = Advance(session, 200).Hashes;
        for (int i = 0; i < expected.Count; i++) Require(expected[i] == replayed[i], $"après LoadState de la session, le tick {i + 1} diffère");
        Require(first.Scheduler is not null, "la grille mixte n'est pas planifiée");
        // Reset de la session : les accumulateurs reviennent à (i × 618) mod 1 000.
        session.Reset(AdversairesScenarios.Pose(grid[0].Item1, 0f, 0f));
        Require(Enumerable.Range(0, grid.Length - 1).All(i => session.Scheduler!.Accumulator(i) == OpponentScheduler.InitialAccumulator(i, 1000) && session.Scheduler.TicksSinceStep(i) == 0),
            "Reset de la session ne remet pas les accumulateurs à leur phase de départ");
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
    }

    // ---- rejeu ---------------------------------------------------------------------------------------------------------

    private static void Rejeu(string packagesDirectory)
    {
        string Signature(Func<string, int> revisionOf, params string[] ids) =>
            PhysicsModelSignature.Build([.. ids.Select(id => new PhysicsModelCar(id, revisionOf(id)))]);
        string mixed = Signature(id => id is "indycar_2026_road" or "porsche_992_gt3_cup" ? 1 : 0, Cars);
        Require(mixed == "m1|opp=550|indycar_2026_road:1,mercedes_amg_gt3:0,porsche_992_gt3_cup:1,2024_porsche_992_gt3_r:0", $"signature de grille mixte {mixed}");
        Require(Signature(_ => 0, Cars) == "legacy", "une grille des copies d'origine doit porter legacy");
        foreach (string id in Cars)
        {
            Require(Signature(_ => PhysicsModelConfiguration.RevisionOf(Configuration(Manifest(packagesDirectory, id))), id) == $"m1|opp=550|{id}:1",
                $"{Short(id)} : la signature de la voiture seule doit être m1|opp=550|{id}:1");
            Require(Signature(_ => PhysicsModelConfiguration.RevisionOf(Configuration(HistoricalManifest(id))), id) == "legacy", $"{Short(id)} : la copie d'origine doit porter legacy");
        }

        string stageSha = ReplayHash.Sha256Hex("s"u8.ToArray());
        string ShaOf(string path) => ReplayHash.Sha256Hex(File.ReadAllBytes(path));
        ReplayHeader Header(string id, string signature, string sha) => new()
        {
            VehicleId = id, StageId = "s", PhysicsHz = 1000, VehicleConfigSha256 = sha, StageConfigSha256 = stageSha, PhysicsModelSignature = signature
        };
        foreach (string id in Cars)
        {
            string modernSha = ShaOf(Manifest(packagesDirectory, id)), oldSha = ShaOf(HistoricalManifest(id));
            string solo = $"m1|opp=550|{id}:1";
            ReplayEnvironment Environment(string signature, string sha) => ReplayEnvironment.Current(id, "s", sha, stageSha, 1000, signature);
            Require(modernSha != oldSha, $"{Short(id)} : l'empreinte de configuration du manifeste livré doit différer de celle de la copie d'origine");
            // Même mode : exact. Autre mode : refus nommant les deux signatures (changer de mode refuse, pas un avertissement).
            Require(ReplayCompatibility.Check(Header(id, solo, modernSha), Environment(solo, modernSha)).Kind == ReplayVerdictKind.Exact, $"{Short(id)} : un rejeu du mode livré doit être Exact");
            foreach ((string recorded, string recordedSha, string session, string sessionSha, string what) in new[]
                     {
                         (solo, modernSha, "legacy", oldSha, "rejeu du mode livré lu après retour arrière"),
                         ("legacy", oldSha, solo, modernSha, "rejeu d'avant la bascule lu par la voiture livrée"),
                         (mixed, modernSha, solo, modernSha, "rejeu d'une grille mixte lu par la voiture seule")
                     })
            {
                ReplayVerdict verdict = ReplayCompatibility.Check(Header(id, recorded, recordedSha), Environment(session, sessionSha));
                Require(verdict.Kind == ReplayVerdictKind.Refus && verdict.Message.Contains(recorded, StringComparison.Ordinal) && verdict.Message.Contains(session, StringComparison.Ordinal),
                    $"{Short(id)} : {what} doit être refusé en nommant les deux signatures ({verdict.Kind} : {verdict.Message})");
            }
            // Un rejeu d'avant le bloc (legacy) reste Exact sur une session de la copie d'origine ; un paramètre changé donne un avertissement.
            Require(ReplayCompatibility.Check(Header(id, "legacy", oldSha), Environment("legacy", oldSha)).Kind == ReplayVerdictKind.Exact, $"{Short(id)} : un rejeu d'avant le bloc doit être Exact sur la copie d'origine");
            Require(ReplayCompatibility.Check(Header(id, solo, oldSha), Environment(solo, modernSha)).Kind == ReplayVerdictKind.Avertissement, $"{Short(id)} : même mode, empreinte différente : avertissement attendu");
        }
        Console.WriteLine($"  signature de la grille des quatre voitures {mixed}");
        Console.WriteLine("  ~ rejeu : l'hôte compare la signature de la grille enregistrée (joueur et adversaires) à celle du véhicule seul (HostReplay) : un rejeu enregistré avec des adversaires du mode nouveau est refusé en rejeu solo, par construction de C1");
    }

    // ---- trajectoires optimales ------------------------------------------------------------------------------------------

    private static void Trajectoires(string packagesDirectory)
    {
        string stagesDirectory = Path.Combine(Path.GetDirectoryName(packagesDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))!, "stages");
        string[] shipped = Directory.Exists(stagesDirectory) ? Directory.GetFiles(stagesDirectory, "*.optimal.json", SearchOption.AllDirectories) : [];
        Console.WriteLine($"  trajectoires optimales livrées : {shipped.Length} fichier(s) ; aucun générateur d'écriture dans le dépôt (--ai-optimal-refine absent), donc rien à régénérer");
        foreach (string path in shipped)
        {
            OptimalTrajectory file = OptimalTrajectoryFile.Load(path);
            string manifest = Manifest(packagesDirectory, file.VehicleId);
            string current = PhysicsModelSignature.Build([new PhysicsModelCar(file.VehicleId, PhysicsModelConfiguration.RevisionOf(Configuration(manifest)))]);
            Require(OptimalTrajectoryFile.IsUsable(file, current, out string? warning), $"{path} : fichier ignoré à la lecture ({warning})");
        }
        string folder = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-grille-"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string id in Cars)
            {
                string modern = PhysicsModelSignature.Build([new(id, PhysicsModelRevision.Current)]);
                OptimalTrajectory Trajectory(string? signature) => new()
                {
                    StageId = "sebring", VehicleId = id, SourceHash = "0", LineOffsetsMeters = [0f], TargetSpeedMps = [10f],
                    SteerFeedforwardRad = [0f], LongitudinalFeedforward = [0f], ReferenceCurvature = [0f],
                    Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 50f), LocalOptimality = new OptimalLocalOptimality(1, 1f, 1f, 1f, 1f, 0d),
                    ModelSignature = signature
                };
                string oldPath = Path.Combine(folder, id + ".old.json"), newPath = Path.Combine(folder, id + ".new.json");
                OptimalTrajectoryFile.Save(oldPath, Trajectory("legacy"));
                OptimalTrajectoryFile.Save(newPath, Trajectory(modern));
                OptimalTrajectory legacyFile = OptimalTrajectoryFile.Load(oldPath), modernFile = OptimalTrajectoryFile.Load(newPath);
                Require(!OptimalTrajectoryFile.IsUsable(legacyFile, modern, out string? warning) && warning is not null && warning.Contains("--ai-optimal-refine", StringComparison.Ordinal) &&
                        warning.Contains("legacy", StringComparison.Ordinal) && warning.Contains(modern, StringComparison.Ordinal),
                    $"{Short(id)} : un tour conduit en mode d'origine doit être ignoré par la voiture livrée avec un AVERT nommant les deux modes ({warning})");
                Require(OptimalTrajectoryFile.IsUsable(modernFile, modern, out _) && !OptimalTrajectoryFile.IsUsable(modernFile, PhysicsModelSignature.Legacy, out _),
                    $"{Short(id)} : le tour régénéré en mode livré doit servir la voiture livrée seulement");
                Require(OptimalTrajectoryFile.IsUsable(legacyFile, PhysicsModelSignature.Legacy, out _),
                    $"{Short(id)} : après retour arrière, le tour d'origine doit servir de nouveau la voiture");
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // ---- circuit mouillé -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Session de 31 adversaires IA des quatre voitures sur Sebring sous pluie, gomme active, joueur GT3 R livré : modes alternés
    /// de sorte que chaque voiture paraisse dans les deux modes (ou tous livrés, ou tous d'origine, selon <paramref name="mode"/>). Partagée avec le banc temps réel du peloton.
    /// </summary>
    internal static ComposedSession ComposePack(string packagesDirectory, StageSetup dry, int hz, int workers, bool wet, PackMode mode = PackMode.Mixed)
    {
        StageSetup stage = wet ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        (VehicleConfiguration configuration, VehicleSpecs specs) = Load(packagesDirectory, Cars[3], true);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver(string id, in VehicleSpecs of) => new AiDriver(in of, line, AiDriverScenarios.CapabilityOf(id, in of), .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        float length = stage.Course.Road.Length;
        List<VehicleSpawn> spawns = [.. GridSpawns.Behind(stage, player, ParallelismeScenarios.GridOpponents)];
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 5f, 0f));
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, length - 5f, 0f));
        for (int k = 1; k <= 8; k++) spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 150f * k, k % 2 == 0 ? 2f : -2f));
        Require(spawns.Count == ParallelismeScenarios.OpponentTotal, $"{spawns.Count} poses au lieu de {ParallelismeScenarios.OpponentTotal}");
        string[] ids = new string[spawns.Count];
        VehicleSpecs[] opponentSpecs = new VehicleSpecs[spawns.Count];
        OpponentRequest[] opponents = new OpponentRequest[spawns.Count];
        for (int i = 0; i < spawns.Count; i++)
        {
            ids[i] = Cars[i % Cars.Length];
            bool modern = mode == PackMode.AllModern || (mode == PackMode.Mixed && (i + i / Cars.Length) % 2 == 0);
            (VehicleConfiguration opponentConfiguration, opponentSpecs[i]) = Load(packagesDirectory, ids[i], modern);
            opponents[i] = new OpponentRequest(opponentConfiguration, opponentSpecs[i], spawns[i], null);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(Cars[3], in specs), RubberLevel: 1f, Opponents: opponents,
            OpponentDriverFactory: index => NewDriver(ids[index], in opponentSpecs[index])));
        composed.Session.ConfigureOpponentWorkers(workers);
        composed.Session.Reset(composed.Spawn);
        return composed;
    }

    private static void Circuit(string packagesDirectory, StageSetup dry)
    {
        const int hz = 1000;
        (List<string> Publications, WaterBudget Budget, string RubberHash, long Parallel, int Scheduled) Run(int workers)
        {
            ComposedSession composed = ComposePack(packagesDirectory, dry, hz, workers, wet: true);
            PhysicsSession session = composed.Session;
            List<string> publications = [];
            for (long tick = 0; tick < 2L * hz;)
            {
                PublishedStep step = session.AdvanceBatch(out _);
                tick = step.Tick;
                publications.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
            }
            Require(composed.Water is not null && composed.Rubber is not null, "la pluie et la gomme doivent être actives");
            int scheduled = session.Scheduler is { } scheduler ? Enumerable.Range(0, session.OpponentCount).Count(scheduler.IsScheduled) : 0;
            return (publications, composed.Water!.Budget, Convert.ToHexString(composed.Rubber!.Grid.ContentHash()), session.ParallelOpponentSteps, scheduled);
        }

        var serial = Run(0);
        var parallel = Run(2);
        Require(serial.Scheduled is > 0 and < ParallelismeScenarios.OpponentTotal, $"{serial.Scheduled} adversaires planifiés sur {ParallelismeScenarios.OpponentTotal} : la grille doit être mixte");
        Require(serial.Scheduled == parallel.Scheduled, "le nombre d'adversaires planifiés change avec les travailleurs");
        Require(parallel.Parallel > 0, "le passage à 2 travailleurs n'a fait aucun pas parallèle");
        Require(serial.Publications.Count == parallel.Publications.Count, $"{serial.Publications.Count} lots en série, {parallel.Publications.Count} en parallèle");
        for (int i = 0; i < serial.Publications.Count; i++)
            Require(serial.Publications[i] == parallel.Publications[i], $"publication différente au lot {i}");
        Require(serial.Budget == parallel.Budget, $"water.Budget différent ({serial.Budget} contre {parallel.Budget})");
        Require(serial.RubberHash == parallel.RubberHash, "grilles de gomme différentes en fin de parcours");
        Console.WriteLine($"  {serial.Scheduled} adversaires du mode nouveau sur {ParallelismeScenarios.OpponentTotal}, série = parallèle sur {serial.Publications.Count} lots, eau et gomme égales");
    }
}
