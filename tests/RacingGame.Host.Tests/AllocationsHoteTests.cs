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
}
