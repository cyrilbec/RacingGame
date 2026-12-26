using System.Diagnostics;

namespace CarWorkshop;

/// <summary>Usage sans fenêtre : mesurer, balayer, lister et relire les notes.</summary>
public static class Cli
{
    private const string Usage = """
        car_workshop                                         ouvre la fenêtre
        car_workshop mesurer <voiture> [réglage=valeur ...]  mesure la voiture du fichier, et l'essai s'il y en a un
        car_workshop balayer <voiture> <réglage> <v1> <v2> [...]   une colonne par valeur
        car_workshop reglages <voiture>                      réglages connus, valeur du fichier et plage
        car_workshop ecrire <voiture> <réglage=valeur> [...] écrit dans vehicle.json (seuls ces nombres changent)
        car_workshop notes                                   remarques prises en roulant
        car_workshop verifier                                contrôle l'outil
        car_workshop verifier jeu [voiture] [circuit]        contrôle le lien avec le vrai jeu, sans image ni volant

        Options : --essais limite,centre,...   --neutre (sans les réglages FFB du joueur)
        <voiture> : fragment de l'identifiant. <réglage> : fin de la clé, ou chemin JSON complet de vehicle.json.
        """;

    public static int Run(string[] args)
    {
        List<string> words = [.. args];
        try
        {
            bool neutral = words.Remove("--neutre");
            string[] only = [];
            if (words.IndexOf("--essais") is int at and >= 0 && at + 1 < words.Count)
            {
                only = words[at + 1].Split(',', StringSplitOptions.RemoveEmptyEntries);
                words.RemoveRange(at, 2);
                if (only.FirstOrDefault(o => Bench.All.All(t => t.Key != o)) is { } unknown)
                    throw new ArgumentException($"Essai « {unknown} » inconnu : {string.Join(", ", Bench.All.Select(t => t.Key))}.");
            }
            Player player = neutral ? Player.Neutral : Player.Load();
            VehicleFile Car() => new(Project.Find(words.Count > 1 ? words[1] : throw new ArgumentException(Usage)));
            Variant Asked() => new(words.Skip(2).Select(Variant.Parse).Select(p => KeyValuePair.Create(p.Key, p.Value)));
            switch (words.FirstOrDefault())
            {
                case "mesurer": return Measure(Car(), Asked(), player, only);
                case "balayer" when words.Count > 3: return Sweep(Car(), Knob.Resolve(words[2]), [.. words.Skip(3)], player, only);
                case "reglages": return List(Car(), player);
                case "ecrire" when words.Count > 2: Console.WriteLine($"{Car().Save(Asked())} valeur(s) écrite(s)."); return 0;
                case "notes": return ShowNotes();
                case "verifier" when words.Count > 1 && words[1] == "jeu":
                    return Check.RunGame(Project.Find(words.ElementAtOrDefault(2) ?? "gt3_r"), words.ElementAtOrDefault(3) ?? "sebring");
                case "verifier": return Check.Run();
                default: Console.WriteLine(Usage); return words.Count == 0 || words[0] is "aide" or "--aide" or "--help" ? 0 : 2;
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException or IOException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
    }

    private static int Measure(VehicleFile car, Variant variant, Player player, string[] only)
    {
        Stopwatch clock = Stopwatch.StartNew();
        Built a = car.Build(new Variant(), player), b = car.Build(variant, player);
        Result[] first = [], second = [];
        if (variant.Changes.Count == 0) first = Bench.Run(a, player, only);
        else Parallel.Invoke(() => first = Bench.Run(a, player, only), () => second = Bench.Run(b, player, only));
        Console.WriteLine($"{car.Name}{(variant.Changes.Count == 0 ? "" : $" ; essai : {variant}")}\n");
        Console.WriteLine(Report.Table(first, second.Length == 0 ? null : second, "fichier", "essai") + $"{clock.Elapsed.TotalSeconds:0.0} s");
        return 0;
    }

    private static int Sweep(VehicleFile car, string key, string[] values, Player player, string[] only)
    {
        double[] at = [.. values.Select(v => Variant.Parse($"{key}={v}").Value)];
        Built[] cars = [.. at.Select(v => car.Build(new Variant([KeyValuePair.Create(key, v)]), player))];
        Result[][] results = new Result[at.Length][];
        Parallel.For(0, at.Length, i => results[i] = Bench.Run(cars[i], player, only));
        Console.WriteLine($"{car.Name} : {Variant.Short(key)} (fichier : {(car.Read(key) is { } origin ? JsonPath.Format(origin) : "absent")})\n");
        Console.WriteLine($"{"",-34}{string.Concat(at.Select(v => $"{JsonPath.Format(v),11}"))}");
        for (int t = 0; t < results[0].Length; t++)
        {
            Console.WriteLine(results[0][t].Name);
            for (int m = 0; m < results[0][t].Metrics.Length; m++)
            {
                Metric metric = results[0][t].Metrics[m];
                Console.WriteLine($"  {metric.Name,-32}{string.Concat(results.Select(r => $"{Report.Show(r[t].Metrics[m].Value, metric.Decimals),11}"))}  {metric.Unit}  [{metric.Key}]");
            }
        }
        return 0;
    }

    private static int List(VehicleFile car, Player player)
    {
        foreach (IGrouping<string, Knob> page in Knob.All.GroupBy(k => k.Page))
        {
            Console.WriteLine(page.Key);
            foreach (Knob knob in page)
                if (knob.Origin(car, player) is { } origin)
                {
                    (double min, double max) = knob.Range(origin);
                    Console.WriteLine($"  {knob.Name,-40}{Report.Show(origin, knob.Decimals),12} {knob.Unit,-10} {Report.Show(min, knob.Decimals)} à {Report.Show(max, knob.Decimals)}\n    {knob.Key}");
                }
        }
        return 0;
    }

    private static int ShowNotes()
    {
        foreach (var (folder, note) in Notes.All())
            Console.WriteLine($"{note.Taken:g}  {note.Vehicle} à {note.Stage ?? "?"}, réglage {note.Slot} : {note.Text}\n    A : {new Variant(note.A)}\n    B : {new Variant(note.B)}\n    {folder}");
        return 0;
    }
}
