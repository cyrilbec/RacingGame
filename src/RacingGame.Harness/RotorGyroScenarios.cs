using RacingGame.Physics;
using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>Moment cinétique des rotors portés par la caisse : roues (précession) et vilebrequin (réaction et précession).</summary>
public static class RotorGyroScenarios
{
    private const float Dt = 1f / 400f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_angularVelocity")]
    private static extern ref Vector3 Spin(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_chassis")]
    private static extern ref SprungChassis Chassis(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_engineRpm")]
    private static extern ref float Engine(PowertrainModel powertrain);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_powertrain")]
    private static extern ref PowertrainModel Powertrain(VehicleSimulator simulator);

    private static VehicleSimulator Airborne(VehicleSpecs specs)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        car.Reset(AeroScenarios.Spawn(specs, height: 30f));
        return car;
    }

    /// <summary>Lacet imposé, roues lancées : Δ(moment de roulis) = Σ I_roue·ω_roue·Ω, sur la caisse et dans le couple de pivot avant.</summary>
    public static void WheelPrecession(VehicleSpecs specs)
    {
        const float wheelSpeed = 80f, yawRate = 1.5f;
        float wheelInertia = specs.WheelInertiaKgM2 ?? 1.2f;
        VehicleSimulator spinning = Airborne(specs), still = Airborne(specs);
        Spin(spinning) = Spin(still) = new Vector3(0f, 0f, yawRate);
        Array.Fill(Wheels(spinning), wheelSpeed);
        spinning.Step(Dt);
        still.Step(Dt);
        float expectedMoment = 4f * wheelInertia * wheelSpeed * yawRate;
        float inertia = Chassis(spinning).Inertia.Diagonal.X;
        float measured = (Spin(spinning).X - Spin(still).X) / Dt * inertia;
        Require(measured > 0f && MathF.Abs(measured - expectedMoment) < .15f * expectedMoment,
            $"moment de roulis gyroscopique des roues : {measured:F2} N·m (attendu {expectedMoment:F2} = 4·I·ω·Ω)");
        float pivot = MathF.Abs(spinning.ReadTelemetry().FrontLeft.SteeringPivotMomentNm - still.ReadTelemetry().FrontLeft.SteeringPivotMomentNm);
        Require(pivot > 1e-3f && pivot < wheelInertia * wheelSpeed * yawRate * 1.01f,
            $"moment gyroscopique au pivot de direction : {pivot:F4} N·m (borne {wheelInertia * wheelSpeed * yawRate:F2})");
    }

    /// <summary>Régime imposé au point mort, premier pas (suspension encore au repos) : la caisse reçoit −I_e·α_e autour de l'axe du vilebrequin.</summary>
    public static void EngineReaction(VehicleSpecs specs)
    {
        VehicleSimulator car = Airborne(specs);
        Engine(Powertrain(car)) = 6000f;
        float rpm = Powertrain(car).EngineRpm, spin = Spin(car).X;
        car.Step(Dt);
        float engineInertia = specs.EngineDynamics?.InertiaKgM2 ?? .42f;
        float speedChange = (Powertrain(car).EngineRpm - rpm) / PowertrainModel.RpmPerRadPerSecond;
        Require(MathF.Abs(speedChange) > 1f, $"le moteur doit changer de régime (variation {speedChange:F2} rad/s)");
        // Au point mort rien ne relie le vilebrequin aux roues : le moment cinétique perdu par le moteur passe à la caisse (axe X, sens opposé).
        float expected = engineInertia * speedChange;
        float measured = (Spin(car).X - spin) * Chassis(car).Inertia.Diagonal.X;
        Require(MathF.Abs(measured - expected) < .06f * MathF.Abs(expected),
            $"variation du moment cinétique de la caisse : {measured:F4} kg·m²/s (attendu {expected:F4} = I_e·Δω_e)");
    }

    /// <summary>0 octet alloué par pas avec roues et moteur en rotation, caisse en lacet.</summary>
    public static void NoAllocation(VehicleSpecs specs)
    {
        VehicleSimulator car = Airborne(specs);
        Array.Fill(Wheels(car), 60f);
        DriverInputs inputs = new() { Throttle = .6f, SteeringWheelAngleRad = .3f };
        for (int i = 0; i < 2000; i++) car.Step(Dt, inputs);
        long bytes = 0;
        for (int window = 0; window < 10; window++)
        {
            long compiled = System.Runtime.JitInfo.GetCompiledMethodCount(currentThread: false);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) car.Step(Dt, inputs);
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (bytes == 0) return;
            for (int i = 0; i < 50; i++) car.Step(Dt, inputs);
            Require(System.Runtime.JitInfo.GetCompiledMethodCount(currentThread: false) != compiled, $"{bytes} octet(s) alloués sur 1 000 pas");
        }
        Require(false, $"{bytes} octet(s) alloués sur 1 000 pas");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
