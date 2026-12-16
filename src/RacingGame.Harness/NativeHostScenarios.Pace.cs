using RacingGame.Physics;
using System.Diagnostics;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

/// <summary>Outils des scénarios « natif : » : hôtes sur temps virtuel, dossiers propres au processus, comptage des fils.</summary>
public static partial class NativeHostScenarios
{
    /// <summary>
    /// Boucle pas à pas d'un hôte natif : créer sous <see cref="Inject"/>, démarrer, <see cref="Attach(NativeHost)"/>, puis
    /// <see cref="Advance"/> après chaque image. Libérer avant l'hôte, sans quoi la boucle ne s'arrête pas.
    /// </summary>
    private sealed class NativePace : IDisposable
    {
        private readonly SteppedHost _stepped = new();

        /// <summary>Les hôtes créés dans la portée rendue (exports compris) prennent cette horloge.</summary>
        public IDisposable Inject()
        {
            Injected injected = new(_stepped);
            NativeHost.Injection = (new HostFactory { Configure = injected.Configure }, _stepped.Clock);
            return injected;
        }

        public void Attach(NativeHost host) => _stepped.Attach((GameHost)host.Host);

        public void Advance(double seconds) => _stepped.Advance(seconds);

        public void Dispose() => _stepped.Dispose();

        private sealed class Injected(SteppedHost stepped) : IDisposable
        {
            public HostOptions Configure(HostOptions options) => options with { LoopOptions = stepped.LoopOptions };

            public void Dispose() => NativeHost.Injection = null;
        }
    }

    /// <summary>Hôte désigné par une poignée rendue par <c>rg_host_create</c>.</summary>
    private static NativeHost HostOf(nint handle) => (NativeHost)GCHandle.FromIntPtr(handle).Target!;

    /// <summary>Dossier temporaire unique, supprimé à la sortie de portée.</summary>
    private sealed class ScenarioDirectory : IDisposable
    {
        public ScenarioDirectory(string prefix)
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName(prefix));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static int ThreadCount()
    {
        using Process process = Process.GetCurrentProcess();
        return process.Threads.Count;
    }

    /// <summary>
    /// Attend que le nombre de fils revienne à un près de <paramref name="before"/>, au plus le délai de garde. Pas de délai
    /// plus court : il déciderait du verdict sous charge. Un fil jamais libéré échoue ; seul échappe un fil qui s'éteindrait
    /// de lui-même avant la garde, qu'aucun délai ne distingue d'une extinction ralentie.
    /// </summary>
    private static int SettledThreadCount(int before)
    {
        int after = before;
        HeadlessEnvironment.Wait(() => Math.Abs((after = ThreadCount()) - before) <= 1);
        return after;
    }
}
