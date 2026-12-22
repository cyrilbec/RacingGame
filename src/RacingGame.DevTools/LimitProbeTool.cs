using System.Globalization;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Race.Server;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.DevTools;

/// <summary><c>--limit-probe [--vehicle id] [--slip s] [--bias p]</c> : affiche l'enveloppe combinée mesurée (<see cref="LimitEnvelopeProbe"/>).</summary>
internal static class LimitProbeTool
{
    public const string Flag = "--limit-probe";

    public static int Run(string[] args)
    {
        string content = Path.Combine(Directory.GetCurrentDirectory(), "content");
        string id = AiPaceLabTool.Option(args, "--vehicle") ?? "porsche_992_gt3_cup";
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(Path.Combine(content, "vehicles", id, "vehicle.json")).Physics.ToVehicleSpecs();
        LimitEnvelope e = LimitEnvelopeProbe.Measure(specs, AiPaceLabTool.Float(args, "--slip", .08f), AiPaceLabTool.Float(args, "--bias", 0f));
        LimitEnvelopeData d = e.Data;
        int nl = LimitEnvelope.Levels.Length, na = LimitEnvelope.LateralStations;
        Console.WriteLine(FormattableString.Invariant($"{id} vmax {d.MaxSpeedMps * 3.6f:F0} km/h ; colonnes = part de l'effort longitudinal ; a_y max (g)"));
        Console.WriteLine("v m/s  frein  gaz  | " + string.Join(" ", LimitEnvelope.Levels.Select(l => l.ToString("+0.00;-0.00", CultureInfo.InvariantCulture))));
        for (int i = 0; i < d.SpeedsMps.Length; i++)
            Console.WriteLine(FormattableString.Invariant($"{d.SpeedsMps[i],5:F0} {d.BrakeMps2[i],6:F1} {d.DriveMps2[i],5:F1} | ") +
                string.Join(" ", Enumerable.Range(0, nl).Select(l => (d.LateralMps2[i * nl + l] / 9.80665f).ToString("0.00 ", CultureInfo.InvariantCulture))));
        if (args.Contains("--angles"))
            for (int i = 0; i < d.SpeedsMps.Length; i++)
                foreach (int l in new[] { 1, 3, 6, 8 })
                    Console.WriteLine(FormattableString.Invariant($"{d.SpeedsMps[i]:F0} {LimitEnvelope.Levels[l]:F2} pédale {d.Pedal[i * nl + l]:F2} ; δ sup. ") +
                        string.Join(" ", Enumerable.Range(0, na).Select(a => (d.SteerRad[(i * nl + l) * na + a] * 57.3f).ToString("0.0", CultureInfo.InvariantCulture))) + " ; β " +
                        string.Join(" ", Enumerable.Range(0, na).Select(a => (d.SideslipRad[(i * nl + l) * na + a] * 57.3f).ToString("0.0", CultureInfo.InvariantCulture))));
        return 0;
    }
}
