using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Harness;

/// <summary>
/// Mesure du cas « monte diagonaux » (MO1, plan 109 prompt 09) par le code de production. Aucune des quatre voitures ne livre de monte
/// diagonale : le montage analytique part du bloc de pneu d'une voiture du mode nouveau (la GT3 R), pris tel quel pour le radial, et en
/// dérive le diagonal avec les rapports imposés par la référence (<see cref="ParcAnalytique.MO1"/> : raideur latérale de carcasse × 0,6) puis
/// une poussée de carrossage plus forte. Les raideurs de brosse, de carcasse, l'empreinte et la relaxation passent par
/// <see cref="TangentDynamics"/>, la même fonction que l'étape 4 du solveur.
/// </summary>
public static class ParcMontes
{
    private const double Ratio = .6, Speed = 30d, SlipSpeed = .05, Dt = 1e-4, Fz = 3100d, Mu = 1.6;

    public static void MO1(string packagesDirectory)
    {
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json")).Physics.ToVehicleSpecs();
        PhysicsModelAxleSpecs radialAxle = specs.PhysicsModel!.Front;
        double radius = specs.WheelRadius(true), compression = Fz / specs.FrontUnsprungWheel!.Value.TireRateNPerMeter;
        double halfLength = TangentDynamics.ContactHalfLength(radius, compression);
        CarcassStiffness radial = Stiffness(radialAxle.CarcassLateralStiffnessNPerM, radialAxle, halfLength);
        CarcassStiffness diagonal = Stiffness(radialAxle.CarcassLateralStiffnessNPerM * Ratio, radialAxle, halfLength);

        // Longueur de relaxation σ = C_α / c_y du code de production, puis son retard mesuré à 63 % d'un échelon de dérive.
        double sigmaRadial = TangentDynamics.RelaxationLength(radial.Cy, radial.CarcassY), sigmaDiagonal = TangentDynamics.RelaxationLength(diagonal.Cy, diagonal.CarcassY);
        double delayRadial = Delay(radial), delayDiagonal = Delay(diagonal);
        Console.WriteLine($"  MO1 : σ radial {sigmaRadial:F3} m, diagonal {sigmaDiagonal:F3} m ; retard à 63 % radial {delayRadial * 1e3:F2} ms, diagonal {delayDiagonal * 1e3:F2} ms");
        PhysiqueAnalytique.Ecarts e = new("MO1 (code de production)");
        e.Near("σ diagonal / σ radial", sigmaDiagonal / sigmaRadial, 1d / Ratio, 1e-9);
        e.Near("retard diagonal / retard radial", delayDiagonal / delayRadial, 1d / Ratio, 1e-2);

        // Poussée de carrossage : la monte diagonale (valeur de montage 1,3 fois celle du radial) donne plus de force latérale au même carrossage.
        const double thrustRadial = 2.5, thrustDiagonal = 1.3 * thrustRadial, camber = .03;
        double radialThrust = Math.Abs(TangentDynamics.CamberThrust(thrustRadial, camber, Fz, true)), diagonalThrust = Math.Abs(TangentDynamics.CamberThrust(thrustDiagonal, camber, Fz, true));
        Console.WriteLine($"  MO1 : poussée de carrossage {camber} rad : radial {radialThrust:F1} N, diagonal {diagonalThrust:F1} N");
        e.Is("poussée de carrossage diagonale plus forte", diagonalThrust > radialThrust);
        e.Near("poussée diagonale / radiale", diagonalThrust / radialThrust, 1.3, 1e-9);
        e.Verify();
    }

    private static CarcassStiffness Stiffness(double carcassLateral, PhysicsModelAxleSpecs axle, double halfLength) =>
        new(TangentDynamics.SlipStiffness(axle.BrushStiffnessLongitudinalNPerM2, halfLength), TangentDynamics.SlipStiffness(axle.BrushStiffnessLateralNPerM2, halfLength),
            axle.CarcassLongitudinalStiffnessNPerM, carcassLateral, 0d, 0d);

    /// <summary>Temps pour que la déflexion latérale atteigne 63,2 % de sa valeur établie après un échelon de vitesse de dérive.</summary>
    private static double Delay(in CarcassStiffness stiffness)
    {
        CarcassState state = default;
        double steady = TangentDynamics.RelaxationLength(stiffness.Cy, stiffness.CarcassY) * SlipSpeed / (Speed + TangentDynamics.DefaultVn);
        for (int n = 1; n <= 40000; n++)
        {
            TangentDynamics.Step(ref state, in stiffness, 0d, SlipSpeed, Speed, Fz, Mu, Mu, 1d, TangentDynamics.DefaultVn, Dt, out _);
            if (state.Ey >= (1d - Math.Exp(-1d)) * steady) return n * Dt;
        }
        return double.NaN;
    }
}
