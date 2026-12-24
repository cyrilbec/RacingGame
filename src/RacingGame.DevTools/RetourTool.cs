using System.Globalization;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary><c>--retour &lt;dossier&gt; [--avant &lt;s&gt;]</c> : rejoue un signalement du jeu et écrit sa télémétrie (<see cref="RetourReplay"/>).</summary>
internal static class RetourTool
{
    public const string Flag = "--retour";
    public const string Usage = "         RacingGame.DevTools --retour <dossier d'un signalement> [--avant secondes]";

    public static int Run(string[] args)
    {
        double before = RetourReplay.DefaultSecondsBefore;
        bool valid = args.Length is 2 or 4 && args[0] == Flag && !string.IsNullOrWhiteSpace(args[1])
            && (args.Length == 2 || args[2] == "--avant"
                && double.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out before) && double.IsFinite(before) && before >= 0d);
        if (!valid)
        {
            Console.Error.WriteLine("Usage : " + Usage.TrimStart());
            return 2;
        }
        return RetourReplay.Run(args[1], before, Console.Out);
    }
}
