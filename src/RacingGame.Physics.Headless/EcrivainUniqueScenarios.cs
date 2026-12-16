using static RacingGame.Harness.FrontiereClientScenarios;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Features;

namespace RacingGame.Physics.Headless;

/// <summary>
/// « frontière : écrivain unique » (plan 118) : chaque champ de premier niveau de <see cref="FrameView"/> a un seul écrivain, module de
/// <see cref="HostFeatures.All"/> ou écrivain hors modules de <see cref="HostFeatures.CoreWriters"/>. Trois volets : table statique,
/// octets réellement modifiés par chaque <c>Publish</c> sur la séquence de référence, table fictive à deux écrivains refusée.
/// </summary>
internal static class EcrivainUniqueScenarios
{
    public static void Verify()
    {
        List<HoteReferenceScenarios.Field> fields = HoteReferenceScenarios.FieldsOf();
        HashSet<string> names = [.. fields.Select(f => f.Name)];

        // 1. Statique : les écrivains déclarés sont disjoints et nomment des champs existants.
        List<(string Owner, string[] Writes)> table = [.. HostFeatures.All.Select(e => (e.Name, e.Writes)), .. HostFeatures.CoreWriters.Select(c => (c.Name, c.Writes))];
        string? error = CheckTable(table, names);
        if (error is not null) throw new InvalidOperationException($"table des écrivains : {error}");

        // 2. Dynamique : les champs dont les octets changent pendant un Publish sont déclarés par ce module.
        Dictionary<string, HostFeatureEntry> entries = HostFeatures.All.ToDictionary(e => e.Name);
        WriteProbe probe = new(fields, entries);
        FrontiereClientHote.PlayWithProbe(probe);
        if (probe.Failures.Count > 0) throw new InvalidOperationException(string.Join("; ", probe.Failures.Take(5)));
        Console.WriteLine($"  écrivain unique : {HostFeatures.All.Length} modules, {probe.Publishes} publications observées, {probe.Changes} changements de champ, tous déclarés");

        // 3. Négatif : deux écrivains du même champ font échouer la vérification statique.
        List<(string, string[])> faux = [("a", [nameof(FrameView.Camera)]), ("b", [nameof(FrameView.Camera), nameof(FrameView.Photo)])];
        if (CheckTable(faux, names) is null) throw new InvalidOperationException("table fictive à deux écrivains du champ Camera acceptée");
        if (CheckTable([("c", ["ChampInexistant"])], names) is null) throw new InvalidOperationException("champ inexistant accepté");
    }

    private static string? CheckTable(IEnumerable<(string Owner, string[] Writes)> table, HashSet<string> names)
    {
        Dictionary<string, string> owner = [];
        foreach ((string name, string[] writes) in table)
            foreach (string field in writes)
            {
                if (!names.Contains(field)) return $"{name} écrit {field}, qui n'est pas un champ de FrameView";
                if (!owner.TryAdd(field, name)) return $"{field} écrit par {owner[field]} et par {name}";
            }
        return null;
    }

    private sealed class WriteProbe(List<HoteReferenceScenarios.Field> fields, Dictionary<string, HostFeatureEntry> entries) : IFeatureProbe
    {
        private readonly byte[] _before = new byte[Marshal.SizeOf<FrameView>()];
        private readonly HashSet<string> _reported = [];
        public List<string> Failures { get; } = [];
        public int Publishes { get; private set; }
        public int Changes { get; private set; }

        public void Before(IHostFeature feature, in FrameView view) =>
            MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1)).CopyTo(_before);

        public void After(IHostFeature feature, in FrameView view)
        {
            Publishes++;
            ReadOnlySpan<byte> after = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
            bool known = entries.TryGetValue(feature.Name, out HostFeatureEntry? entry);
            if (!known && _reported.Add(feature.Name)) Failures.Add($"module {feature.Name} sans entrée dans HostFeatures.All");
            foreach (HoteReferenceScenarios.Field field in fields)
            {
                if (_before.AsSpan(field.Offset, field.Size).SequenceEqual(after.Slice(field.Offset, field.Size))) continue;
                Changes++;
                if (known && Array.IndexOf(entry!.Writes, field.Name) < 0 && _reported.Add($"{feature.Name}/{field.Name}"))
                    Failures.Add($"module {feature.Name} modifie {field.Name}, absent de ses Writes");
            }
        }
    }
}

internal static partial class FrontiereClientHote
{
    /// <summary>Séquence de référence du plan 118 (même session que <see cref="PlayHoteReference"/>), jouée avec un observateur des modules.</summary>
    internal static void PlayWithProbe(IFeatureProbe probe)
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ecrivain-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            HostOptions options = RainOptions(clientRoot, userData, pace, [VehicleId, VehicleId], HostBirdDensity.Normal);
            using GameHost host = GameHost.Create(options);
            host.Compose();
            RainSetup(host);
            ProbeClient client = new(host.Info);
            using SteppedHost running = pace.Start(host);
            host.FeatureProbe = probe;
            FrameView view = default;
            for (int i = 0; i < HoteReferenceScenarios.Frames; i++)
            {
                if (i == HoteReferenceScenarios.ResetFrame) host.Commands.Send(HostAction.ResetAttempt);
                host.UpdateControls(Frame);
                host.Tick(Frame, ref view);
                client.Apply(in view, host.Buffers, host.Events);
                pace.Advance(Frame);
            }
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
