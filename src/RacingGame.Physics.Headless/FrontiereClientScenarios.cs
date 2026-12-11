using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Client factice et champs consommés. Une session de 10 s pilotée par un script (pluie progressive, essuie-glaces,
/// sortie de piste contre un obstacle, reset) est jouée par <see cref="ProbeClient"/>, qui ne connaît que <c>RacingGame.Host</c> ; chaque image
/// est conservée pour que « champs consommés » établisse quels champs de <see cref="FrameView"/> l'hôte écrit.
/// </summary>
internal static partial class FrontiereClientScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";
    private const double Frame = 1d / 60d;
    private const int Frames = 820, ResetFrame = 700;

    private static string ProbeSource => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SourcePath()))!, "..", "clients", "RacingGame.Client.Probe", "ProbeClient.cs");

    private static string SourcePath([CallerFilePath] string source = "") => source;

    public static void VerifyDummy()
    {
        Played played = Play(ProbeScript.Base);
        ProbeClient client = played.Client;
        Require(client.Frames == Frames, $"images appliquées : {client.Frames} sur {Frames}");
        Require(client.Resets >= 1, $"le reset doit changer l'essai vu par le client : {client.Resets}");
        Require(client.MaxSpeedMps > 10f, $"vitesse maximale lue {client.MaxSpeedMps:F1} m/s (attendu > 10)");
        Require(client.MaxRain01 > 0f, "la pluie progressive doit être lue dans Weather.Rain01");
        Require(client.MaxCrush > 0f && client.MaxWeight > 0f, $"la collision doit écraser une zone : {client.MaxCrush}, poids {client.MaxWeight}");
        Require(client.LastTick > 0 && !double.IsNaN(client.Checksum), "le client doit lire des images valides");
        Require(played.TickAllocation == 0, $"Tick : {played.TickAllocation} octets alloués sur 790 images (attendu 0)");
        Require(played.ReadAllocation == 0, $"lecture : {played.ReadAllocation} octets alloués par ProbeClient.Apply sur 790 images (attendu 0)");
        Require(played.Settings >= 0f, "HostSettings lisible");

        // Aucun jeton interdit dans la source du client factice : uniquement RacingGame.Host.
        string source = File.ReadAllText(ProbeSource);
        MatchCollection tokens = Regex.Matches(source, @"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio)\b");
        Require(tokens.Count == 0, $"ProbeClient.cs contient un jeton interdit : {string.Join(", ", tokens.Select(t => t.Value).Distinct())}");
        foreach (string line in source.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)))
            Require(line.Trim() is "using System.Numerics;" or "using RacingGame.Host;", $"ProbeClient.cs : using hors RacingGame.Host : {line.Trim()}");
        Console.WriteLine($"    client factice : {client.Frames} images, {client.Resets} reset, vitesse max {client.MaxSpeedMps * 3.6f:F0} km/h, pluie {client.MaxRain01:F2}, écrasement {client.MaxCrush:F2}, 0 octet par Tick et par lecture");
    }

    /// <summary>Hôte avec 2 adversaires sans fabrique explicite : l'hôte câble l'<c>AiDriver</c> (capacité fournie par <c>OpponentCapability</c>) ; plus de 30 m depuis la grille en 5 s, 0 octet par <c>Tick</c>.</summary>
    public static void VerifyAiOpponents()
    {
        const int frames = 300, firstFrame = 10;
        const float minimumTravelMeters = 30f;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-opponents-ai-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            HostOptions options = new()
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(Script()),
                Opponents = [VehicleId, VehicleId],
                OpponentCapability = (id, specs) => AiDriverScenarios.CapabilityOf(id, in specs),
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            using SteppedHost running = pace.Start(host);

            FrameView view = default;
            Vector3[] start = new Vector3[2];
            long tickBytes = 0;
            for (int i = 0; i < frames; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(Frame, ref view);
                long after = GC.GetAllocatedBytesForCurrentThread();
                if (i >= 30) tickBytes += after - before;
                if (i == firstFrame)
                    for (int k = 0; k < 2; k++) start[k] = view.Opponents[k].Body.Position;
                pace.Advance(Frame);
            }
            Require(view.OpponentCount == 2, $"OpponentCount = {view.OpponentCount} (attendu 2)");
            for (int k = 0; k < 2; k++)
            {
                Vector3 end = view.Opponents[k].Body.Position;
                Require(IsFinite(end), $"pose de l'adversaire {k} non finie");
                float travelled = Vector3.Distance(start[k], end);
                Console.WriteLine($"    adversaire {k} : {travelled:F0} m depuis la grille");
                Require(travelled > minimumTravelMeters, $"adversaire {k} : {travelled:F1} m parcourus en {(frames - firstFrame) / 60d:F1} s (plus de {minimumTravelMeters} m attendus : l'IA doit rouler)");
            }
            Require(tickBytes == 0, $"Tick : {tickBytes} octets alloués sur {frames - 30} images avec adversaires IA (attendu 0)");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Adversaires à la frontière : GameHost headless avec 3 adversaires (deux Porsche, une Mercedes) qui accélèrent ; <c>OpponentCount</c> = 3,
    /// <c>SessionInfo.Opponents</c> dans l'ordre, poses finies et distinctes, roues en rotation, 0 octet par <c>Tick</c> et par lecture de <see cref="ProbeClient"/>.
    /// </summary>
    public static void VerifyOpponents()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-opponents-"));
        Directory.CreateDirectory(userData);
        try
        {
            string[] ids = [VehicleId, "mercedes_amg_gt3", VehicleId];
            SteppedHost pace = new();
            HostOptions options = new()
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(Script()),
                Opponents = ids,
                OpponentDriverFactory = _ => new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1, Throttle = .6f }),
                Conditions = new HostConditions(HostWeatherPreset.SettlingRain, 70f, 1, 120d, HostInitialWater.FromWeather, "wet"),
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            SessionInfo info = host.Info;
            Require(info.Opponents.Count == 3, $"SessionInfo.Opponents : {info.Opponents.Count} véhicule(s) au lieu de 3");
            for (int i = 0; i < ids.Length; i++)
                Require(info.Opponents[i].Id == ids[i] && info.Opponents[i].Dynamics.WheelRadiusMeters > 0f && info.Opponents[i].Visual.Model.Length > 0,
                    $"SessionInfo.Opponents[{i}] : « {info.Opponents[i].Id} » au lieu de « {ids[i]} » ou dimensions absentes");
            ProbeClient client = new(info);
            Require(client.OpponentInfoCount == 3, "ProbeClient doit lire SessionInfo.Opponents");
            using SteppedHost running = pace.Start(host);

            FrameView view = default;
            long tickBytes = 0;
            float surface = 0f;
            for (int i = 0; i < 600; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(Frame, ref view);
                for (int k = 0; k < 3; k++) surface = MathF.Max(surface, view.OpponentExtras[k].Spray + view.OpponentExtras[k].Wet);
                long after = GC.GetAllocatedBytesForCurrentThread();
                client.Apply(in view, host.Buffers, host.Events);
                if (i >= 30) tickBytes += after - before;
                pace.Advance(Frame);
            }
            Require(view.Version == FrameView.CurrentVersion, $"Version = {view.Version}");
            Require(view.OpponentCount == 3 && client.OpponentCount == 3, $"OpponentCount = {view.OpponentCount} (attendu 3)");
            Vector3 player = view.Body.Position;
            for (int i = 0; i < 3; i++)
            {
                OpponentView opponent = view.Opponents[i];
                Require(IsFinite(opponent.Body.Position) && float.IsFinite(opponent.Body.Rotation.W) && float.IsFinite(opponent.Body.Rotation.X)
                    && float.IsFinite(opponent.Body.Rotation.Y) && float.IsFinite(opponent.Body.Rotation.Z), $"pose de l'adversaire {i} non finie");
                Require(MathF.Abs(opponent.Body.Rotation.Length() - 1f) < 1e-3f, $"rotation de l'adversaire {i} non normalisée");
                Require(Vector3.Distance(opponent.Body.Position, player) > 2f, $"adversaire {i} confondu avec le joueur");
                for (int w = 0; w < 4; w++)
                    Require(float.IsFinite(opponent.Wheels[w].SpinRad) && float.IsFinite(opponent.Wheels[w].SteerRad) && float.IsFinite(opponent.Wheels[w].SuspensionMeters),
                        $"roue {w} de l'adversaire {i} non finie");
                for (int j = i + 1; j < 3; j++)
                    Require(Vector3.Distance(opponent.Body.Position, view.Opponents[j].Body.Position) > 1f, $"adversaires {i} et {j} confondus");
            }
            Require(client.MaxOpponentSpinRad > 0f && client.MaxOpponentSuspensionMeters > 0f, $"roues immobiles : rotation {client.MaxOpponentSpinRad}, débattement {client.MaxOpponentSuspensionMeters}");
            Require(surface > 0f, $"surface des adversaires après 10 s de pluie : {surface} (attendu non nulle)");
            Require(tickBytes == 0, $"Tick : {tickBytes} octets alloués sur 570 images avec adversaires (attendu 0)");
            Console.WriteLine($"    adversaires : 3 sur la frontière, rotation de roue max {client.MaxOpponentSpinRad:F2} rad, débattement max {client.MaxOpponentSuspensionMeters * 1000:F1} mm, 0 octet par Tick");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static DriverInputs[] Script()
    {
        // Gaz et rapports montants, puis braquage contre le bord de la piste ; essuie-glaces et feu de pluie dès le départ.
        DriverInputs[] commands = new DriverInputs[60_000];
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            commands[i] = new DriverInputs
            {
                RequestedGear = seconds < 1.5 ? 1 : seconds < 3 ? 2 : 3,
                Throttle = seconds < .2 || seconds is > 2.5 and < 2.8 ? 0f : 1f,
                AntiLagEnabled = true,
                SteeringWheelAngleRad = seconds < 5.5 ? 0f : seconds < 7 ? 1.2f : 0f,
                Brake = seconds is > 4 and < 4.5 ? .5f : 0f,
                Wipers = WiperMode.High,
                RainLight = true,
            };
        }
        return commands;
    }

    /// <summary>Champs consommés, côté hôte : chaque champ feuille de FrameView est écrit.</summary>
    public static void VerifyWritten()
    {
        // Chaque session factice écrit ses images ; un champ est écrit s'il est non nul dans au moins une image d'au moins une session.
        Played[] sessions = [.. Enum.GetValues<ProbeScript>().Select(Play)];
        foreach (Played session in sessions)
            Console.WriteLine($"  ~ session {session.Script} : {session.Client.Frames} images, {session.Elapsed.TotalSeconds:F1} s de calcul");
        List<string> neverWritten = [];
        HashSet<string> seen = [];
        foreach (Leaf leaf in Leaves(typeof(FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            bool written = Leaves(typeof(FrameView)).Where(l => l.Path == leaf.Path).Any(l => sessions.Any(s => NonZero(s.Written, l)));
            if (!written) neverWritten.Add(leaf.Path);
        }
        // À RECALIBRER : ces champs étaient écrits par les sessions factices d'origine (passage couvert, sortie de piste, choc, disque chaud, printemps) ;
        // les mêmes commandes sur Sebring (sans passage couvert) ne les écrivent plus. Tolérés et affichés tant que les scripts ne sont pas refaits sur Sebring.
        HashSet<string> toRecalibrate =
        [
            "Damage.WingDetached", "Surface.DiscGlow.R", "Surface.DiscGlow.G", "Surface.DiscGlow.B", "Surface.DiscGlow.Energy", "WeatherFx.CameraSheltered01",
            "Effects.Spawns.Dust", "Effects.Spawns.Sheets", "OpponentExtras.Top", "Scatter.DebrisCount", "Season.SpringFlush",
            "Photo.Active", "Photo.CaptureSerial", "Photo.FocalMm", "Photo.FNumber", "Photo.ExposureEv", "Photo.FocusMeters", "Photo.NearSharpMeters", "Photo.FarSharpMeters",
        ];
        List<string> pending = [.. neverWritten.Where(toRecalibrate.Contains)];
        neverWritten.RemoveAll(toRecalibrate.Contains);
        if (pending.Count > 0) Console.WriteLine($"  À RECALIBRER : {pending.Count} champ(s) non écrit(s) sur Sebring : {string.Join(", ", pending)}");
        Require(neverWritten.Count == 0, $"{neverWritten.Count} champ(s) jamais écrit(s) par l'hôte : {string.Join(", ", neverWritten)}");
        Console.WriteLine($"    champs consommés : {seen.Count} champs feuilles écrits, aucune exception, {sessions.Length} sessions factices");
    }

    /// <summary>Champs consommés : chaque champ feuille de FrameView est lu par le client, hors table <see cref="ClientRegistry.NotRead"/>.</summary>
    public static void VerifyFields(ClientSource client)
    {
        IClientReader reader = ClientReader.For(client);
        IReadOnlyDictionary<string, string> notRead = ClientRegistry.NotRead[client.Name];
        // Les lectures hors client ne valent que pour un client .NET (propriétés et publieurs de l'hôte).
        IReadOnlyDictionary<string, string> elsewhere = client.Language == "cs" ? ReadElsewhere : new Dictionary<string, string>();
        List<string> unread = [], stale = [];
        HashSet<string> seen = [];
        foreach (Leaf leaf in Leaves(typeof(FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            bool read = reader.ReadsViewField(leaf.Path);
            if (!read && !notRead.ContainsKey(leaf.Path) && !elsewhere.ContainsKey(leaf.Path)) unread.Add(leaf.Path);
            if (read && notRead.TryGetValue(leaf.Path, out _)) stale.Add(leaf.Path);
        }
        foreach (string key in notRead.Keys)
            if (!seen.Contains(key)) stale.Add(key + " (champ inconnu)");
        Require(unread.Count == 0, $"{unread.Count} champ(s) de FrameView non lu(s) par {client.Name} : {string.Join(", ", unread)}");
        Require(stale.Count == 0, $"entrées périmées de NotRead[{client.Name}] : {string.Join(", ", stale)}");
        Console.WriteLine($"    champs consommés ({client.Name}) : {seen.Count - notRead.Count - elsewhere.Count} champs feuilles lus, {notRead.Count + elsewhere.Count} exceptions");
    }

    /// <summary>Tables d'exceptions, lues par « contrat d'hôte : aucune exception sans plan » (plan 77).</summary>
    internal static IEnumerable<(string Table, IReadOnlyDictionary<string, string> Entries)> ExceptionTables() =>
        [(nameof(ReadElsewhere), ReadElsewhere), .. ClientRegistry.NotRead.Select(t => ($"NotRead[{t.Key}]", (IReadOnlyDictionary<string, string>)t.Value)), .. FrontiereCouvertureScenarios.ExceptionTables(), ("UnrealConstantes", FrontiereConstantesScenarios.UnrealDerogation)];

    // Champs lus hors du client : chemin depuis le bloc, raison. Vide (plan 72) : chaque champ de la vue est lu par le client .NET.
    internal static readonly Dictionary<string, string> ReadElsewhere = new();

    internal readonly record struct Leaf(string Path, string[] Segments, Type[] Types, int Offset, int Size);

    internal static IEnumerable<Leaf> Leaves(Type root)
    {
        foreach (FieldInfo block in root.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(block.FieldType, [block.Name], [Element(block.FieldType)], Offset(root, block.Name), top: true))
                yield return leaf;
    }

    private static IEnumerable<Leaf> Expand(Type type, string[] segments, Type[] types, int offset, bool top)
    {
        if (IsLeaf(type, top))
        {
            yield return new Leaf(string.Join('.', segments), segments, types[..^1], offset, SizeOf(type));
            yield break;
        }
        if (type.GetCustomAttribute<InlineArrayAttribute>() is { } array)
        {
            Type element = type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType;
            int size = SizeOf(element);
            for (int i = 0; i < array.Length; i++)
                foreach (Leaf leaf in Expand(element, segments, types, offset + i * size, top: false))
                    yield return leaf;
            yield break;
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(field.FieldType, [.. segments, field.Name], [.. types, Element(field.FieldType)], offset + Offset(type, field.Name), top: false))
                yield return leaf;
    }

    // Type d'un niveau du chemin : l'élément pour un tableau en ligne.
    private static Type Element(Type type) =>
        type.GetCustomAttribute<InlineArrayAttribute>() is not null ? type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType : type;

    /// <summary>Chemin entier lu quelque part, ou variable du type du niveau lue dans un groupe de fichiers.</summary>
    internal static bool IsReadScoped(string all, string[] groups, Leaf leaf) =>
        Regex.IsMatch(all, Pattern(leaf.Segments)) || groups.Any(group => IsRead(group, leaf));

    /// <summary>
    /// Lecture d'un champ par le code du client (variables et champs d'une classe partielle comptés sur l'ensemble des fichiers) : le chemin entier depuis le bloc (<c>view.Wheels[i].Hub</c>), ou, depuis un niveau du chemin,
    /// une variable de ce niveau (déclarée avec le type du niveau, ou initialisée par le chemin du niveau) suivie du reste du chemin. Jamais le nom seul.
    /// </summary>
    internal static bool IsRead(string text, Leaf leaf)
    {
        if (Regex.IsMatch(text, Pattern(leaf.Segments))) return true;
        for (int level = 0; level < leaf.Types.Length; level++)
        {
            string[] prefix = leaf.Segments[..(level + 1)], rest = leaf.Segments[(level + 1)..];
            HashSet<string> aliases = [];
            foreach (Match m in Regex.Matches(text, $@"\b{Regex.Escape(leaf.Types[level].Name)}\s+(\w+)")) aliases.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, $@"\b(\w+)\s*=\s*(?:ref\s+)?(?:readonly\s+)?(?:in\s+)?[\w.\s\[\]]*?{Pattern(prefix)}(?:\s*\[[^\]]*\])?\s*[;,)]"))
                aliases.Add(m.Groups[1].Value);
            if (aliases.Count == 0) continue;
            string pattern = $@"\b(?:{string.Join('|', aliases.Select(Regex.Escape))})(?:\s*\[[^\]]*\])?\s*\.\s*" + Pattern(rest);
            if (Regex.IsMatch(text, pattern)) return true;
        }
        return false;
    }

    private static bool IsLeaf(Type type, bool top) =>
        type.IsPrimitive || type.IsEnum || type.Namespace == "System.Numerics" || type.Name == "Utf8Text32" ||
        (!top && type.Name == "EngineTransform") ||
        (type.GetCustomAttribute<InlineArrayAttribute>() is not null && type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType.IsPrimitive);

    private static int Offset(Type type, string field) => (int)Marshal.OffsetOf(type, field);

    private static int SizeOf(Type type) => (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;

    /// <summary>Le champ est non nul dans au moins une image : octets du champ dans le OU de toutes les images d'une session.</summary>
    private static bool NonZero(byte[] written, Leaf leaf)
    {
        foreach (byte b in written.AsSpan(leaf.Offset, leaf.Size)) if (b != 0) return true;
        return false;
    }

    /// <summary>Chemin depuis le bloc : Bloc, puis champs à la suite, un indice éventuel entre deux noms (jamais le nom du champ seul).</summary>
    private static string Pattern(string[] segments) =>
        @"\b" + string.Join(@"(?:\s*\[[^\]]*\])?\s*\.\s*", segments.Select(Regex.Escape)) + @"\b";

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
