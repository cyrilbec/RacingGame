using RacingGame.Frontend.Track;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence de la gomme et de l'eau : sur la spéciale par défaut, les octets de
/// <see cref="HostBuffers.RubberTexture"/> et <see cref="HostBuffers.WaterTexture"/> égalent la sortie de
/// <see cref="RubberOverlayGeometry.FoldRubber"/> et <see cref="RubberOverlayGeometry.FoldWater"/> sur l'instantané publié ; la taille et le format
/// sont ceux de <see cref="StageInfo"/> ; le maillage est prêt (<see cref="StageInfo.OverlayReady"/>) ; <c>Tick</c> n'alloue rien.
/// </summary>
internal static class FrontiereGommeScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";
    // Références relevées sur sebring, puis figées. À RECALIBRER : valeurs d'Imola (9881 stations) remplacées par celles de Sebring (11687).
    private const int RefRubberWidth = 11687, RefRubberHeight = 192;
    private const int RefWaterWidth = 11687, RefWaterHeight = 96;

    public static void Verify()
    {
        VerifyFolding();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-gomme-"));
        Directory.CreateDirectory(userData);
        try { Run(GameHostScenarios.FindClientRoot(), userData); }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Repliement sans allocation et repliement historique : mêmes octets, y compris au-delà de 16 384 stations.</summary>
    private static void VerifyFolding()
    {
        foreach (int stations in new[] { 100, 16384, 20000 })
        {
            const int laterals = 3;
            byte[] rg = new byte[stations * laterals * 2], debris = new byte[stations * laterals], water = new byte[stations * laterals];
            for (int i = 0; i < rg.Length; i++) rg[i] = (byte)(i * 31 + 7);
            for (int i = 0; i < debris.Length; i++) { debris[i] = (byte)(i * 13 + 1); water[i] = (byte)(i * 5 + 3); }
            byte[] rubber = RubberOverlayGeometry.FoldRubber(stations, laterals, rg, debris, out int w, out int h);
            byte[] into = new byte[rubber.Length + 5];
            Array.Fill(into, (byte)0xAA);
            RubberOverlayGeometry.FoldRubberInto(stations, laterals, rg, debris, into);
            Require(into.AsSpan(0, rubber.Length).SequenceEqual(rubber), $"repliement gomme {stations} stations : octets");
            Require(rubber.Length == w * h * 3 && into[rubber.Length] == 0xAA, $"repliement gomme {stations} stations : taille");
            byte[] folded = RubberOverlayGeometry.FoldWater(stations, laterals, water, out w, out h);
            byte[] waterInto = new byte[folded.Length];
            Array.Fill(waterInto, (byte)0xAA);
            RubberOverlayGeometry.FoldWaterInto(stations, laterals, water, waterInto);
            Require(waterInto.AsSpan().SequenceEqual(folded) && folded.Length == w * h, $"repliement eau {stations} stations : octets");
        }
    }

    private static void Run(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        HostOptions options = new()
        {
            LoopOptions = pace.LoopOptions,
            Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
            VehicleId = VehicleId,
            StageId = StageId,
            RubberLevel = .5f,
            Conditions = new HostConditions(HostWeatherPreset.Constant, 40f, 0, 1d, HostInitialWater.Soaked, null),
            DriverOverride = new ScriptedDriver(Enumerable.Repeat(new DriverInputs { RequestedGear = 1, Throttle = .6f }, 20_000)),
        };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        StageInfo info = host.Info.Stage;
        Require(info.RubberTexture is not null && info.WaterTexture is not null, "textures de gomme et d'eau annoncées");
        RubberTextureInfo ri = info.RubberTexture!.Value, wi = info.WaterTexture!.Value;
        Require(ri.Format == HostTextureFormat.Rgb8 && wi.Format == HostTextureFormat.R8, "formats des textures");
        Require(ri.Width == RefRubberWidth && ri.Height == RefRubberHeight, $"référence gomme : {ri.Width}x{ri.Height}");
        Require(wi.Width == RefWaterWidth && wi.Height == RefWaterHeight, $"référence eau : {wi.Width}x{wi.Height}");
        Require(host.Buffers.RubberTexture.Length == ri.Width * ri.Height * 3 && host.Buffers.WaterTexture.Length == wi.Width * wi.Height, "tailles des tampons");
        // Banc de tools/godot/verify_rubber_overlay.gd : des débris peints directement dans la grille doivent être publiés.
        RubberFixture? painted = host.PaintRubberFixture(offset => (0f, 0f, offset < -4 && offset > -7 ? .9f : 0f));
        Require(painted is { HasDebris: true }, "PaintRubberFixture : débris peints absents du canal publié");

        // Valeurs relevées : bande centrale de gomme, billes à droite, débris à gauche.
        TrackRubberState state = host.Rubber!;
        RubberGrid grid = state.Grid;
        for (int s = 0; s < grid.StationCells; s++)
            for (int l = 0; l < grid.LateralCells; l++)
            {
                float offset = -grid.HalfWidthMeters + 2 * grid.HalfWidthMeters * l / (grid.LateralCells - 1);
                int i = s * grid.LateralCells + l;
                grid.Rubber[i] = MathF.Abs(offset) < 2 ? .9f : 0;
                grid.Marbles[i] = offset > 4 && offset < 7 ? .9f : 0;
                grid.Debris[i] = offset < -4 && offset > -7 ? .9f : 0;
            }
        using SteppedHost running = pace.Start(host);

        // Le maillage se construit hors du thread du moteur : prêt peu après Compose.
        HeadlessEnvironment.Until(() => info.OverlayMesh.IsCompleted, "construction du maillage de superposition");
        Require(!info.OverlayReady, "OverlayReady écrit avant le premier Tick");

        FrameView view = default;
        const double frame = 1d / 60d;
        host.Tick(frame, ref view);
        Require(info.OverlayReady, "OverlayReady au Tick qui suit la construction du maillage");
        int rubberChecks = 0, waterChecks = 0;
        bool Compared(bool rubberSide)
        {
            if (view.Version == 0) return false;
            if (rubberSide)
            {
                if (view.Ground.RubberRevision == 0 || state.Latest is not { } snap || snap.Version != (int)view.Ground.RubberRevision) return false;
                byte[] expected = RubberOverlayGeometry.FoldRubber(snap.StationCells, snap.LateralCells, snap.Rg8, snap.Debris8, out int w, out int h);
                Require(w == ri.Width && h == ri.Height, "gomme : taille publiée");
                Require(host.Buffers.RubberTexture.SequenceEqual(expected), "gomme : octets de la texture");
                Require(expected.Any(b => b != 0), "gomme : texture non vide");
                return true;
            }
            if (view.Ground.WaterRevision == 0 || host.Water!.Latest is not { } water || water.Version != (int)view.Ground.WaterRevision) return false;
            byte[] expectedWater = RubberOverlayGeometry.FoldWater(water.Layout.StationCells, water.Layout.LateralCells, water.R8, out int ww, out int wh);
            Require(ww == wi.Width && wh == wi.Height, "eau : taille publiée");
            Require(host.Buffers.WaterTexture.SequenceEqual(expectedWater), "eau : octets de la texture");
            Require(expectedWater.Any(b => b != 0), "eau : texture non vide");
            return true;
        }
        HeadlessEnvironment.Until(() =>
        {
            // Comparaison entre l'image et l'avance du temps : la boucle attend, la publication copiée est la dernière.
            host.Tick(frame, ref view);
            if (Compared(true)) rubberChecks++;
            if (Compared(false)) waterChecks++;
            pace.Advance(frame);
            return rubberChecks >= 3 && waterChecks >= 3;
        }, "textures de gomme et d'eau comparées trois fois chacune");
        Require(rubberChecks >= 3 && waterChecks >= 3, $"textures comparées : gomme {rubberChecks}, eau {waterChecks}");

        // Zéro allocation sur le thread du moteur, révisions comprises.
        for (int i = 0; i < 20; i++) pace.Image(frame, ref view);
        long allocated = 0;
        for (int i = 0; i < 600; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            host.Tick(frame, ref view);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            pace.Advance(frame);
        }
        Require(allocated == 0, $"Tick a alloué {allocated} octets sur 600 appels (attendu 0)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
