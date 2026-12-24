using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EngineSound;

/// <summary>Écrit les WAV, le script FMOD Studio qui monte les événements, le bloc « audio » du véhicule, et lance la construction.</summary>
public static class FmodExport
{
    private const double RpmMax = 20000, FloorDb = -80;
    private const int StepsPerSegment = 8;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static string BankName(string id) => "engine_" + id;

    public static void Export(Project project, string id, LoopSet set, IProgress<string>? progress = null)
    {
        string output = project.Output(id), loops = Path.Combine(output, "loops");
        if (Directory.Exists(loops)) Directory.Delete(loops, true);
        List<object> events = new();
        foreach (bool interior in new[] { false, true })
        {
            string view = interior ? "int" : "ext";
            List<object> tracks = new();
            foreach (bool onLoad in new[] { true, false })
            {
                IReadOnlyList<Loop> group = set.Group(interior, onLoad);
                double[] points = group.Select(l => l.Rpm).ToArray();
                for (int k = 0; k < group.Count; k++)
                {
                    string file = Path.Combine(loops, $"{id}_{group[k].Name}.wav");
                    Wav.Write(file, group[k].Samples);
                    double start = k == 0 ? 0 : points[k - 1], end = k == group.Count - 1 ? RpmMax : points[k + 1];
                    IReadOnlyList<double> at = CurvePositions(start, points, end);
                    tracks.Add(new
                    {
                        name = group[k].Name,
                        file = file.Replace('\\', '/'),
                        start = Math.Round(start, 2),
                        length = Math.Round(end - start, 2),
                        volume = at.Select(r => new[] { Math.Round(r, 2), Db(LoopSet.RpmGain(points, k, r)) }).ToArray(),
                        pitch = at.Select(r => new[] { Math.Round(r, 2), Semitones(r, points[k]) }).ToArray(),
                        load = Enumerable.Range(0, 11).Select(i => new[] { i / 10.0, Db(LoopSet.LoadGain(onLoad, i / 10.0)) }).ToArray()
                    });
                }
            }
            events.Add(new { name = "engine_" + view, spatial = !interior, tracks });
            string pop = Path.Combine(loops, $"{id}_{view}_pop.wav");
            Wav.Write(pop, interior ? set.PopInt : set.PopExt);
            events.Add(new { name = "backfire_" + view, spatial = !interior, oneShot = pop.Replace('\\', '/') });
            progress?.Report($"WAV écrits : vue {view}");
        }
        string data = JsonSerializer.Serialize(new { vehicle = id, bank = BankName(id), events });
        File.WriteAllText(Path.Combine(output, "build_bank.js"), "// Généré par tools/engine_sound ; ne pas modifier.\nvar DATA = " + data + ";\n" + Script, new UTF8Encoding(false));
        WriteSnippets(project, id);
        progress?.Report($"Export terminé : {output}");
    }

    private static IReadOnlyList<double> CurvePositions(double start, double[] points, double end)
    {
        SortedSet<double> at = [start, end];
        for (int i = 0; i + 1 < points.Length; i++)
            for (int s = 0; s <= StepsPerSegment; s++)
            {
                double r = points[i] * Math.Pow(points[i + 1] / points[i], s / (double)StepsPerSegment);
                if (r > start && r < end) at.Add(r);
            }
        // Sous le premier point et au-dessus du dernier, la hauteur doit continuer à suivre le régime.
        foreach (double r in new[] { points[0] * 0.5, points[0] * 0.75, points[0], points[^1], points[^1] * 1.1, points[^1] * 1.25 })
            if (r > start && r < end) at.Add(r);
        return at.ToList();
    }

    private static double Db(double gain) => Math.Round(gain <= 1e-4 ? FloorDb : Math.Max(FloorDb, 20 * Math.Log10(gain)), 2);

    private static double Semitones(double rpm, double reference) => Math.Round(Math.Clamp(12 * Math.Log2(Math.Max(rpm, 1) / reference), -24, 24), 3);

    private static void WriteSnippets(Project project, string id)
    {
        string folder = $"event:/cars/{id}/";
        JsonObject events = new()
        {
            ["engineExt"] = folder + "engine_ext", ["engineInt"] = folder + "engine_int",
            ["backfireExt"] = folder + "backfire_ext", ["backfireInt"] = folder + "backfire_int"
        };
        string[] masters = ["audio/engine_Master.strings.bank", "audio/engine_Master.bank"];
        JsonObject alone = new()
        {
            ["bank"] = $"audio/{BankName(id)}.bank",
            ["studioMasterBanks"] = new JsonArray(masters.Select(m => (JsonNode)m).ToArray()),
            ["studioEvents"] = events.DeepClone()
        };
        File.WriteAllText(Path.Combine(project.Output(id), "audio_moteur_seul.json"), alone.ToJsonString(Indented));

        if (project.Vehicle(id)?["audio"] is not JsonObject current) return;
        // Variante qui garde les autres sons de la banque d'origine (crissements, vent, transmission...).
        JsonObject merged = (JsonObject)current.DeepClone();
        List<string> all = (current["studioMasterBanks"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? new();
        if (current["bank"]?.GetValue<string>() is { } old && old != alone["bank"]!.GetValue<string>()) all.Add(old);
        all.AddRange(masters.Where(m => !all.Contains(m)));
        merged["bank"] = alone["bank"]!.DeepClone();
        merged["studioMasterBanks"] = new JsonArray(all.Select(m => (JsonNode)m).ToArray());
        JsonObject map = merged["studioEvents"] as JsonObject ?? new JsonObject();
        foreach (var pair in events) map[pair.Key] = pair.Value!.DeepClone();
        if (map.Parent is null) merged["studioEvents"] = map;
        // La banque générée suit le régime simulé : pas de mise à l'échelle.
        (merged["studioParameters"] as JsonObject)?.Remove("engineRpmScale");
        File.WriteAllText(Path.Combine(project.Output(id), "audio_complet.json"), merged.ToJsonString(Indented));
    }

    /// <summary>fmodstudiocl installé, version la plus récente qui reste lisible par le moteur du jeu (2.04) en premier.</summary>
    public static string? FindCommandLine() => new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
        .Select(f => Path.Combine(Environment.GetFolderPath(f), "FMOD SoundSystem"))
        .Where(Directory.Exists)
        .SelectMany(d => Directory.GetDirectories(d, "FMOD Studio*"))
        .Select(d => Path.Combine(d, "fmodstudiocl.exe"))
        .Where(File.Exists)
        .OrderByDescending(p => !p.Contains(" 2.05") && !p.Contains(" 3."))
        .ThenByDescending(p => p, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>Monte les événements dans le projet FMOD, construit les banques et les copie dans le dossier de sortie.</summary>
    public static async Task BuildAsync(Project project, string id, string fmodProject, IProgress<string> progress)
    {
        string cli = FindCommandLine() ?? throw new FileNotFoundException(
            "FMOD Studio introuvable. Installez FMOD Studio 2.04 (fmod.com, compte gratuit requis), puis créez un projet vide.");
        string script = Path.Combine(project.Output(id), "build_bank.js");
        if (!File.Exists(script)) throw new FileNotFoundException("Exportez d'abord les WAV et le script.");
        await Run(cli, progress, "-script", script, fmodProject);
        await Run(cli, progress, "-build", "-platforms", "Desktop", fmodProject);
        string built = Path.Combine(Path.GetDirectoryName(fmodProject)!, "Build", "Desktop");
        string target = Path.Combine(project.Output(id), "bank");
        Directory.CreateDirectory(target);
        foreach (var (from, to) in new[] { (BankName(id) + ".bank", BankName(id) + ".bank"), ("Master.bank", "engine_Master.bank"), ("Master.strings.bank", "engine_Master.strings.bank") })
        {
            string source = Path.Combine(built, from);
            if (!File.Exists(source)) throw new FileNotFoundException($"Banque absente après construction : {source}");
            if (File.GetLastWriteTimeUtc(source) < File.GetLastWriteTimeUtc(script))
                throw new InvalidDataException($"Banque plus ancienne que le script, construction sans effet : {source}");
            File.Copy(source, Path.Combine(target, to), true);
        }
        progress.Report($"Banques prêtes dans {target}");
    }

    private static async Task Run(string exe, IProgress<string> progress, params string[] args)
    {
        ProcessStartInfo info = new(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (string a in args) info.ArgumentList.Add(a);
        progress.Report($"> fmodstudiocl {string.Join(' ', args)}");
        using Process process = Process.Start(info)!;
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) progress.Report(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) progress.Report(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException($"fmodstudiocl a échoué (code {process.ExitCode}).");
    }

    /// <summary>Script FMOD Studio (ES5), à exécuter par fmodstudiocl sur un projet existant.</summary>
    private const string Script = """
        var project = studio.project;

        function folder(parent, path, name) {
            var found = project.lookup("event:/" + path);
            if (found) return found;
            var f = project.create("EventFolder");
            f.name = name;
            f.folder = parent;
            return f;
        }

        function parameter(event, name, min, max) {
            var preset = project.lookup("parameter:/" + name);
            if (preset) event.addGameParameter(preset);
            else event.addGameParameter({ name: name, type: project.parameterType.User, min: min, max: max });
            var sheet = event.parameters.filter(function (p) { return p.preset.presetOwner.name === name; })[0];
            return { sheet: sheet, game: project.lookup("parameter:/" + name).parameter };
        }

        function curve(target, property, game, points) {
            var c = target.addAutomator(property).addAutomationCurve(game);
            points.forEach(function (p) { c.addAutomationPoint(p[0], p[1]); });
        }

        var cars = folder(project.workspace.masterEventFolder, "cars", "cars");
        var car = folder(cars, "cars/" + DATA.vehicle, DATA.vehicle);

        var bank = project.lookup("bank:/" + DATA.bank);
        if (!bank) {
            bank = project.create("Bank");
            bank.name = DATA.bank;
            bank.folder = project.workspace.masterBankFolder;
        }

        DATA.events.forEach(function (def) {
            var old = project.lookup("event:/cars/" + DATA.vehicle + "/" + def.name);
            if (old) project.deleteObject(old);
            var event = project.workspace.addEvent(def.name, def.spatial);
            event.folder = car;
            event.relationships.banks.add(bank);

            if (def.oneShot) {
                var asset = project.importAudioFile(def.oneShot);
                var shot = event.addGroupTrack("pop").addSound(event.timeline, "SingleSound", 0, asset.length);
                shot.audioFile = asset;
            } else {
                var rpm = parameter(event, "rpms", 0, 20000);
                var throttle = parameter(event, "throttle", 0, 1);
                def.tracks.forEach(function (t) {
                    var track = event.addGroupTrack(t.name);
                    var sound = track.addSound(rpm.sheet, "SingleSound", t.start, t.length);
                    sound.audioFile = project.importAudioFile(t.file);
                    sound.looping = true;
                    curve(sound, "volume", rpm.game, t.volume);
                    curve(sound, "pitch", rpm.game, t.pitch);
                    curve(track.mixerGroup, "volume", throttle.game, t.load);
                });
            }
            console.log("événement créé : " + def.name);
        });

        if (!project.save()) throw new Error("enregistrement du projet impossible");
        """;
}
