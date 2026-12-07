using System.Text.RegularExpressions;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 84, prompt 02 : chaque client du registre utilise chaque export de <c>rg_host.h</c> et affecte chaque option de session.</summary>
internal static class FrontiereCouvertureScenarios
{
    // Catégories fermées (contrat-registre-clients.md).
    private static readonly string[] PlomberieC = ["rg_api_version", "rg_frame_view_size", "rg_last_error", "rg_content_free"];
    private static readonly string[] Diagnostic = ["rg_diag_solver_hash", "rg_host_copy_ffb_telemetry"];

    // Option de session (nom C#) : options affectées par chaque client.
    private static readonly string[] SessionOptions = ["OfflineStep", "ReplayCameras", "ReplayPath"];

    private static IReadOnlyDictionary<string, string> Derogation(string client) => client == "Unreal" ? UnrealDerogation : GodotDerogation;

    private static readonly Dictionary<string, string> GodotDerogation = new()
    {
        ["OfflineStep"] = "plan 84, prompt 07 : rendu d'un rejeu en images",
        ["ReplayCameras"] = "plan 84, prompt 07 : rendu d'un rejeu en images",
    };

    private static readonly Dictionary<string, string> UnrealDerogation = new()
    {
        ["rg_host_set_weather_base"] = "plan 84, prompt 03 : météo et télémétrie",
        ["rg_host_set_telemetry_visible"] = "plan 84, prompt 03 : météo et télémétrie",
        ["rg_host_set_viewer"] = "plan 84, prompt 04 : viewer",
        ["rg_host_set_free_camera"] = "plan 84, prompt 05 : caméra libre et rejeu",
        ["rg_host_free_camera_dragging"] = "plan 84, prompt 05 : caméra libre et rejeu",
        ["rg_host_replay_command"] = "plan 84, prompt 05 : caméra libre et rejeu",
        ["rg_content_describe_stage"] = "plan 84, prompt 08 : liaison des exports de vérification",
        ["rg_host_adjust_cockpit"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_adjust_seat"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_duplicate_profile"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_set_simulated_connected"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_set_simulated_axis"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_set_simulated_button"] = "plan 84, prompt 09 : commandes testées",
        ["rg_host_present_free"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_ground_height"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_force_tire_shape"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_settle_soft_parts"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_rehearse_dashboard"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_rehearse_wipers"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_paint_rubber_fixture"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_publish_water_fixture"] = "plan 84, prompt 10 : présentation testée",
        ["rg_host_set_rain_override"] = "plan 84, prompt 10 : présentation testée",
    };

    internal static IEnumerable<(string Table, IReadOnlyDictionary<string, string> Entries)> ExceptionTables() =>
        ClientRegistry.All.Select(c => ($"Derogation[{c.Name}]", Derogation(c.Name)));

    public static void Verify(ClientSource client)
    {
        string header = Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "src", "RacingGame.Host.Native", "include", "rg_host.h");
        string[] exports = [.. Regex.Matches(File.ReadAllText(header), @"\b(rg_\w+)\s*\(").Select(m => m.Groups[1].Value).Distinct()];
        Require(exports.Length > 40, $"{exports.Length} exports lus dans rg_host.h");
        IClientReader reader = ClientReader.For(client);
        IReadOnlyDictionary<string, string> derogations = Derogation(client.Name);
        bool dotnet = client.Language == "cs";
        List<string> unused = [], stale = [];
        foreach (string export in exports)
        {
            bool exempt = (dotnet && PlomberieC.Contains(export)) || Diagnostic.Contains(export);
            bool used = reader.UsesEntryPoint(export);
            bool derogated = derogations.ContainsKey(export);
            if (!used && !exempt && !derogated) unused.Add(export);
            if (used && derogated) stale.Add($"{export} (utilisé)");
        }
        foreach (string option in SessionOptions)
        {
            bool set = reader.SetsSessionOption(option);
            bool derogated = derogations.ContainsKey(option);
            if (!set && !derogated) unused.Add($"option {option}");
            if (set && derogated) stale.Add($"{option} (affectée)");
        }
        foreach (string key in derogations.Keys)
            if (!exports.Contains(key) && !SessionOptions.Contains(key)) stale.Add($"{key} (inconnu)");
        Require(unused.Count == 0, $"{unused.Count} export(s) ou option(s) non utilisés par {client.Name}, sans dérogation : {string.Join(", ", unused)}");
        Require(stale.Count == 0, $"dérogations périmées de {client.Name} : {string.Join(", ", stale)}");
        Console.WriteLine($"    couverture ({client.Name}) : {exports.Length} exports, {derogations.Count} dérogations");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
