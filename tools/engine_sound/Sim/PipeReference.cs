using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Voitures décrites pour <see cref="PipeEngine"/> (dossier <c>presets</c>), et leur traduction pour la vue et les instruments.</summary>
public static class PipeReference
{
    public const string Suffix = " (site)";

    private static string Folder(Project project) => Path.Combine(project.Root, "tools", "engine_sound", "presets");

    public static IEnumerable<string> List(Project project) => Directory.Exists(Folder(project))
        ? Directory.GetFiles(Folder(project), "*.json").Select(f => Path.GetFileNameWithoutExtension(f) + Suffix).Order() : [];

    public static bool Is(string id) => id.EndsWith(Suffix, StringComparison.Ordinal);

    public static PipeEngineSpec Load(Project project, string id) =>
        PipeEngineSpec.Parse(File.ReadAllText(Path.Combine(Folder(project), id[..^Suffix.Length] + ".json")));

    /// <summary>Architecture et suralimentation, pour dessiner le moteur ; les cylindres sont numérotés banc par banc.</summary>
    public static EnginePreset Preset(PipeEngineSpec p)
    {
        int[] number = new int[p.Firing.Length];
        int next = 0;
        for (int bank = 0; bank < 2; bank++)
            for (int i = 0; i < p.Firing.Length; i++)
                if (p.Firing[i].Bank == bank) number[i] = ++next;
        int[] banks = new int[number.Length];
        for (int i = 0; i < number.Length; i++) banks[number[i] - 1] = p.Firing[i].Bank;
        double cycle = 720 / p.CycleDeg;
        EngineSynthSpec shape = new()
        {
            FiringOrder = number, BankOfCylinder = banks, BankAngleDeg = p.Banks == 2 && p.Firing.Length == 6 ? 180 : 90,
            FiringIntervals = p.Firing.Select((f, i) => ((i + 1 < p.Firing.Length ? p.Firing[i + 1].Angle : p.CycleDeg) - f.Angle) * cycle).ToArray(),
            HeaderMeters = p.HeaderMeters, CollectorMeters = p.CollectorMeters, ChamberMeters = p.ChamberMeters, TailpipeMeters = p.TailMeters, Muffler = p.Muffler,
            BoostBar = p.Induction == PipeInduction.None ? 0 : p.Boost,
            Induction = p.Induction switch { PipeInduction.Turbo => InductionKind.Turbo, PipeInduction.Supercharger => InductionKind.Supercharger, _ => InductionKind.None },
            ExhaustValve = p.Valve switch { PipeValve.Closed => ExhaustValveMode.Closed, PipeValve.Auto => ExhaustValveMode.Rpm, _ => ExhaustValveMode.Open }
        };
        return new EnginePreset { Name = p.Name, Spec = shape, IdleRpm = p.IdleRpm, RedlineRpm = p.RedlineRpm };
    }

    /// <summary>Boîte, régimes et courbe de couple du modèle, pour les graphiques.</summary>
    public static DrivetrainData Data(PipeEngineSpec p)
    {
        (double, double)[] torque = Enumerable.Range(0, 24).Select(i =>
        {
            double share = .1 + .9 * i / 23;
            return (share * p.RedlineRpm, p.PeakTorqueNm * (.5 + .5 * Math.Sin(Math.PI * (share - .1) / .9)));
        }).ToArray();
        return new DrivetrainData
        {
            Torque = torque, Ratios = p.Gears, FinalDrive = p.FinalDrive, IdleRpm = p.IdleRpm, RedlineRpm = p.RedlineRpm, CurveRedlineRpm = p.RedlineRpm, CutRpm = p.RedlineRpm,
            Inertia = p.InertiaKgM2, MassKg = p.MassKg, WheelRadius = p.WheelRadius, LaunchRpm = p.LaunchRpm
        };
    }
}
