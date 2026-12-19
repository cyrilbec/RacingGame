using System.Numerics;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session.Replay;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Plan 129, prompt 01 : l'image de l'hôte (commandes puis <c>Tick</c>) n'alloue rien en régime établi.</summary>
[Collection("Allocations")]
public sealed class AllocationsHoteTests
{
    [Fact(DisplayName = "hôte réel : image sans allocation en régime établi")]
    public void Image_sans_allocation_en_regime_etabli()
    {
        SteppedHost pace = new();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-alloc-"));
        Directory.CreateDirectory(userData);
        GameHost? host = null;
        try
        {
            host = GameHost.Create(new HostOptions
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "sebring",
                SimulatedControls = true,
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            });
            host.Compose();
            ControlProfile profile = ControlDefaults.Hardware("Pédalier simulé");
            DeviceIdentity wheel = new(SimulatedControlBackend.BackendId, "base", "base", "Base de direction simulée");
            DeviceIdentity pedals = new(SimulatedControlBackend.BackendId, "pedals", "pedals", "Pédalier simulé");
            profile.SetBindings(new(ControlActionKind.Steering, new AxisBinding(wheel, 0, AxisCalibration.Steering(-32768, 0, 32767))));
            profile.SetBindings(new(ControlActionKind.Throttle, new AxisBinding(pedals, 0, AxisCalibration.Pedal(0, 65535))));
            string? refused = host.Controls.Apply(profile);
            Assert.True(refused is null, "profil refusé : " + refused);
            pace.Start(host);
            host.SetFocused(true);
            host.SetSimulatedAxis("pedals", 0, 0f);

            FrameView view = default;
            const double Step = 1d / 60d;
            for (int i = 0; i < 5; i++) pace.Image(Step, ref view);
            host.SetSimulatedAxis("pedals", 0, 32768f); // mi-course : l'accélérateur sort de son verrou de repos
            for (int i = 0; i < 130; i++) { host.UpdateControls(Step); pace.Image(Step, ref view); }

            long allocated = 0;
            for (int i = 0; i < 1800; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.UpdateControls(Step);
                host.Tick(Step, ref view);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                pace.Advance(Step);
            }
            Assert.True(allocated == 0, $"UpdateControls + Tick ont alloué {allocated} octets sur 1 800 images (attendu 0)");
        }
        finally
        {
            pace.Dispose(); // avant l'hôte : sans cela la boucle ne s'arrête pas
            host?.Dispose();
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    [Fact(DisplayName = "enregistreur : préremplissage borné à 64 Mo, 300 s à la fréquence de la session")]
    public void Prefill_borne_par_le_budget()
    {
        int blockBytes = ReplayRecorder.BlockLength * System.Runtime.CompilerServices.Unsafe.SizeOf<DriverInputs>();
        int maximum = 64 * 1024 * 1024 / blockBytes;
        Assert.Equal(293, GameHost.PrefilledBlocksFor(1000));
        Assert.Equal(18, GameHost.PrefilledBlocksFor(60));
        Assert.Equal(16, GameHost.PrefilledBlocksFor(10));
        Assert.Equal(maximum, GameHost.PrefilledBlocksFor(1_000_000));
        Assert.InRange(GameHost.PrefilledBlocksFor(1000) * blockBytes, 1, 64 * 1024 * 1024);
        Console.Error.WriteLine($"PREFILL octets/bloc={blockBytes} max={maximum} blocs@1000Hz={GameHost.PrefilledBlocksFor(1000)}");
    }

    /// <summary>Reconstruction des billes et débris (fil de travail) : la deuxième construction réutilise ses tables et son tampon, le résultat reste identique.</summary>
    [Fact(DisplayName = "billes et débris : deuxième reconstruction sans allocation, contenu identique")]
    public void Reconstruction_des_billes_sans_allocation()
    {
        const int Stations = 100, Lateral = 11, Width = 32;
        float length = 200f;
        // Bande plane de 200 m sur 10 m, UV = (station, décalage), repère moteur = mètres.
        List<Vector3> positions = [];
        List<Vector2> uvs = [];
        List<int> indices = [];
        for (int i = 0; i <= 100; i++)
            for (int j = 0; j <= 10; j++) { positions.Add(new(i * 2f, 0f, j - 5f)); uvs.Add(new(i * 2f, j - 5f)); }
        for (int i = 0; i < 100; i++)
            for (int j = 0; j < 10; j++)
            {
                int a = i * 11 + j, b = a + 1, c = a + 11, d = c + 1;
                indices.AddRange([a, b, c, b, d, c]);
            }
        ScatterRoadIndex index = ScatterRoadIndex.Build(new OverlayMeshInfo([.. positions], [.. positions.Select(_ => Vector3.UnitY)], [.. uvs], [.. indices]));
        Vector3[] centres = [.. Enumerable.Range(0, 25).Select(k => new Vector3(k * 8f + 4f, 0f, 0f))];
        byte[] rubber = new byte[3 * Width * ((Stations + Width - 1) / Width) * Lateral];
        for (int pixel = 0; pixel < rubber.Length / 3; pixel++) { rubber[pixel * 3 + 1] = (byte)(60 + pixel % 150); rubber[pixel * 3 + 2] = (byte)(40 + pixel % 170); }
        RubberGridInfo grid = new(Stations, Lateral, 5f);

        using ScatterPublisher publisher = new(() => 40f);
        byte[] Build(out int blobLength) => publisher.Build(grid, Width, length, index, centres, rubber, new Vector3(100f, 0f, 0f), 40f, 1f, out blobLength);
        byte[] first = Build(out int firstLength).AsSpan(0, firstLength).ToArray();
        Assert.True(firstLength > ScatterPublisher.HeaderBytes + ScatterPublisher.ChunkBytes, "la première construction ne pose aucun pavé");
        Build(out _); // chauffe : capacité des tables
        long before = GC.GetAllocatedBytesForCurrentThread();
        byte[] second = Build(out int secondLength);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(first, second.AsSpan(0, secondLength).ToArray());
        Assert.True(allocated == 0, $"la reconstruction a alloué {allocated} octets (attendu 0)");
    }
}
