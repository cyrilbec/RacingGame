using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Brakes;

/// <summary>Brake disc friction and thermal balance (plan 112, contrat freins). Pure functions, no allocation per call on the simulator path.</summary>
internal static class BrakeThermal
{
    private const double StefanBoltzmann = 5.670e-8;
    private const double KelvinOffset = 273.15;
    private const double MinTemperatureC = -40d;

    /// <summary>dT/dt (K/s): (Q·f − h·A·(T_d − T_a) − ε·σ·A·(T_d⁴ − T_a⁴)) / (m·c), h = h0 + k·V^0.8.</summary>
    public static double DiscDerivative(double massKg, double specificHeat, double areaM2, double h0, double k, double emissivity,
        double speedMps, double discC, double ambientC, double heatWatts, double heatFraction)
    {
        double h = h0 + k * Math.Pow(Math.Max(0d, speedMps), .8);
        double convection = h * areaM2 * (discC - ambientC);
        double radiation = emissivity * StefanBoltzmann * areaM2 *
            (Math.Pow(discC + KelvinOffset, 4) - Math.Pow(ambientC + KelvinOffset, 4));
        return (heatWatts * heatFraction - convection - radiation) / (massKg * specificHeat);
    }

    /// <summary>Explicit Euler step of the disc temperature, clamped to [-40, maxTempC].</summary>
    public static double StepTemperature(double discC, double ambientC, double heatWatts, double speedMps, double dt,
        double massKg, double specificHeat, double areaM2, double h0, double k, double emissivity, double heatFraction, double maxTempC) =>
        Math.Clamp(discC + DiscDerivative(massKg, specificHeat, areaM2, h0, k, emissivity, speedMps, discC, ambientC, heatWatts, heatFraction) * dt,
            MinTemperatureC, maxTempC);

    /// <summary>μ(T_d)/μ_nom: linear interpolation of the curve, constant outside it.</summary>
    public static float FrictionFactor(BrakeFrictionPoint[] curve, float nominalFriction, float discC)
    {
        float mu;
        if (discC <= curve[0].TemperatureC) mu = curve[0].Coefficient;
        else if (discC >= curve[^1].TemperatureC) mu = curve[^1].Coefficient;
        else
        {
            int i = 1;
            while (curve[i].TemperatureC < discC) i++;
            BrakeFrictionPoint a = curve[i - 1], b = curve[i];
            mu = a.Coefficient + (b.Coefficient - a.Coefficient) * (discC - a.TemperatureC) / (b.TemperatureC - a.TemperatureC);
        }
        return mu / nominalFriction;
    }

    /// <summary>Brake torque = T_max · μ(T_d)/μ_nom · pedal, with the curve as [°C, μ] pairs.</summary>
    public static double FrictionTorque(double maxTorqueNm, double[][] curve, double nominalFriction, double discC, double pedal) =>
        maxTorqueNm * FrictionFactor([.. curve.Select(p => new BrakeFrictionPoint((float)p[0], (float)p[1]))], (float)nominalFriction, (float)discC) * pedal;
}
