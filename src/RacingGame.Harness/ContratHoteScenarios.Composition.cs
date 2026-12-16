using RacingGame.Physics;
using System.Reflection;
using System.Runtime.Loader;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>
/// Plan 77 prompt 09 : copie testable du chargeur de la racine de composition (le client Godot écrit la sienne au prompt 10) et scénario
/// « contrat d'hôte : composition ». Le nom de l'assembly de la racine est une chaîne, jamais un type référencé par le client.
/// </summary>
public static partial class ContratHoteCompositionScenarios
{
    internal const string CompositionAssembly = "RacingGame.Composition";

    /// <summary>
    /// Charge la racine par nom depuis <paramref name="directory"/>, dans le contexte qui a chargé le contrat (même identité de type),
    /// et instancie l'unique type implémentant <see cref="IHostFactory"/>.
    /// </summary>
    internal static IHostFactory LoadFactory(string directory)
    {
        AssemblyLoadContext context = AssemblyLoadContext.GetLoadContext(typeof(IHostFactory).Assembly) ?? AssemblyLoadContext.Default;
        string path = Path.Combine(directory, CompositionAssembly + ".dll");
        Assembly assembly = context.Assemblies.FirstOrDefault(a => a.GetName().Name == CompositionAssembly) ?? context.LoadFromAssemblyPath(path);
        Type[] types = assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IHostFactory).IsAssignableFrom(t)).ToArray();
        if (types.Length != 1) throw new InvalidOperationException($"{types.Length} fabrique(s) dans {CompositionAssembly} (attendu 1).");
        return (IHostFactory)Activator.CreateInstance(types[0])!;
    }

    public static void VerifyComposition()
    {
        IHostFactory factory = LoadFactory(AppContext.BaseDirectory);
        Require(factory.GetType().Assembly.GetName().Name == CompositionAssembly, "la fabrique ne vient pas de la racine de composition");
        Require(typeof(IHostFactory).Assembly == factory.GetType().GetInterface(nameof(IHostFactory))!.Assembly,
            "le type d'interface de la fabrique n'est pas celui du contrat chargé");
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-composition-"));
        Directory.CreateDirectory(userData);
        try
        {
            HostLaunch launch = new(HostEngine.Godot, GameHostScenarios.FindClientRoot(), userData);
            using IHostServices services = factory.Open(in launch);
            SessionStart start = new("2024_porsche_992_gt3_r", "sebring");
            using IGameSession session = services.CreateSession(in start, default);
            FrameView view = default;
            for (int i = 0; i < 20; i++) session.Tick(1.0 / 60.0, ref view);
            Require(session.Info.Vehicle.Id == "2024_porsche_992_gt3_r", "SessionInfo.Vehicle.Id inattendu");
            Require(session.VehicleId == "2024_porsche_992_gt3_r", "VehicleId inattendu");
            Require(factory is ILauncherFactory, "la racine de composition ne porte pas la fabrique du launcher");
            Require(((ILauncherFactory)factory).Catalog.Stages(launchContent(launch)).Count > 0, "catalogue de spéciales vide");
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch (IOException) { }
        }
    }

    /// <summary>« 0 octet par Tick » : session ouverte par la fabrique, vue lue par le client factice (contrat seul), allocations nulles après échauffement.</summary>
    public static void VerifyZeroAllocation()
    {
        IHostFactory factory = LoadFactory(AppContext.BaseDirectory);
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-zero-alloc-"));
        Directory.CreateDirectory(userData);
        try
        {
            HostLaunch launch = new(HostEngine.Godot, GameHostScenarios.FindClientRoot(), userData);
            using IHostServices services = factory.Open(in launch);
            SessionStart start = new("2024_porsche_992_gt3_r", "sebring", Conditions: new HostConditions(HostWeatherPreset.Constant, 40f, 0, 1d, HostInitialWater.FromWeather, null));
            using IGameSession session = services.CreateSession(in start, default);
            ProbeClient client = new(session.Info);
            FrameView view = default;
            long tickBytes = 0, readBytes = 0;
            const int frames = 600, warmup = 60;
            for (int i = 0; i < frames; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                session.Tick(1.0 / 60.0, ref view);
                long middle = GC.GetAllocatedBytesForCurrentThread();
                client.Apply(in view, session.Buffers, session.Events);
                long after = GC.GetAllocatedBytesForCurrentThread();
                if (i < warmup) continue;
                tickBytes += middle - before;
                readBytes += after - middle;
            }
            Require(tickBytes == 0, $"Tick : {tickBytes} octets alloués sur {frames - warmup} images (attendu 0)");
            Require(readBytes == 0, $"lecture de la vue : {readBytes} octets alloués sur {frames - warmup} images (attendu 0)");
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch (IOException) { }
        }
    }

    // Contenu disque du lancement : la racine fabrique elle-même la source quand le client n'en fournit pas.
    private static IContentSource launchContent(in HostLaunch launch) => new DiskContent(launch.ContentRoot, launch.UserDataDirectory!, launch.Engine);

    private sealed class DiskContent(string root, string userData, HostEngine engine) : IContentSource
    {
        public HostEngine Engine => engine;
        public string UserDataDirectory => userData;
        public bool Exists(string path) => File.Exists(Resolve(path));
        public byte[] ReadBytes(string path) => File.ReadAllBytes(Resolve(path));
        public IReadOnlyList<string> ListDirectories(string path) =>
            Directory.Exists(Resolve(path)) ? Directory.GetDirectories(Resolve(path)).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal).ToArray() : [];
        public bool TryGetDiskPath(string path, out string diskPath) { diskPath = Resolve(path); return File.Exists(diskPath); }
        public bool SceneExists(string path) => true;
        public void Warn(string message) { }
        private string Resolve(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
