using System.Diagnostics;
using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <summary>Contrôle de l'outil : mesures reproductibles, écriture limitée aux nombres visés, chaque réglage chargé et suivi d'effet.</summary>
public static class Check
{
    public static int Run()
    {
        int failed = 0;
        object gate = new();
        // Détails à 1,5 : à 1, leur coupure n'a pas d'effet par construction.
        Player player = Player.Neutral with { Settings = Player.Neutral.Settings with { DetailGain = 1.5f } };
        void Say(bool ok, string text)
        {
            lock (gate)
            {
                Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {text}");
                if (!ok) failed++;
            }
        }
        Parallel.ForEach(Project.Vehicles(), id =>
        {
            VehicleFile car = new(id);
            Built file = car.Build(new Variant(), player);
            double[] Numbers(Built built, params string[] only) => [.. Bench.Run(built, player, only).SelectMany(r => r.Metrics).Select(m => m.Value)];
            string[] quick = ["limite", "vibreur", "arret", "freinage"];
            double[] reference = Numbers(file, quick);
            Say(reference.SequenceEqual(Numbers(file, quick)), $"{id} : deux mesures identiques");
            Parallel.ForEach(Knob.All, knob =>
            {
                if (knob.Origin(car, player) is not { } origin) return;
                (double min, double max) = knob.Range(origin);
                bool moves = false;
                foreach (double value in new[] { min, max })
                {
                    if (Math.Abs(value - origin) < 1e-12) continue;
                    try
                    {
                        Variant variant = new([KeyValuePair.Create(knob.Key, value)]);
                        // Un bout de plage peut être sans effet (assistance déjà loin de son plafond), pas les deux.
                        moves |= !reference.SequenceEqual(Numbers(car.Build(variant, player), quick));
                        if (knob.IsPlayer) continue;
                        string[] before = car.Preview(new Variant()).Split('\n'), after = car.Preview(variant).Split('\n');
                        int changed = Math.Abs(before.Length - after.Length) + before.Zip(after).Count(l => l.First != l.Second);
                        if (car.Read(knob.Key) is not null && changed != 1) Say(false, $"{id} : écrire {knob.Name} change {changed} lignes");
                    }
                    catch (Exception e) when (e is InvalidDataException or ArgumentException) { Say(false, $"{id} : {knob.Name} = {JsonPath.Format(value)} refusé : {e.Message}"); }
                }
                if (!moves) Say(false, $"{id} : {knob.Name} ne change aucune mesure");
            });
            Say(true, $"{id} : réglages parcourus");
        });
        Console.WriteLine(failed == 0 ? "Outil en ordre." : $"{failed} écart(s).");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>
    /// Contrôle avec le vrai jeu, sans image ni périphérique et avec un dossier utilisateur vide : liaison, bascule, réglage en roulant,
    /// relecture du fichier et retour au point.
    /// </summary>
    public static int RunGame(string vehicle, string stage)
    {
        string user = Path.Combine(Path.GetTempPath(), $"car_workshop-{Environment.ProcessId}");
        Directory.CreateDirectory(user);
        Environment.SetEnvironmentVariable("RACINGGAME_USERDATA", user);
        string file = Project.VehicleFile(vehicle);
        byte[] original = File.ReadAllBytes(file);
        Process? game = null;
        try
        {
            using Session session = new(new Game(), Player.Neutral, new VehicleFile(vehicle));
            List<string> said = [];
            session.Changed += () => { if (said.LastOrDefault() != session.Status) said.Add(session.Status); };
            Stopwatch clock = Stopwatch.StartNew();
            string error = Launcher.Start(vehicle, stage, hidden: true, p => game = p).GetAwaiter().GetResult();
            if (error.Length > 0) return Fail(error);

            bool Wait(string what, Func<bool> done, int seconds = 10)
            {
                double end = clock.Elapsed.TotalSeconds + seconds;
                while (!done())
                {
                    session.Update();
                    if (clock.Elapsed.TotalSeconds > end || game!.HasExited)
                    {
                        Fail($"{what} ; {(game!.HasExited ? "le jeu s'est fermé" : "délai dépassé")}. Journal : {Project.Output("jeu.log")}. Avis : {string.Join(" | ", said)}");
                        return false;
                    }
                    Thread.Sleep(10);
                }
                Console.WriteLine($"PASS  {what} ({clock.Elapsed.TotalSeconds:0.0} s)");
                return true;
            }
            bool Rolls(int slot) => session.Points.Count > 0 && session.Points[^1].Slot == slot;

            if (!Wait($"partie reliée : {vehicle} à {stage}", () => session.Hello is not null, 150)) return 1;
            if (!Wait("relevés reçus, B roule", () => Rolls(1), 60)) return 1;
            session.Toggle();
            if (!Wait("bascule sur A", () => Rolls(0))) return 1;
            session.Set(Knob.All.First(k => k.Key.EndsWith("system.frictionNm", StringComparison.Ordinal)), .3);
            session.Toggle();
            if (!Wait("bascule sur B modifié", () => Rolls(1))) return 1;
            // Un saut de ligne ajouté suffit à une relecture ; le fichier est remis tel quel à la fin.
            File.WriteAllBytes(file, [.. original, (byte)'\n']);
            if (!Wait("vehicle.json relu en roulant", () => said.Contains("vehicle.json relu."))) return 1;
            session.Mark();
            if (!Wait("point retenu", () => said.Contains("Point de retour retenu"))) return 1;
            session.Points.Clear();
            session.Return();
            if (!Wait("deux secondes de relevés après le retour", () => session.Points.Count > 2 * session.Rate)) return 1;
            if (said.FirstOrDefault(s => s.Contains("refusé") || s.Contains("relance")) is { } refused) return Fail(refused);
            Console.WriteLine("Lien avec le jeu en ordre.");
            return 0;
        }
        finally
        {
            File.WriteAllBytes(file, original);
            if (game is { HasExited: false })
            {
                game.Kill(entireProcessTree: true);
                game.WaitForExit();
            }
            game?.Dispose();
            Directory.Delete(user, true);
        }
    }

    private static int Fail(string text)
    {
        Console.WriteLine($"FAIL  {text}");
        return 1;
    }
}
