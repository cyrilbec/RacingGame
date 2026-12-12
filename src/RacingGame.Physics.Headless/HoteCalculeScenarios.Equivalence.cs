using System.Numerics;
using RacingGame.Frontend.Scene;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 79, « l'hôte calcule : équivalence » : chaque valeur publiée par l'hôte vaut la valeur de référence de
/// <c>contrat-champs.md</c>, sur la session « Base+ » (session de base de « champs consommés », plus la boîte de caisse et le pare-brise) à
/// l'image 400, puis par les commandes hors image. Tolérances : 1e-4, 1e-5 sur les petites longueurs, la demi-unité du dernier chiffre écrit
/// quand la référence est plus courte ; jamais d'égalité au bit sur un flottant intégré. Tous les écarts sont relevés avant le verdict.
/// </summary>
internal static partial class FrontiereClientScenarios
{
    private const int ReferenceImage = 400;
    private const float Tolerance = 1e-4f, SmallTolerance = 1e-5f;
    private const float FilmWidth = 1.4f, FilmHeight = .7f;

    private sealed class Gaps
    {
        public readonly List<string> Found = [];
        public int Checked;

        public void Add(bool ok, string message)
        {
            Checked++;
            if (!ok) Found.Add(message);
        }

        public void Near(string name, double actual, double expected, double tolerance = Tolerance) =>
            Add(Math.Abs(actual - expected) <= tolerance, $"{name} = {actual:G7} (attendu {expected:G7})");

        public void Near(string name, Vector3 actual, Vector3 expected, float tolerance = Tolerance) =>
            Add(MathF.Abs(actual.X - expected.X) <= tolerance && MathF.Abs(actual.Y - expected.Y) <= tolerance && MathF.Abs(actual.Z - expected.Z) <= tolerance,
                $"{name} = {actual} (attendu {expected})");

        /// <summary>Une commande qui lève (« non implémenté » compris) est un écart, sans arrêter les contrôles suivants.</summary>
        public void Run(string name, Action check)
        {
            try { check(); }
            catch (Exception e) { Add(false, $"{name} : {e.Message}"); }
        }
    }

    public static void VerifyHostComputed()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-host-computed-"));
        Directory.CreateDirectory(userData);
        Gaps gaps = new();
        try
        {
            SteppedHost pace = new();
            using GameHost host = GameHost.Create(BaseOptions(clientRoot, userData, pace));
            host.Compose();
            BaseSetup(host);
            host.Commands.SetBodyBounds(new Vector3(-2.30f, -1.02f, -.45f), new Vector3(2.20f, 1.02f, .85f));
            host.Commands.SetWindscreen(new WindscreenFrame(FilmWidth, FilmHeight, .5f, [new WindscreenBladeFrame(new Vector2(.3f, .02f), new Vector2(1f, 0f), 1f)]));
            // La spéciale est construite hors du fil principal : attendre ici évite que le verdict de OverlayReady dépende de la charge.
            host.Info.Stage.OverlayMesh.Wait();
            using SteppedHost running = pace.Start(host);

            long keys = 0;
            FrameView view = default;
            int flagMismatches = 0;
            for (int i = 0; i <= ReferenceImage; i++)
            {
                BaseStep(host, i, ref keys);
                host.Tick(Frame, ref view);
                if (view.Stage.HasDelta != (view.Stage.Flags & 1) || view.Stage.HasBest != ((view.Stage.Flags >> 1) & 1)) flagMismatches++;
                pace.Advance(Frame);
            }
            gaps.Add(view.Tick == 3334 && view.AttemptId == 1 && view.PauseState == 0 && view.Dynamics.Gear == 3,
                $"session de référence : tick {view.Tick}, essai {view.AttemptId}, pause {view.PauseState}, rapport {view.Dynamics.Gear} (attendu 3334, 1, 0, 3)");
            // plan 110 : sillage et vent advecté ; référence acceptée par l'utilisateur
            gaps.Near("session de référence : vitesse (km/h)", view.Dynamics.SpeedMps * 3.6f, 43.45863, .005);
            gaps.Add(flagMismatches == 0, $"Stage.HasDelta/HasBest différents des bits de Flags sur {flagMismatches} image(s)");

            VerifyStageBooleans(gaps);
            VerifyKeychainView(gaps, in view.Keychain);
            gaps.Near("Driver.HeadOffsetMeters", view.Driver.HeadOffsetMeters, new Vector3(.0008738152f, .0013557592f, .011568246f), SmallTolerance);
            gaps.Near("WindowNet.CenterOffsetMeters", view.WindowNet.CenterOffsetMeters, new Vector3(.000023364824f, .00018471217f, .001091957f), SmallTolerance);
            gaps.Near("WindowNet.RippleMeters", view.WindowNet.RippleMeters, .002201939, SmallTolerance);
            VerifyReferenceLights(gaps, "DashScreen", view.DashScreen, orangeLit: true);
            gaps.Add(view.BodyAnchors.Valid == 1, $"BodyAnchors.Valid = {view.BodyAnchors.Valid} (attendu 1)");
            gaps.Near("BodyAnchors.Hood", view.BodyAnchors.Hood, new Vector3(.01790f, .75000f, -1.15563f));
            gaps.Near("BodyAnchors.Rear", view.BodyAnchors.Rear, new Vector3(.01790f, .70000f, 2.35000f));
            VerifyWake(gaps, in view.Wake);
            VerifyWindscreenBuffer(gaps, host.Buffers.Windscreen, view.Weather.RainRateMmPerHour);
            VerifyDescriptions(gaps, host.Info);

            gaps.Run("PublishWaterFixture", () => VerifyWeatherLook(gaps, host));
            gaps.Run("SettleSoftParts", () => VerifySoftParts(gaps, host));
            gaps.Run("SetTirePoints", () => VerifyTirePoints(gaps, host));
            gaps.Run("GrassChunk", () => VerifyGrassChunk(gaps, host));
            VerifyKeychainLoop(gaps, host, pace, ref view, ref keys);
            gaps.Run("RehearseDashboard", () => VerifyDashboardRehearsal(gaps, host, pace, ref view));
            gaps.Run("RehearseWipers", () => VerifyWiperRehearsal(gaps, host));
            VerifyVerge(gaps);
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        foreach (string gap in gaps.Found) Console.WriteLine("    écart : " + gap);
        Require(gaps.Found.Count == 0, $"{gaps.Found.Count} écart(s) sur {gaps.Checked} contrôles : {string.Join(" ; ", gaps.Found.Take(8))}");
        Console.WriteLine($"    l'hôte calcule : {gaps.Checked} contrôles égaux aux références");
    }

    /// <summary>Les sessions de base n'ont ni écart ni meilleur temps : la vue construite avec les deux le prouve.</summary>
    private static void VerifyStageBooleans(Gaps gaps)
    {
        FrameView built = default;
        RacingGame.Physics.Contracts.VehicleFrame frame = FrameViewScenarios.Frame(Vector3.Zero);
        RacingGame.Session.StageStatus status = new(true, false, 1, 3, 12d, 90d, .5f) { DeltaSeconds = -.25 };
        FrameViewBuilder.Fill(in frame, in status, 1, 1, 0, new RacingGame.Frontend.CameraPose(Vector3.Zero, Quaternion.Identity, 60f),
            new RacingGame.Frontend.EngineCoordinates(RacingGame.Frontend.EngineAxes.Godot), ref built);
        gaps.Add(built.Stage.HasDelta == 1 && built.Stage.HasBest == 1,
            $"Stage.HasDelta, HasBest = {built.Stage.HasDelta}, {built.Stage.HasBest} avec un écart et un meilleur temps (attendu 1, 1)");
    }

    private static void VerifyKeychainView(Gaps gaps, in KeychainView keychain)
    {
        gaps.Near("Keychain.PositionMeters", keychain.PositionMeters, new Vector3(.03144469f, -.07641328f, .035668496f), SmallTolerance);
        gaps.Near("Keychain.VelocityMps", keychain.VelocityMps, new Vector3(-.032593314f, .014439032f, .059666682f));
        gaps.Near("Keychain.TwistRad", keychain.TwistRad, .242878);
        gaps.Near("Keychain.Squash", keychain.Squash, .02854843);
        gaps.Near("Keychain.LengthMeters", keychain.LengthMeters, .09, SmallTolerance);
        gaps.Near("Keychain.Direction", keychain.Direction, new Vector3(.34938544f, -.8490364f, .39631662f));
        gaps.Near("Keychain.AxisX", keychain.AxisX, new Vector3(.90947855f, .4090246f, .07448152f));
        gaps.Near("Keychain.Slackness", keychain.Slackness, 0);
        gaps.Near("Keychain.LoopDistanceMeters", keychain.LoopDistanceMeters, .09000, SmallTolerance);
    }

    private static void VerifyReferenceLights(Gaps gaps, string name, in DashboardScreenView screen, bool orangeLit)
    {
        gaps.Add(screen.LightCount == 17, $"{name}.LightCount = {screen.LightCount} (attendu 17)");
        int wrong = 0;
        string wrongDetail = "";
        for (int i = 0; i < 17; i++)
        {
            DashLedView led = screen.Lights[i];
            // Indice 12 (orange, 160/255) : voyant allumé à l'image 400 depuis le calibrage thermique du plan 98 (716bb7b9).
            bool ok = i switch
            {
                16 => led.Lit == 1 && MathF.Abs(led.R - 1f) <= 5e-4f && MathF.Abs(led.G - .910f) <= 5e-4f && MathF.Abs(led.B - .753f) <= 5e-4f && MathF.Abs(led.Intensity - 2f) <= Tolerance,
                12 => orangeLit
                    ? led.Lit == 1 && MathF.Abs(led.R - 1f) <= 5e-4f && MathF.Abs(led.G - .627451f) <= 5e-4f && led.B <= 5e-4f && MathF.Abs(led.Intensity - 2f) <= Tolerance
                    : led.Lit == 0 && led.Intensity == 0f,
                _ => led.Lit == 0 && led.Intensity == 0f,
            };
            if (!ok)
            {
                wrong++;
                DashLedView d = screen.Lights[i];
                wrongDetail += $" [indice {i} : lit {d.Lit}, RGB ({d.R}, {d.G}, {d.B}), intensité {d.Intensity}]";
            }
        }
        gaps.Add(wrong == 0, $"{name}.Lights : {wrong} voyant(s) différent(s){wrongDetail} (allumés : indice 12 (1, 0.627, 0) et indice 16 (1, 0.910, 0.753), intensité 2)");
    }

    private static void VerifyWake(Gaps gaps, in WakeView wake)
    {
        gaps.Add(wake.Count == 2, $"Wake.Count = {wake.Count} (attendu 2)");
        (Vector3 Position, float Speed, Vector3 Direction)[] expected =
        [
            (new Vector3(5.3091335f, -1.1825876f, -116.873604f), 12.05677f, new Vector3(-.0073950267f, -.0027114383f, .999969f)),
            (new Vector3(9.639231f, -1.1504897f, -92.2377f), 11.332f, new Vector3(.29240233f, -.00028893928f, .9562954f)),
        ];
        for (int i = 0; i < expected.Length; i++)
        {
            WakeCar car = wake.Cars[i];
            gaps.Near($"Wake.Cars[{i}].Position", car.Position, expected[i].Position);
            gaps.Near($"Wake.Cars[{i}].Speed", car.Speed, expected[i].Speed, 1e-3);
            gaps.Near($"Wake.Cars[{i}].Direction", car.Direction, expected[i].Direction);
        }
    }

    private static void VerifyWindscreenBuffer(Gaps gaps, IWindscreenBuffer? water, float rainRateMmPerH)
    {
        gaps.Near("Weather.RainRateMmPerHour", rainRateMmPerH, 3.519, 5e-4);
        if (water is null)
        {
            gaps.Add(false, "tampon du pare-brise absent après SetWindscreen");
            return;
        }
        double sum = 0d;
        foreach (float film in water.FilmMicrometers) sum += film;
        gaps.Add(water.Wet && water.Drops.Length == 4088 && water.FilmCellsX == 128 && water.FilmCellsY == 64,
            $"pare-brise : mouillé {water.Wet}, {water.Drops.Length} gouttes, film {water.FilmCellsX} x {water.FilmCellsY} (attendu vrai, 4088, 128 x 64)");
        gaps.Near("pare-brise : somme du film (µm)", sum, 598.5361, .03);
        double volume = sum * 1e-6 * (FilmWidth / 128d) * (FilmHeight / 64d);
        gaps.Near("pare-brise : FilmVolumeM3 (volume du film publié)", water.FilmVolumeM3, volume, volume * 1e-3);
        gaps.Add(water.UnsweptCoverage is > 0f and <= 1f && water.SweptCoverage is >= 0f and <= 1f,
            $"pare-brise : couvertures balayée {water.SweptCoverage}, non balayée {water.UnsweptCoverage} (vitre mouillée : non balayée dans ]0, 1])");
    }

    private static void VerifyDescriptions(Gaps gaps, SessionInfo info)
    {
        IReadOnlyList<string> nodes = info.Vehicle.Visual.DashboardLightNodes;
        gaps.Add(nodes.Count == 17 && nodes[0] == "Asset/COCKPIT_HR_185/LEDRPM_0_261" && nodes[^1] == "Asset/COCKPIT_HR_185/LED_LIGHTS_208",
            $"VehicleVisualInfo.DashboardLightNodes : {nodes.Count} nœud(s) (attendu 17, de LEDRPM_0_261 à LED_LIGHTS_208)");
        IReadOnlyList<string> signals = info.Vehicle.Visual.DashboardSignals;
        gaps.Add(signals.Count == 29 && signals[0] == "engineRunning" && signals[9] == "rpm" && signals[25] == "lapDeltaSeconds" && signals[28] == "damageWarning",
            $"VehicleVisualInfo.DashboardSignals : {signals.Count} nom(s) (attendu 29 : engineRunning 0, rpm 9, lapDeltaSeconds 25, damageWarning 28)");
        IReadOnlyList<int> order = info.StageScene?.Grass.PointOrder ?? [];
        int[] head = [779, 656, 607, 1441, 1069, 2139, 342, 2190];
        gaps.Add(order.Count == 2304 && order.Take(head.Length).SequenceEqual(head) && order.Distinct().Count() == 2304,
            $"GrassInfo.PointOrder : {order.Count} indice(s) (attendu 2304 distincts commençant par {string.Join(", ", head)})");
        gaps.Add(info.Stage.OverlayReady, "StageInfo.OverlayReady faux après la construction du maillage et 401 images");
    }

    private static void VerifyWeatherLook(Gaps gaps, GameHost host)
    {
        WeatherLookView look = HostWeatherLook.Compute(.5f, .7f, 1f);
        gaps.Near("aspect (0.5, 0.7, 1) : soleil", look.SunFactor, .6, 5e-4);
        gaps.Near("aspect (0.5, 0.7, 1) : ambiante", look.AmbientEnergyFactor, .94, 5e-4);
        gaps.Near("aspect (0.5, 0.7, 1) : fond", look.BackgroundFactor, .775, 5e-4);
        gaps.Near("aspect (0.5, 0.7, 1) : poids de la couleur ambiante", look.AmbientColorWeight, .275, 5e-4);
        gaps.Near("aspect (0.5, 0.7, 1) : densité du brouillard", look.FogDensity, .0013086, 1e-6);
        WaterFixture? water = host.PublishWaterFixture();
        if (water is null)
        {
            gaps.Add(false, "PublishWaterFixture : aucun état d'eau sous la pluie");
            return;
        }
        WeatherLookView expected = HostWeatherLook.Compute(Math.Clamp((water.CloudCover01 - .2f) / .8f, 0f, 1f),
            Math.Clamp(water.Intensity / 100f, 0f, 1f), Math.Clamp(water.OffRoadDepthMeters / .001f, 0f, 1f));
        WeatherLookView actual = water.Look;
        gaps.Near("WaterFixture.Look.SunFactor", actual.SunFactor, expected.SunFactor);
        gaps.Near("WaterFixture.Look.AmbientEnergyFactor", actual.AmbientEnergyFactor, expected.AmbientEnergyFactor);
        gaps.Near("WaterFixture.Look.BackgroundFactor", actual.BackgroundFactor, expected.BackgroundFactor);
        gaps.Near("WaterFixture.Look.FogDensity", actual.FogDensity, expected.FogDensity, 1e-6);
    }

    private static void VerifySoftParts(Gaps gaps, GameHost host)
    {
        SoftPartsView soft = host.SettleSoftParts(new Vector3(0f, 9.80665f, 14.7f), 2f);
        gaps.Near("SettleSoftParts : tête", soft.Driver.HeadOffsetMeters, new Vector3(0f, 0f, -.03575f), SmallTolerance);
        gaps.Near("SettleSoftParts : torse", soft.Driver.TorsoOffsetMeters, new Vector3(0f, 0f, -.02145f), SmallTolerance);
        gaps.Near("SettleSoftParts : tangage", soft.Driver.HeadPitchRad, .04290);
        gaps.Near("SettleSoftParts : roulis", soft.Driver.HeadRollRad, 0);
        gaps.Near("SettleSoftParts : filet", soft.WindowNet.CenterOffsetMeters, new Vector3(0f, 0f, -.00447f), SmallTolerance);
        gaps.Near("SettleSoftParts : ondulation", soft.WindowNet.RippleMeters, 0, SmallTolerance);
    }

    private static void VerifyTirePoints(Gaps gaps, GameHost host)
    {
        List<Vector3> points = [];
        foreach (float axial in (float[])[-.15f, .15f])
            foreach (float radius in (float[])[.3475f, .22f])
                for (int k = 0; k < 16; k++)
                    points.Add(new Vector3(axial, radius * MathF.Cos(k * MathF.Tau / 16f), radius * MathF.Sin(k * MathF.Tau / 16f)));
        host.SetTirePoints(0, points.ToArray(), out TireGeometryView tire);
        gaps.Add(tire.Measured == 1, $"SetTirePoints : mesuré {tire.Measured} (attendu 1)");
        gaps.Near("SetTirePoints : rayon extérieur", tire.OuterRadiusMeters, .3475);
        gaps.Near("SetTirePoints : rayon de jante", tire.RimRadiusMeters, .22);
        gaps.Near("SetTirePoints : demi-largeur", tire.HalfWidthMeters, .15);
    }

    private static void VerifyGrassChunk(Gaps gaps, GameHost host)
    {
        GrassPointView[] points = new GrassPointView[2304];
        int count = host.GrassChunk(0, 0, points);
        gaps.Add(count == 2304, $"GrassChunk : {count} points (attendu 2304)");
        GrassPointView first = points[0];
        gaps.Near("GrassChunk : décalage X", first.OffsetXMeters, 0, SmallTolerance);
        gaps.Near("GrassChunk : décalage Z", first.OffsetZMeters, .1092018, SmallTolerance);
        gaps.Near("GrassChunk : lacet", first.YawRad, 3.270996);
        gaps.Near("GrassChunk : échelle", first.Scale, host.Info.StageScene!.Look.Ground?.Style == GroundStyle.Varied ? 1.05163 : 1.10816);
        gaps.Near("GrassChunk : tirage", first.Draw, .4063646);
    }

    /// <summary>La boucle-centre reçue raccourcit la ficelle ; au-delà de 80 % de la longueur elle vaut 0.</summary>
    private static void VerifyKeychainLoop(Gaps gaps, GameHost host, SteppedHost pace, ref FrameView view, ref long keys)
    {
        foreach ((float loop, float applied) in ((float, float)[])[(.05f, .05f), (.08f, 0f)])
        {
            host.Commands.SetKeychainContacts(new KeychainContactsCommand(null, null, new Vector3(0f, -.1f, 0f), Vector3.UnitY, loop));
            for (int i = 0; i < 30; i++)
            {
                host.Tick(Frame, ref view);
                pace.Advance(Frame);
            }
            float distance = view.Keychain.PositionMeters.Length();
            gaps.Near($"Keychain.LoopDistanceMeters (boucle-centre {loop})", view.Keychain.LoopDistanceMeters, MathF.Max(distance - applied, 1e-4f), SmallTolerance);
        }
    }

    private static void VerifyDashboardRehearsal(Gaps gaps, GameHost host, SteppedHost pace, ref FrameView view)
    {
        DashboardRehearsalCommand command = new() { Active = 1, TimeSeconds = 9d };
        Signal(ref command.Signals, DashboardSignalId.EngineRunning, 0f);
        host.RehearseDashboard(in command);
        Signal(ref command.Signals, DashboardSignalId.EngineRunning, 1f);
        Signal(ref command.Signals, DashboardSignalId.Rpm, 6500f);
        Signal(ref command.Signals, DashboardSignalId.Gear, 3f);
        Signal(ref command.Signals, DashboardSignalId.SpeedKph, 180f);
        command.TimeSeconds = 10d;
        DashboardScreenView screen = host.RehearseDashboard(in command);
        string speed = screen.Slots[(int)DashSlot.Speed].Text.Text(), gear = screen.Slots[(int)DashSlot.Gear].Text.Text(), rpm = screen.Slots[(int)DashSlot.Rpm].Text.Text();
        gaps.Add(screen.PageCount == 3 && speed == "180" && gear == "3" && rpm == "6500 tr/min",
            $"RehearseDashboard : {screen.PageCount} pages, « {speed} », « {gear} », « {rpm} » (attendu 3, « 180 », « 3 », « 6500 tr/min »)");
        int lit = 0;
        for (int i = 0; i < screen.LightCount; i++) lit += screen.Lights[i].Lit;
        gaps.Add(screen.LightCount == 17 && lit == 17, $"RehearseDashboard à 10 s : {lit} voyant(s) allumé(s) sur {screen.LightCount} (attendu 17 sur 17)");
        command.TimeSeconds = 12d;
        VerifyReferenceLights(gaps, "RehearseDashboard à 12 s", host.RehearseDashboard(in command), orangeLit: false);
        host.Tick(Frame, ref view);
        pace.Advance(Frame);
        string published = view.DashScreen.Slots[(int)DashSlot.Speed].Text.Text();
        gaps.Add(published == "180", $"Tick pendant la répétition : vitesse affichée « {published} » (attendu « 180 »)");
        command.Active = 0;
        host.RehearseDashboard(in command);

        static void Signal(ref DashboardView signals, DashboardSignalId id, float value)
        {
            signals.Values[(int)id] = value;
            signals.AvailableMask |= 1UL << (int)id;
        }
    }

    private static void VerifyWiperRehearsal(Gaps gaps, GameHost host)
    {
        WiperRehearsalCommand command = new()
        {
            Active = 1, Restart = 1, Mode = 3, SpecificForce = new Vector3(0f, 0f, 9.80665f), StepSeconds = 1f / 120f, Steps = 120,
        };
        WiperRehearsalView dry = host.RehearseWipers(in command);
        gaps.Near("RehearseWipers 1 s : angle mené", dry.View.DriveAnglesRad.X, -1.83947);
        gaps.Near("RehearseWipers 1 s : lacet", dry.View.YawRad.X, 0);
        gaps.Near("RehearseWipers 1 s : levée", dry.View.LiftRad.X, 0);
        gaps.Add(dry.Parked == 0, $"RehearseWipers 1 s : rangé {dry.Parked} (attendu 0)");

        command.Steps = 240;
        command.RainRateMmPerH = 50f;
        // La vitre est redécrite : l'eau repart à sec, comme les essuie-glaces.
        host.Commands.SetWindscreen(new WindscreenFrame(FilmWidth, FilmHeight, .5f, [new WindscreenBladeFrame(new Vector2(.3f, .02f), new Vector2(1f, 0f), 1f)]));
        WiperRehearsalView wet = host.RehearseWipers(in command);
        IWindscreenBuffer water = host.Buffers.Windscreen!;
        gaps.Near("RehearseWipers 2 s sous la pluie : angle mené", wet.View.DriveAnglesRad.X, -2.39523);
        gaps.Add(water.Drops.Length == 4096, $"RehearseWipers 2 s sous la pluie : {water.Drops.Length} gouttes (attendu 4096)");
        gaps.Near("RehearseWipers 2 s sous la pluie : volume du film", water.FilmVolumeM3, 7.429e-6, 7.5e-9);
        gaps.Near("RehearseWipers 2 s sous la pluie : couverture balayée", water.SweptCoverage, .058214);
        gaps.Near("RehearseWipers 2 s sous la pluie : couverture non balayée", water.UnsweptCoverage, .069444);

        command.Passive = 1;
        command.RainRateMmPerH = 0f;
        command.Air = new Vector3(-40f, 10f, 0f);
        WiperRehearsalView passive = host.RehearseWipers(in command);
        gaps.Near("RehearseWipers passif : lacet", passive.View.YawRad.X, .001472, SmallTolerance);
        gaps.Near("RehearseWipers passif : levée", passive.View.LiftRad.X, 0);
        command.Active = 0;
        host.RehearseWipers(in command);
    }

    // Carte seule : celle de la session sort d'un fil de travail, sa publication ne peut pas porter un verdict déterministe.
    private static void VerifyVerge(Gaps gaps)
    {
        byte[] map = VergeMap.Build([0f, 0f, 10f, 0f, 0f, 10f], new Vector2(-8f, -8f));
        long sum = 0;
        foreach (byte texel in map) sum += texel;
        gaps.Add(map.Length == 512 * 512 && map.Count(t => t == 0) == 820 && map.Count(t => t < 255) == 4656 && sum == 66194771,
            $"carte des bas-côtés d'un triangle : {map.Length} octets, {map.Count(t => t == 0)} nuls, {map.Count(t => t < 255)} sous 255, somme {sum}");
    }
}
