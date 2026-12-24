using System.Text.Json;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;
using Xunit;

using RacingGame.Host;

namespace RacingGame.Reference.Tests;

/// <summary>Bouton « signaler » (docs/replay.md, « Signalements en jeu ») : dossier écrit et rejeu jusqu'au pas signalé.</summary>
[Collection("Determinisme")]
public sealed class SignalementTests
{
    private const string Vehicle = "2024_porsche_992_gt3_r", Stage = "sebring";
    private const double Image = 1d / 60d;
    private const int ReportKey = 'T';

    [Fact(DisplayName = "signalement : essai marqué puis rejoué jusqu'au pas signalé, état identique au bit")]
    public void Essai_marque_rejoue_au_bit()
    {
        using Partie partie = new();
        partie.Rouler(2d, HostKeys.Up);
        partie.Rouler(1d, HostKeys.Up, ReportKey);
        partie.Rouler(.5d, HostKeys.Up, HostKeys.Left);
        (string folder, JsonElement retour) = partie.Retour();

        long mark = retour.GetProperty("markStep").GetInt64(), release = retour.GetProperty("releaseStep").GetInt64();
        Assert.True(mark > 1000 && release > mark, $"appui au pas {mark}, relâchement au pas {release}");
        ReplayFile essai = ReplayFile.Load(Path.Combine(folder, "essai.rgreplay"));
        Assert.Equal(release, essai.StepCount);
        PublishedStep live = partie.Publications[mark];
        PublishedStep rejoue = partie.Rejouer(Path.Combine(folder, "essai.rgreplay"), mark);
        AssertMemesBits(live, rejoue);
        Assert.True(live.Vehicle.State.LinearVelocityMps.Length() > 5f, "la voiture roule à l'instant signalé");
    }

    [Fact(DisplayName = "signalement : dossier complet (voix, replay, capture, contexte), retour.json selon tools/retours/FORMAT.md")]
    public void Dossier_complet()
    {
        using Partie partie = new(opponents: 1);
        partie.Rouler(1.5d, HostKeys.Up);
        partie.Rouler(1d, HostKeys.Up, ReportKey);
        partie.Rouler(.2d, HostKeys.Up);
        (string folder, JsonElement retour) = partie.Retour();

        Assert.Matches($"^\\d{{8}}-\\d{{6}}_{Vehicle}_{Stage}$", Path.GetFileName(folder));
        Assert.Equal(
            ["version", "createdAt", "vehicleId", "stageId", "commit", "simulationHz", "markStep", "releaseStep", "lap", "stationMeters",
                "positionMeters", "speedKmh", "gear", "audio", "replay", "capture", "others"],
            retour.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, retour.GetProperty("version").GetInt32());
        Assert.Equal(Vehicle, retour.GetProperty("vehicleId").GetString());
        Assert.Equal(Stage, retour.GetProperty("stageId").GetString());
        Assert.Equal(1000, retour.GetProperty("simulationHz").GetInt32());
        Assert.Matches("^[0-9a-f]{40}$", retour.GetProperty("commit").GetString());
        Assert.Equal("voix.wav", retour.GetProperty("audio").GetString());
        Assert.Equal("essai.rgreplay", retour.GetProperty("replay").GetString());
        Assert.Equal("capture.png", retour.GetProperty("capture").GetString());
        Assert.Equal(JsonValueKind.Null, retour.GetProperty("lap").ValueKind);
        Assert.Equal(3, retour.GetProperty("positionMeters").GetArrayLength());
        JsonElement other = Assert.Single(retour.GetProperty("others").EnumerateArray().ToArray());
        Assert.Equal(0, other.GetProperty("index").GetInt32());
        Assert.InRange(other.GetProperty("distanceMeters").GetSingle(), 0f, 100f);
        Assert.Equal(FauxMicro.Samples * 2 + 44, new FileInfo(Path.Combine(folder, "voix.wav")).Length);
        Assert.True(File.Exists(Path.Combine(folder, "capture.png")));
        // La grille de gomme du départ accompagne le replay quand la piste en a une.
        Assert.Equal(["capture.png", "essai.rgreplay", "retour.json", "voix.wav"],
            Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Where(n => n != "essai.rgreplay.rubber.bin").Order(StringComparer.Ordinal));
        Assert.Contains("Signalement : écoute", partie.Avis);
        Assert.Contains("Retour n° 1 enregistré", partie.Avis);

        // Course contre une autre voiture : le replay porte ses états et se rejoue au même état.
        ReplayFile essai = ReplayFile.Load(Path.Combine(folder, "essai.rgreplay"));
        Assert.NotNull(essai.Hybrid);
        long mark = retour.GetProperty("markStep").GetInt64();
        AssertMemesBits(partie.Publications[mark], partie.Rejouer(Path.Combine(folder, "essai.rgreplay"), mark));
    }

    [Fact(DisplayName = "signalement : reset bouton tenu, le replay reste celui de l'essai marqué")]
    public void Reset_bouton_tenu()
    {
        using Partie partie = new();
        partie.Rouler(1d, HostKeys.Up);
        partie.Rouler(.5d, ReportKey);
        partie.Host.SendAction(HostAction.ResetAttempt);
        partie.Rouler(.5d, ReportKey);
        partie.Rouler(.1d);
        (string folder, JsonElement retour) = partie.Retour();

        long release = retour.GetProperty("releaseStep").GetInt64();
        ReplayFile essai = ReplayFile.Load(Path.Combine(folder, "essai.rgreplay"));
        Assert.Equal(release, essai.StepCount);
        long mark = retour.GetProperty("markStep").GetInt64();
        Assert.InRange(mark, 900, release);
        Assert.Equal("voix.wav", retour.GetProperty("audio").GetString());
    }

    [Fact(DisplayName = "signalement : appui court sans voix, pause et arrêt bouton tenu écrivent le dossier")]
    public void Appui_court_pause_et_arret()
    {
        using Partie partie = new();
        partie.Rouler(1d, HostKeys.Up);
        partie.Rouler(.2d, ReportKey);
        partie.Rouler(.1d);
        (_, JsonElement court) = partie.Retour();
        Assert.Equal(JsonValueKind.Null, court.GetProperty("audio").ValueKind);
        Assert.Equal("essai.rgreplay", court.GetProperty("replay").GetString());

        partie.Rouler(1d, ReportKey);
        partie.Host.NotifyKeyPress(HostKeys.Escape, 0);
        partie.Rouler(.5d, ReportKey);
        (_, JsonElement pause) = partie.Retour();
        Assert.Equal("voix.wav", pause.GetProperty("audio").GetString());
        Assert.Equal(2, partie.Micro!.Starts);

        // Tenu depuis avant : pas de nouveau signalement sans relâchement. Puis arrêt du jeu bouton tenu.
        partie.Rouler(.2d);
        partie.Rouler(1d, ReportKey);
        Assert.Equal(3, partie.Micro.Starts);
        partie.Arreter();
        Assert.Equal(3, Directory.GetFiles(partie.Reports, "retour.json", SearchOption.AllDirectories).Length);
    }

    [Fact(DisplayName = "signalement : sans micro ni enregistrement le dossier est écrit avec null ; rien pendant un rejeu")]
    public void Sans_micro_ni_enregistrement()
    {
        using Partie partie = new(microphone: false, injectedDriver: true);
        partie.Rouler(.5d);
        partie.Rouler(1d, ReportKey);
        partie.Rouler(.1d);
        (string folder, JsonElement retour) = partie.Retour();
        Assert.Equal(JsonValueKind.Null, retour.GetProperty("audio").ValueKind);
        Assert.Equal(JsonValueKind.Null, retour.GetProperty("replay").ValueKind);
        Assert.Contains("Signalement : écoute (sans micro)", partie.Avis);

        using Partie source = new();
        source.Rouler(.5d);
        source.Rouler(.5d, ReportKey);
        source.Rouler(.1d);
        string essai = Path.Combine(source.Retour().Folder, "essai.rgreplay");
        using GameHost rejeu = GameHost.Create(source.Options(essai));
        rejeu.Compose();
        Assert.Null(rejeu.ReportDirectory);
    }

    [Fact(DisplayName = "signalement : l'outil de rejeu écrit la télémétrie et refuse un écart ou un signalement sans replay")]
    public void Outil_de_rejeu()
    {
        using Partie partie = new(opponents: 1);
        partie.Rouler(1.5d, HostKeys.Up);
        partie.Rouler(.6d, HostKeys.Up, ReportKey);
        partie.Rouler(.2d, HostKeys.Up);
        (string folder, JsonElement retour) = partie.Retour();
        long mark = retour.GetProperty("markStep").GetInt64(), release = retour.GetProperty("releaseStep").GetInt64();
        string document = Path.Combine(folder, "retour.json"), text = File.ReadAllText(document);
        (int Code, string Text) Rejouer()
        {
            using StringWriter output = new();
            return (RetourReplay.Run(folder, 1d, output, GameHostScenarios.FindClientRoot()), output.ToString());
        }

        (int code, string summary) = Rejouer();
        Assert.True(code == 0, summary);
        Assert.Contains($"Pas signalé {mark} : conforme ; position à 0.000 m", summary);
        Assert.InRange(summary.Split('\n').Length, 15, 25);
        string[] lines = File.ReadAllLines(Path.Combine(folder, RetourReplay.CsvName));
        string[] columns = lines[0].Split(',');
        Assert.All(lines, line => Assert.Equal(columns.Length, line.Split(',').Length));
        Assert.Equal((mark - 1000).ToString(), lines[1].Split(',')[0]);
        Assert.Equal(release.ToString(), lines[^1].Split(',')[0]);
        PublishedStep live = partie.Publications[mark];
        string[] marked = Assert.Single(lines, line => line.StartsWith($"{mark},", StringComparison.Ordinal)).Split(',');
        float Value(string column) => float.Parse(marked[Array.IndexOf(columns, column)], System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(live.Vehicle.State.PositionMeters.X, Value("x_m"), .001f);
        Assert.Equal(live.Vehicle.ForceFeedback!.Value.SteeringWheelTorqueNm, Value("ffb_nm"), .001f);
        Assert.Equal(1f, Value("near_count"));
        Assert.True(Value("fl_load_n") > 0f && Value("rr_tire_c") > 0f);

        float speed = retour.GetProperty("speedKmh").GetSingle();
        File.WriteAllText(document, System.Text.RegularExpressions.Regex.Replace(text, "\"speedKmh\": [0-9.]+", $"\"speedKmh\": {(int)speed + 5}"));
        (code, summary) = Rejouer();
        Assert.Equal(1, code);
        Assert.Contains("ÉCART", summary);

        File.WriteAllText(document, text.Replace("\"replay\": \"essai.rgreplay\"", "\"replay\": null"));
        (code, summary) = Rejouer();
        Assert.Equal(1, code);
        Assert.Contains("Rejeu refusé", summary);
    }

    private static void AssertMemesBits(in PublishedStep live, in PublishedStep rejoue)
    {
        Assert.Equal(live.Tick, rejoue.Tick);
        Assert.Equal(live.Vehicle.State, rejoue.Vehicle.State);
        Assert.Equal(BitConverter.SingleToInt32Bits(live.Vehicle.State.PositionMeters.X), BitConverter.SingleToInt32Bits(rejoue.Vehicle.State.PositionMeters.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(live.Vehicle.State.PositionMeters.Y), BitConverter.SingleToInt32Bits(rejoue.Vehicle.State.PositionMeters.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(live.Vehicle.State.Orientation.W), BitConverter.SingleToInt32Bits(rejoue.Vehicle.State.Orientation.W));
        Assert.Equal(live.Stage, rejoue.Stage);
    }

    private sealed class FauxMicro : IVoiceRecorder
    {
        public const int Samples = 1600;
        public int Starts;
        public VoiceRecorderState State { get; private set; }
        public void Start() { Starts++; State = VoiceRecorderState.Recording; }
        public Task<short[]?> Stop() { State = VoiceRecorderState.Idle; return Task.FromResult<short[]?>(new short[Samples]); }
        public void Dispose() { }
    }

    private sealed class Frein : IDriverCommandSource
    {
        public bool UsesTarmacAssist => false;
        public float SteeringLockExcessRadians => 0f;
        public void Reset() { }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Brake = 1f };
    }

    /// <summary>Partie à pas maîtrisés conduite au clavier ; le client est simulé par la capture qu'il déposerait.</summary>
    private sealed class Partie : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-signalement-"));
        private readonly HashSet<int> _keys = [];
        private readonly SteppedHost _pace = new();
        private readonly HashSet<string> _seen = [];
        private readonly int _opponents;
        private readonly bool _injected;
        private FrameView _view;

        public Partie(int opponents = 0, bool microphone = true, bool injectedDriver = false)
        {
            _opponents = opponents;
            _injected = injectedDriver;
            Micro = microphone ? new FauxMicro() : null;
            Directory.CreateDirectory(_root);
            Host = GameHost.Create(Options(null));
            _pace.Start(Host);
            Host.SetFocused(true);
            // Une entrée tenue à la prise en main reste ignorée jusqu'à son relâchement : quelques images au repos d'abord.
            Rouler(.2d);
        }

        public GameHost Host { get; }
        public FauxMicro? Micro { get; }
        public string Reports => Path.Combine(_root, "retours");
        public List<string> Avis { get; } = [];
        public Dictionary<long, PublishedStep> Publications { get; } = [];

        public HostOptions Options(string? replay) => new()
        {
            Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Directory.CreateDirectory(Path.Combine(_root, "godot")).FullName, HostEngine.Godot),
            VehicleId = Vehicle,
            StageId = Stage,
            LoopOptions = replay is null ? _pace.LoopOptions : null,
            ReplayPath = replay,
            OfflineStep = replay is not null,
            IsKeyDown = replay is null ? _keys.Contains : null,
            ReportDirectory = Reports,
            VoiceRecorderFactory = Micro is { } micro ? () => micro : null,
            Opponents = Enumerable.Repeat(Vehicle, replay is null ? _opponents : 0).ToArray(),
            OpponentDriverFactory = _ => new Frein(),
            DriverOverride = _injected && replay is null ? new Frein() : null,
        };

        /// <summary>Des images de 1/60 s avec ces touches tenues ; répond aux demandes de capture et relève publications et avis.</summary>
        public void Rouler(double seconds, params int[] keys)
        {
            _keys.Clear();
            _keys.UnionWith(keys);
            for (int i = 0; i < (int)Math.Round(seconds / Image); i++)
            {
                Host.UpdateControls(Image);
                _pace.Image(Image, ref _view);
                if (Host.LatestStep.Attempt == Host.RequestedAttempt && !Publications.ContainsKey(Host.LatestStep.Tick))
                    Publications[Host.LatestStep.Tick] = Host.LatestStep;
                while (Host.Events.TryDequeueEvent(out HostEvent e))
                {
                    if (e.Kind == (int)HostEventKind.Notice) Avis.Add(e.Text.Text());
                    if (e.Kind != (int)HostEventKind.ReportCapture) continue;
                    Directory.CreateDirectory(Reports);
                    File.WriteAllBytes(Path.Combine(Reports, $".capture-{(int)e.Value}.png"), [1]);
                }
            }
        }

        /// <summary>Dossier du dernier signalement, une fois écrit.</summary>
        public (string Folder, JsonElement Retour) Retour()
        {
            Assert.True(Host.PendingReportWrite!.Wait(HeadlessEnvironment.Guard), "l'écriture doit se terminer");
            string folder = Assert.Single(Directory.GetDirectories(Reports), d => _seen.Add(d));
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "retour.json")));
            // Une image de plus : l'avis de fin est levé par l'hôte.
            JsonElement retour = document.RootElement.Clone();
            Host.UpdateControls(Image);
            _pace.Image(Image, ref _view);
            while (Host.Events.TryDequeueEvent(out HostEvent e))
                if (e.Kind == (int)HostEventKind.Notice) Avis.Add(e.Text.Text());
            return (folder, retour);
        }

        public PublishedStep Rejouer(string path, long step)
        {
            using GameHost replay = GameHost.Create(Options(path));
            replay.Start();
            SimulationRate rate = replay.ComposedSession.Session.Rate;
            double batch = rate.StepSeconds * rate.SubStepsPerBatch;
            FrameView view = default;
            for (long i = 0; i < step + 10 && replay.LatestStep.Tick < step; i++) replay.Tick(batch, ref view);
            return replay.LatestStep;
        }

        /// <summary>Arrêt du jeu.</summary>
        public void Arreter()
        {
            _pace.Dispose(); // avant l'hôte : sans cela la boucle ne s'arrête pas
            Host.Dispose();
        }

        public void Dispose()
        {
            Arreter();
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
