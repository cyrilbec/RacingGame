using System.Globalization;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>--write-session &lt;véhicule|-&gt; &lt;spéciale|-&gt; [--replay fichier] [--content racine] [--set option=valeur]…</c> : écrit la requête de
/// session (<see cref="RacingGame.Host.SessionRequest.FileName"/>) du dossier utilisateur Godot, comme le launcher, pour les scripts
/// <c>tools/godot</c>. Les options passent par le catalogue (dans l'ordre donné) ; « - » garde la valeur courante. Un rejeu est vérifié
/// avant l'écriture et apporte son véhicule et sa spéciale (code 1 et message sur un refus) ; une option refusée n'est que signalée.
/// Pour un rejeu, une ligne « Pas du rejeu : N » donne le nombre de pas du fichier, que le contrat des clients ne publie pas.
/// La dernière ligne de la sortie est le chemin du fichier écrit.
/// </summary>
internal static class SessionWriter
{
    public const string Flag = "--write-session";

    public static int Run(string[] args)
    {
        if (args.Length < 2 || args.Length % 2 != 0) return Fail($"Usage : {Flag} véhicule|- spéciale|- [--replay fichier] [--content racine] [--set option=valeur]");
        string? replay = null, root = null;
        List<(string Id, string Value)> options = [];
        if (args[0] != "-") options.Add(("session.vehicle", args[0]));
        if (args[1] != "-") options.Add(("session.stage", args[1]));
        for (int i = 2; i < args.Length; i += 2)
        {
            string value = args[i + 1];
            if (args[i] == "--replay") replay = Path.GetFullPath(value);
            else if (args[i] == "--content") root = value;
            else if (args[i] == "--set" && value.IndexOf('=') is > 0 and int at) options.Add((value[..at], value[(at + 1)..]));
            else return Fail($"Argument inconnu : {args[i]} {value}");
        }

        if (HostPaths.ResolveContentRoot(root) is not { } contentRoot) return Fail("Racine de contenu introuvable.");
        DirectoryHostContent content = new(contentRoot, HostPaths.UserDataDirectory(HostEngine.Godot), HostEngine.Godot);
        OptionCatalog catalog = OptionCatalog.Open(content);
        foreach ((string id, string text) in options)
        {
            OptionDescriptor? descriptor = catalog.Descriptors.FirstOrDefault(d => d.Id == id);
            OptionValue value = descriptor?.Kind == OptionKind.Choice ? OptionValue.Of(text)
                : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? OptionValue.Of(number)
                : OptionValue.Of(text.Equals("true", StringComparison.OrdinalIgnoreCase));
            if (descriptor is null || catalog.Set(id, value).Status is OptionSetStatus.Rejected or OptionSetStatus.ReadOnly)
                Console.WriteLine($"Option refusée : {id}={text}"); // signalée sans arrêter : la requête garde la valeur courante
        }

        SessionRequest request = catalog.BuildRequest();
        if (replay is not null)
        {
            if (!HostReplays.TryPrepare(content, replay, replay, out HostReplayPlayback? playback, out string error) || playback is null) return Fail(error);
            request = request with { ReplayPath = replay, VehicleId = playback.VehicleId, StageId = playback.StageId };
            Console.WriteLine($"Pas du rejeu : {playback.StepCount}");
        }

        string path = Path.Combine(content.UserDataDirectory, SessionRequest.FileName);
        request.Save(path);
        Console.WriteLine(path);
        return 0;
    }

    private static int Fail(string message)
    {
        Console.WriteLine(message);
        return 1;
    }
}
