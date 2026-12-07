using System.Reflection;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 83 prompt 06 : chaque constante de <c>PresentationConstants</c> est lue par les deux clients (Godot : <c>PresentationConstants.&lt;Nom&gt;</c> ;
/// Unreal : <c>RG_&lt;NOM&gt;</c>) et les anciens noms locaux du <c>contrat-constantes.md</c> ont disparu.
/// </summary>
internal static class FrontiereConstantesScenarios
{
    /// <summary>Anciens noms locaux (identifiants entiers), par client ; les lignes « littéral » n'ont pas de nom.</summary>
    private static readonly string[] OldGodot = ["WindowSeconds", "MaxSampleAgeSeconds", "AttitudeGain", "NoticeSeconds", "BiasBarSeconds"];
    private static readonly string[] OldUnreal = ["FfbWindowSeconds", "FfbMaxSampleAgeSeconds", "HubAttitudeGain", "NoticeSeconds", "Gt3BiasBarSeconds", "FfbSampleCapacity"];

    /// <summary>Constantes qu'Unreal ne lit pas (lues par « aucune exception sans plan ») ; vide depuis le plan 84, prompt 04.</summary>
    internal static readonly Dictionary<string, string> UnrealDerogation = new();

    /// <summary>
    /// Constantes <c>Bird*</c> que les clients ne lisent pas encore (plan 64) ; retirées à son prompt 10. Pas de contrôle de péremption : les deux
    /// clients les lisent dans des branches parallèles.
    /// </summary>
    internal static readonly Dictionary<string, string> AwaitedByClients = new[]
    {
        "BirdWingFlapDeg", "BirdWingTipFlapDeg", "BirdWingTipLagRad", "BirdNeckBlendMeters", "BirdNeckMarginMeters", "BirdShadowMesh", "BirdShadowLod",
    }.ToDictionary(name => name, _ => FrontiereClientScenarios.BirdPlanTag + " rendu des oiseaux, prompts 07 et 08");

    private static string Macro(string name) => "RG_" + Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", "_").ToUpperInvariant();

    private static string ReadAll(string root, params string[] extensions)
    {
        System.Text.StringBuilder all = new();
        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            string[] parts = relative.Split('/');
            if (parts.Any(p => p is "obj" or "bin" or ".godot" or "Binaries" or "Intermediate" or "Saved")) continue;
            if (parts[0] is "vehicles" or "stages" or "surfaces" or "vegetation" or "trackside" or "wildlife") continue;
            if (!extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)) continue;
            foreach (string line in File.ReadAllLines(file))
                if (!line.TrimStart(' ', '\t').StartsWith("//", StringComparison.Ordinal)) all.AppendLine(line);
        }
        return all.ToString();
    }

    private static bool HasWord(string text, string word) => Regex.IsMatch(text, @"\b" + Regex.Escape(word) + @"\b");

    public static void Verify()
    {
        string godot = ReadAll(GameHostScenarios.FindClientSources(), ".cs");
        string unrealRoot = Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "src", "clients", "RacingGame.Client.Unreal");
        string unreal = ReadAll(Path.Combine(unrealRoot, "Source"), ".cpp", ".h") + ReadAll(Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "tools", "unreal"), ".py");
        FieldInfo[] fields = typeof(PresentationConstants).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).ToArray();
        Require(fields.Length == 31, $"{fields.Length} constantes de PresentationConstants (attendu 31)");
        List<string> missing = [];
        foreach (FieldInfo f in fields)
        {
            bool awaited = AwaitedByClients.ContainsKey(f.Name);
            if (!awaited && !godot.Contains("PresentationConstants." + f.Name, StringComparison.Ordinal)) missing.Add($"Godot ne lit pas PresentationConstants.{f.Name}");
            bool unrealReads = HasWord(unreal, Macro(f.Name));
            if (!unrealReads && !awaited && !UnrealDerogation.ContainsKey(f.Name)) missing.Add($"Unreal ne lit pas {Macro(f.Name)}");
            if (unrealReads && UnrealDerogation.ContainsKey(f.Name)) missing.Add($"dérogation périmée : Unreal lit {Macro(f.Name)}");
        }
        foreach (string old in OldGodot) if (HasWord(godot, old)) missing.Add($"ancien nom Godot présent : {old}");
        foreach (string old in OldUnreal) if (HasWord(unreal, old)) missing.Add($"ancien nom Unreal présent : {old}");
        if (!HasWord(unreal, "RG_FFB_TELEMETRY_CAPACITY")) missing.Add("Unreal ne lit pas RG_FFB_TELEMETRY_CAPACITY");
        if (!godot.Contains("HostBufferLimits.FfbTelemetryCapacity", StringComparison.Ordinal)) missing.Add("Godot ne lit pas HostBufferLimits.FfbTelemetryCapacity");
        Require(missing.Count == 0, $"{missing.Count} écart(s) : {string.Join(" ; ", missing)}");
        Console.WriteLine($"    constantes de présentation : {fields.Length} constantes lues par les deux clients, {OldGodot.Length + OldUnreal.Length} anciens noms absents");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
