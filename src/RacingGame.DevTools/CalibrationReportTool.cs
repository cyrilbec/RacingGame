using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>Mode <c>--calibration-report</c> : une ligne par bande, total, code de retour 1 en <c>--strict</c> s'il reste une bande bloquante hors cible.</summary>
internal static class CalibrationReportTool
{
    public static int Run(string packagesDirectory, string? vehicle, bool strict, string? outPath)
    {
        if (vehicle is not null && !CalibrationTargets.VehiclesWithTargets().Contains(vehicle, StringComparer.Ordinal))
        {
            Console.Error.WriteLine($"Aucun fichier de cibles pour « {vehicle} » (dossier targets/ de src/RacingGame.Physics.Headless).");
            return 2;
        }
        CalibrationReport.Result result = CalibrationReport.MeasureAll(vehicle, packagesDirectory);
        Console.WriteLine(CalibrationReport.Header);
        foreach (CalibrationReport.Row row in result.Rows) Console.WriteLine(CalibrationReport.Line(row));
        if (result.NotMeasured.Count > 0) Console.Error.WriteLine($"Bandes sans mesure (hors rapport) : {result.NotMeasured.Count}.");
        Console.WriteLine(CalibrationReport.Summary(result));
        if (outPath is not null) CalibrationReport.WriteTsv(outPath, result);
        return strict && result.OutsideBlocking > 0 ? 1 : 0;
    }
}
