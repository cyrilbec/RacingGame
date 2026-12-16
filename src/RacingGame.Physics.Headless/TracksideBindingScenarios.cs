using System.Reflection;
using System.Text;
using System.Text.Json;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>Scénarios « bordpiste : table de liaison » : export rg_host_trackside_bindings (rang, parent, famille, clip, liaisons).</summary>
internal static class TracksideBindingScenarios
{
    private const string EntryPoint = "rg_host_trackside_bindings";

    /// <summary>Vérifie la présence de l'export natif ; la parité des valeurs est ajoutée avec la struct (prompt 03).</summary>
    public static void Table()
    {
        bool present = typeof(Exports).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(m => m.GetCustomAttribute<System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute>()?.EntryPoint)
            .Contains(EntryPoint);
        if (!present) throw new InvalidOperationException($"export absent : {EntryPoint}");
    }
}
