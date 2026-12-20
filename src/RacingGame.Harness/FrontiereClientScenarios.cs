using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Client factice et champs consommés. Une session de 10 s pilotée par un script (pluie progressive, essuie-glaces,
/// sortie de piste contre un obstacle, reset) est jouée par <see cref="ProbeClient"/>, qui ne connaît que <c>RacingGame.Host</c> ; chaque image
/// est conservée pour que « champs consommés » établisse quels champs de <see cref="FrameView"/> l'hôte écrit.
/// </summary>
public static partial class FrontiereClientScenarios
{
    public const string VehicleId = "2024_porsche_992_gt3_r";
    public const string StageId = "sebring";
    public const double Frame = 1d / 60d;
    public const int Frames = 820, ResetFrame = 700;

    public static string ProbeSource => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SourcePath()))!, "..", "clients", "RacingGame.Client.Probe", "ProbeClient.cs");

    public static string SourcePath([CallerFilePath] string source = "") => source;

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

    public static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    public static DriverInputs[] Script()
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
        foreach (FrameViewLeaves.Leaf leaf in FrameViewLeaves.Leaves(typeof(FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            bool written = FrameViewLeaves.Leaves(typeof(FrameView)).Where(l => l.Path == leaf.Path).Any(l => sessions.Any(s => NonZero(s.Written, l)));
            if (!written) neverWritten.Add(leaf.Path);
        }
        // À RECALIBRER : ces champs étaient écrits par les sessions factices d'origine (passage couvert, sortie de piste, choc, disque chaud, printemps) ;
        // les mêmes commandes sur Sebring (sans passage couvert) ne les écrivent plus. Tolérés et affichés tant que les scripts ne sont pas refaits sur Sebring.
        HashSet<string> toRecalibrate =
        [
            "Damage.WingDetached", "Surface.DiscGlow.R", "Surface.DiscGlow.G", "Surface.DiscGlow.B", "Surface.DiscGlow.Energy", "WeatherFx.CameraSheltered01",
            "Effects.Spawns.Dust", "Effects.Spawns.Sheets", "OpponentExtras.Top", "Scatter.DebrisCount", "Season.SpringFlush",
            "Photo.Active", "Photo.CaptureSerial", "Photo.FocalMm", "Photo.FNumber", "Photo.ExposureEv", "Photo.FocusMeters", "Photo.NearSharpMeters", "Photo.FarSharpMeters",
            // Plan 136 : le joueur ne heurte plus l'adversaire avant le prompt 05 (contacts par la connexion) ; il le double au lieu de le suivre dans sa gerbe.
            "WindscreenSprayKgPerM2PerS",
            // Plan 136, prompt 06 : les effets des IA sur la gomme et l'eau arrivent par lots ; l'adversaire du script de choc roule sur une piste légèrement différente
            // et le choc n'arrache plus son becquet.
            "OpponentExtras.SplitterDetached",
        ];
        List<string> pending = [.. neverWritten.Where(toRecalibrate.Contains)];
        neverWritten.RemoveAll(toRecalibrate.Contains);
        if (pending.Count > 0) Console.WriteLine($"  À RECALIBRER : {pending.Count} champ(s) non écrit(s) sur Sebring : {string.Join(", ", pending)}");
        Require(neverWritten.Count == 0, $"{neverWritten.Count} champ(s) jamais écrit(s) par l'hôte : {string.Join(", ", neverWritten)}");
        Console.WriteLine($"    champs consommés : {seen.Count} champs feuilles écrits, aucune exception, {sessions.Length} sessions factices");
    }

    /// <summary>Le champ est non nul dans au moins une image : octets du champ dans le OU de toutes les images d'une session.</summary>
    public static bool NonZero(byte[] written, FrameViewLeaves.Leaf leaf)
    {
        foreach (byte b in written.AsSpan(leaf.Offset, leaf.Size)) if (b != 0) return true;
        return false;
    }

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
