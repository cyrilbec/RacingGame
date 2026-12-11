using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Prompt 06 : variante GT3 R du mode nouveau (<c>variants/2024_porsche_992_gt3_r.physicsmodel.json</c>, posée sur le manifeste par
/// <see cref="PhysicsModelVariant"/> ou, ici, par <see cref="Manifest"/>). Le cas vérifie que le bloc se charge, que les raideurs dérivées
/// (<c>C_α</c>, <c>C_κ</c>, <c>σ</c> à la charge nominale) restent dans les plages publiées de la littérature (Pacejka, <i>Tire and Vehicle
/// Dynamics</i> : raideur de dérive de 20 à 50 par radian et par unité de charge pour un pneu de compétition, longueur de relaxation de
/// 0,2 à 0,6 m), et que la voiture se comporte comme l'historique à 40 % près en virage établi, avec un miroir gauche/droite et sans
/// allocation. Les plages sont des estimations de la littérature, pas la mesure courante.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private const double NominalLoadN = 4500, WheelRadiusM = .3475;

    internal static string VariantText(string vehicleId)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "variants", vehicleId + ".physicsmodel.json");
        if (!File.Exists(file)) throw new InvalidOperationException($"P6 : variante absente ({file}).");
        return File.ReadAllText(file);
    }

    private static void P6Variante(string porscheManifest)
    {
        List<string> failures = [];
        VehiclePackageDefinition package = Load(Manifest(porscheManifest, VariantText(Porsche)));
        PhysicsModelSpecs? model = package.Physics.PhysicsModel;
        if (model is null || model.Revision != 1) throw new InvalidOperationException("P6 : bloc de la variante non chargé.");
        foreach ((string axle, PhysicsModelAxleSpecs a) in new[] { ("avant", model.Front), ("arrière", model.Rear) })
        {
            double rho = NominalLoadN / a.RadialStiffnessNPerM, half = TangentDynamics.ContactHalfLength(WheelRadiusM, rho);
            double ca = TangentDynamics.SlipStiffness(a.BrushStiffnessLateralNPerM2, half), ck = TangentDynamics.SlipStiffness(a.BrushStiffnessLongitudinalNPerM2, half);
            double sigmaY = TangentDynamics.RelaxationLength(ca, a.CarcassLateralStiffnessNPerM), sigmaX = TangentDynamics.RelaxationLength(ck, a.CarcassLongitudinalStiffnessNPerM);
            Console.WriteLine($"~ P6 {axle} : a = {half * 1e3:F1} mm, C_α/Fz = {ca / NominalLoadN:F1} /rad, C_κ/Fz = {ck / NominalLoadN:F1}, σ_y = {sigmaY:F3} m, σ_x = {sigmaX:F3} m");
            if (ca / NominalLoadN is < 25 or > 50) failures.Add($"P6 {axle} : C_α/Fz {ca / NominalLoadN:F1} hors de 25 à 50 /rad");
            if (ck / NominalLoadN is < 20 or > 40) failures.Add($"P6 {axle} : C_κ/Fz {ck / NominalLoadN:F1} hors de 20 à 40");
            if (sigmaY is < .2 or > .6 || sigmaX is < .2 or > .6) failures.Add($"P6 {axle} : σ {sigmaY:F3} / {sigmaX:F3} m hors de 0,2 à 0,6");
        }
        VehicleSpecs hist = SpecsOf(porscheManifest, false), modern = Load(Manifest(porscheManifest, VariantText(Porsche))).Physics.ToVehicleSpecs();
        foreach (int hz in RatesHz)
        {
            TurnResult oldLeft = Turn(hist, hz, 1), left = Turn(modern, hz, 1), right = Turn(modern, hz, -1);
            Console.WriteLine($"~ P6 {hz} Hz : Fy {left.LateralForce:F0} N (historique {oldLeft.LateralForce:F0}), couple colonne {left.ColumnTorque:F2} N·m (historique {oldLeft.ColumnTorque:F2})");
            Near(failures, $"P6 {hz} Hz : effort latéral contre l'historique (N)", left.LateralForce, oldLeft.LateralForce, .40);
            Near(failures, $"P6 {hz} Hz : miroir de l'effort latéral (N)", -right.LateralForce, left.LateralForce, .15);
            if (Math.Sign(left.ColumnTorque) != Math.Sign(oldLeft.ColumnTorque)) failures.Add($"P6 {hz} Hz : couple colonne de signe différent de l'historique");
            if (left.Bytes != 0 || right.Bytes != 0) failures.Add($"P6 {hz} Hz : {left.Bytes} / {right.Bytes} octets alloués après échauffement");
        }
        Verify("P6", failures);
    }
}
