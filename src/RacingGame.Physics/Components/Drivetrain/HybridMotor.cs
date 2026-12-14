namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Electric motor and storage (plan 112, contrat hybride): pure functions shared with the powertrain.</summary>
internal static class HybridMotor
{
    /// <summary>Largest motor torque at <paramref name="omega"/> rad/s: torque limit and power limit.</summary>
    public static double TorqueLimit(double maxTorqueNm, double powerKw, double omega) =>
        Math.Min(maxTorqueNm, 1000d * powerKw / Math.Max(omega, 1d));

    /// <summary>One step at <paramref name="rpm"/>: motor torque (positive when deploying) and change of the stored energy.</summary>
    public static (double TorqueNm, double DeltaEnergyJ) Step(double tMaxNm, double deployKw, double regenKw, double capacityJ,
        double etaDeploy, double etaRegen, double rpm, double load, double regen, bool deploy, double energyJ, double dt) =>
        StepAt(tMaxNm, deployKw, regenKw, capacityJ, etaDeploy, etaRegen, rpm * (2d * Math.PI) / 60d, load, regen, deploy, energyJ, dt);

    /// <summary><see cref="Step"/> from the angular speed (rad/s). The energy bounds prorate the torque.</summary>
    public static (double TorqueNm, double DeltaEnergyJ) StepAt(double tMaxNm, double deployKw, double regenKw, double capacityJ,
        double etaDeploy, double etaRegen, double omega, double load, double regen, bool deploy, double energyJ, double dt)
    {
        double torque, deltaEnergy;
        if (deploy && energyJ > 0d)
        {
            torque = TorqueLimit(tMaxNm, deployKw, omega) * load;
            deltaEnergy = -torque * omega * dt / etaDeploy;
            if (energyJ + deltaEnergy < 0d)
            {
                torque *= energyJ / -deltaEnergy;
                deltaEnergy = -energyJ;
            }
        }
        else
        {
            torque = -TorqueLimit(tMaxNm, regenKw, omega) * regen;
            deltaEnergy = etaRegen * -torque * omega * dt;
            if (energyJ + deltaEnergy > capacityJ)
            {
                double room = Math.Max(0d, capacityJ - energyJ);
                torque *= deltaEnergy > 0d ? room / deltaEnergy : 0d;
                deltaEnergy = room;
            }
        }
        return (torque, deltaEnergy);
    }
}
