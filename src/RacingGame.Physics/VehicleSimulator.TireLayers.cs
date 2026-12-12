using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Cible de la sous-cadence thermique, usure et plats (s) : 250 Hz (contrat C2, décision 3).</summary>
    internal const double TireSubRateSeconds = .004;

    /// <inheritdoc />
    public void SetTireAmbient(float airC, float roadC)
    {
        if (_modelState is null || !float.IsFinite(airC) || !float.IsFinite(roadC)) return;
        _tireAirC = Math.Clamp(airC, -30f, 60f);
        _tireRoadC = Math.Clamp(roadC, -30f, 90f);
    }

    private void ResetTireLayers()
    {
        _tireAirC = _tireRoadC = _tireAirStartC;
        if (_modelState is not { } model) return;
        for (int wheel = 0; wheel < 4; wheel++) _tireSpatial.ResetMass(wheel, model.TireMassTemperatureC);
    }

    /// <summary>Accumule les grandeurs d'un pas pour la sous-cadence ; rien n'est intégré ici.</summary>
    private void AccumulateTireLayers(int wheel, float dt, float speed, float rotationRadPerSec, float slipJoules, float hysteresisJoules,
        float waterDepthMeters, float wearDrive, float inwardCamberRad)
    {
        Span<float> acc = TireAccumulator.Of(_modelState!.TireAccumulated, wheel);
        acc[TireAccumulator.SlipJoules] += slipJoules;
        acc[TireAccumulator.HysteresisJoules] += hysteresisJoules;
        acc[TireAccumulator.RotationRadians] += rotationRadPerSec * dt;
        acc[TireAccumulator.SpeedTime] += speed * dt;
        acc[TireAccumulator.WaterTime] += waterDepthMeters * dt;
        acc[TireAccumulator.WearDrive] += wearDrive * dt;
        acc[TireAccumulator.CamberTime] += inwardCamberRad * dt;
        acc[TireAccumulator.Time] += dt;
    }

    /// <summary>Étape 11 : intègre thermique, usure et plats sur le temps accumulé quand il atteint 4 ms, puis vide les accumulateurs.</summary>
    private void StepTireSubRate(float dt)
    {
        if (_modelState is not { } model) return;
        model.SubRateSeconds += dt;
        if (model.SubRateSeconds < TireSubRateSeconds - 1e-9) return;
        model.SubRateSeconds = 0d;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireModelSettings settings = _specs.GetTireModel(wheel < 2);
            if (settings.Thermal is not { } thermal) continue;
            Span<float> acc = TireAccumulator.Of(model.TireAccumulated, wheel);
            _tireSpatial.IntegrateLayers(wheel, _tireAirC, _tireRoadC, in settings, in thermal, model.TireMassTemperatureC, acc);
            _tireTempC[wheel] = Math.Clamp(_tireSpatial.MeanTemperature(wheel), _tireAirC - 5f, 180f);
            TireAccumulator.DrainFlatSpot(acc, _tireFlatSpot, wheel, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2), in settings,
                2f * _specs.ContactPatchHalfLengthMeters * settings.WidthMeters);
            acc.Clear();
        }
    }
}
