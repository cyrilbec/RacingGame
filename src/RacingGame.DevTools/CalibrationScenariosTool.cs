using System.Globalization;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;

namespace RacingGame.DevTools;

/// <summary>Rapports <c>--calibrate</c> (CAL_BALANCE, CAL_TRAIL, CAL_TRAIL_CLOSED, CAL_TRAIL_VARIANTS) ; les mesures restent dans <see cref="CalibrationScenarios"/>.</summary>
internal static class CalibrationScenariosTool
{
    public static void Report(string name, VehicleSpecs specs)
    {
        CalibrationScenarios.Bench b = CalibrationScenarios.Measure(specs);
        CultureInfo c = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(c, $"CAL  {name} : masse roulante {b.TotalMassKg:F0} kg, hauteurs au repos AV/AR {b.FrontRideHeight * 1000:F0}/{b.RearRideHeight * 1000:F0} mm"));
        foreach (var a in b.Aero)
            Console.WriteLine(string.Create(c, $"CAL  aéro {a.Kph:F0} km/h : SCx {a.SCx:F2} m², SCz {a.SCz:F2} m², balance AV {a.FrontBalance:P1}, hauteurs {a.FrontHeight * 1000:F0}/{a.RearHeight * 1000:F0} mm"));
        Console.WriteLine(string.Create(c, $"CAL  accélération : 0-100 {b.To100:F2} s, 0-200 {b.To200:F2} s, 100-200 {b.From100To200:F2} s, passages {string.Join("/", b.ShiftKph.Select(v => v.ToString("F0", c)))} km/h, vmax {b.VmaxKph:F1} km/h"));
        Console.WriteLine(string.Create(c, $"CAL  roue libre : SCx équivalent {b.CoastSCx:F2} m², résistance au roulement {b.CoastCrr:F4}"));
        Console.WriteLine(string.Create(c, $"CAL  freinage : 200-0 {b.Brake200Meters:F1} m (pédale {b.Brake200Level:P0}), 200-0 pédale 100 % {b.Brake200FullMeters:F1} m, 250-0 {b.Brake250Meters:F1} m"));
        Console.WriteLine(string.Create(c, $"CAL  cercles : R40 {b.Circle40G:F2} g à {b.Circle40Kph:F0} km/h, R160 {b.Circle160G:F2} g à {b.Circle160Kph:F0} km/h"));
    }

    public static void ReportBalance(VehicleSpecs specs)
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        foreach ((float radius, float[] kph) in new[] { (80f, new[] { 100f, 120f, 130f }), (160f, new[] { 150f, 170f, 185f, 195f }), (300f, new[] { 190f, 210f, 225f, 240f }) })
            foreach (float k in kph)
            {
                var r = CalibrationScenarios.SteadyCorner(specs, radius, k / 3.6f);
                Console.WriteLine(string.Create(c, $"BAL  R{radius:F0} {k:F0} km/h : {(r.Held ? "tenu" : "SORTIE")}, {r.LateralG:F2} g, dérive AV {r.FrontSlipDeg:F1}° AR {r.RearSlipDeg:F1}° (pic AR {r.PeakRearSlipDeg:F1}°)"));
            }
    }

    public static void ReportTrailBrake(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        CultureInfo c = CultureInfo.InvariantCulture;
        VehicleSpecs noRear = specs; noRear.RearBrakeTorqueNm = 1f;
        VehicleSpecs noDiff = specs; noDiff.RearDifferential = specs.RearDifferential with { DecelerationLockPercent = 0f, PreloadNm = 0f };
        if (Environment.GetEnvironmentVariable("CAL_TRAIL_CLOSED") == "1")
        {
            foreach (float g in new[] { 1.1f, 1.3f })
                foreach (float b in new[] { .3f, .5f })
                {
                    string Row(float k) { var r = CalibrationScenarios.TrailBrake(specs, g, b, yawDamping: k); return string.Create(c, $"{r.RearSlipDeg,5:F1}°"); }
                    Console.WriteLine(string.Create(c, $"CLOSED  {g:F2} g frein {b:F1} : amortissement 0 {Row(0f)} | 0,06 {Row(.06f)} | 0,2 {Row(.2f)} | 0,4 {Row(.4f)}"));
                }
            return;
        }
        if (Environment.GetEnvironmentVariable("CAL_TRAIL_VARIANTS") == "1")
        {
            VehicleSpecs lowCg = specs; lowCg.CenterOfMassHeightMeters = .40f;
            VehicleSpecs softRear = specs; softRear.RearSuspension = specs.GetSuspension(false) with { AntiRollRateNPerMeter = 6000f };
            VehicleSpecs stiffFront = specs; stiffFront.FrontSuspension = specs.GetSuspension(true) with { AntiRollRateNPerMeter = 28000f };
            VehicleSpecs lowAbs = specs; lowAbs.Abs = specs.Abs!.Value with { TargetSlipRatio = .07f };
            foreach (float g in new[] { 1.1f, 1.3f, 1.45f })
            {
                string Row(VehicleSpecs v) { var r = CalibrationScenarios.TrailBrake(v, g, .3f); return string.Create(c, $"{r.RearSlipDeg,5:F1}°"); }
                Console.WriteLine(string.Create(c, $"VAR  {g:F2} g frein 0.3 : base {Row(specs)} | CG 0,40 {Row(lowCg)} | ARB AR 6000 {Row(softRear)} | ARB AV 28000 {Row(stiffFront)} | ABS 7 % {Row(lowAbs)}"));
            }
            return;
        }
        foreach (float g in new[] { 1.1f, 1.3f })
            foreach (float b in new[] { 0f, .3f, .6f })
            {
                var basis = CalibrationScenarios.TrailBrake(specs, g, b);
                var neutral = CalibrationScenarios.TrailBrake(specs, g, b, neutral: true);
                var rearOff = CalibrationScenarios.TrailBrake(noRear, g, b);
                var diffOff = CalibrationScenarios.TrailBrake(noDiff, g, b);
                Console.WriteLine(string.Create(c, $"TRAIL  {basis.LateralG:F2} g, frein {b:F1} : dérive AR max {basis.RearSlipDeg:F1}° (lacet x{basis.YawRatio:F2}) | " +
                    $"point mort {neutral.RearSlipDeg:F1}° | sans frein AR {rearOff.RearSlipDeg:F1}° | sans blocage diff {diffOff.RearSlipDeg:F1}°"));
            }
    }
}
