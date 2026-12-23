using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Cible de la sous-cadence thermique, usure et plats (s) : 250 Hz (contrat C2, décision 3).</summary>
    internal const double TireSubRateSeconds = .004;

    /// <inheritdoc />
    public void SetTireAmbient(float airC, float roadC)
    {
        if (!float.IsFinite(airC) || !float.IsFinite(roadC)) return;
        _tireAirC = Math.Clamp(airC, -30f, 60f);
        _tireRoadC = Math.Clamp(roadC, -30f, 90f);
    }

    /// <inheritdoc />
    public void SetTireSubRatePhase(int gridIndex, int playerHz)
    {
        if (gridIndex < 0 || playerHz <= 0) return;
        _tireGridIndex = gridIndex;
        _tirePlayerHz = playerHz;
        ApplySubRatePhase(_modelState);
    }

    /// <summary>Nombre de ticks de session que contient la sous-cadence : <c>ceil(4 ms × F_joueur)</c> (4 à 1 000 Hz).</summary>
    internal static int SubRatePeriodTicks(int playerHz) => Math.Max(1, (int)Math.Ceiling(playerHz * TireSubRateSeconds - 1e-9));

    /// <summary>Phase de départ : <c>indice de grille mod N</c> ticks déjà accumulés ; le joueur (indice 0) et une voiture sans grille partent à 0.</summary>
    private void ApplySubRatePhase(PhysicsModelState model)
    {
        if (_tirePlayerHz <= 0) return;
        model.SubRatePhase = _tireGridIndex % SubRatePeriodTicks(_tirePlayerHz);
        model.SubRateSeconds = model.SubRatePhase / (double)_tirePlayerHz;
    }

    /// <summary>Plats de pneu de la voiture, pour les essais (poser un plat à une profondeur donnée, lire la chaleur retenue).</summary>
    internal TireFlatSpotState TireFlatSpots => _tireFlatSpot;

    private void ResetTireLayers()
    {
        _tireAirC = _tireRoadC = _tireAirStartC;
        PhysicsModelState model = _modelState;
        for (int wheel = 0; wheel < 4; wheel++) _tireSpatial.ResetMass(wheel, model.TireMassTemperatureC, model.TireRimTemperatureC);
        ApplySubRatePhase(model);
    }

    /// <summary>Accumule les grandeurs d'un pas pour la sous-cadence ; rien n'est intégré ici.</summary>
    private void AccumulateTireLayers(int wheel, float dt, float speed, float rotationRadPerSec, float slipJoules, float hysteresisJoules,
        float waterDepthMeters, float wearDrive, float inwardCamberRad)
    {
        Span<float> acc = TireAccumulator.Of(_modelState.TireAccumulated, wheel);
        acc[TireAccumulator.SlipJoules] += slipJoules;
        acc[TireAccumulator.HysteresisJoules] += hysteresisJoules;
        acc[TireAccumulator.RotationRadians] += rotationRadPerSec * dt;
        acc[TireAccumulator.SpeedTime] += speed * dt;
        acc[TireAccumulator.WaterTime] += waterDepthMeters * dt;
        acc[TireAccumulator.WearDrive] += wearDrive * dt;
        acc[TireAccumulator.CamberTime] += inwardCamberRad * dt;
        acc[TireAccumulator.Time] += dt;
    }

    /// <summary>
    /// Chaleur des plats d'une roue, avant l'intégration des couches : la part de la chaleur de glissement que retient la gomme amincie sort de
    /// l'accumulateur (donc du modèle thermique, sans double compte), et la chaleur que les cases cèdent à la masse de bande y entre en température.
    /// </summary>
    private void StepFlatSpotHeat(int wheel, Span<float> acc, in TireModelSettings settings, in TireThermalSettings thermal, Span<float> mass)
    {
        double dt = acc[TireAccumulator.Time];
        if (!(dt > 0d)) return;
        float speed = MathF.Min((float)(acc[TireAccumulator.SpeedTime] / dt), 70f);
        float spinTo = acc[TireAccumulator.FlatSpotAngle], spinFrom = spinTo + acc[TireAccumulator.FlatSpotSweep];
        float heat = (float)(acc[TireAccumulator.SlipJoules] * TireSpatialState.SlipHeatShare);
        float diverted = _tireFlatSpot.StepHeat(wheel, dt, spinFrom, spinTo, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2), heat,
            thermal.SurfaceHeatCapacityJPerC, thermal.SurfaceToBulkWPerC, thermal.SurfaceAirWPerC + thermal.SurfaceAirWPerCPerMps * speed,
            settings.FlatSpotMaxDepthMm, out float toBulk, out _);
        if (diverted > 0f)
        {
            float kept = 1f - MathF.Min(1f, diverted / MathF.Max(heat, 1e-9f));
            // La répartition par bande de l'empreinte (laneJoules) n'est qu'un rapport : elle reste valable pour la part qui reste.
            acc[TireAccumulator.SlipJoules] *= kept;
        }
        if (toBulk > 0f)
        {
            float bandCapacity = (settings.HeatCapacityJPerC - thermal.SurfaceHeatCapacityJPerC) * (float)TireThermalLayers.MassShare / TireSpatialState.Lanes;
            Span<float> bands = mass.Slice(wheel * TireSpatialState.Lanes, TireSpatialState.Lanes);
            float rise = toBulk / TireSpatialState.Lanes / bandCapacity;
            for (int lane = 0; lane < bands.Length; lane++) bands[lane] += rise;
        }
    }

    /// <summary>Étape 11 : intègre thermique, usure et plats sur le temps accumulé quand il atteint 4 ms, puis vide les accumulateurs.</summary>
    private void StepTireSubRate(float dt)
    {
        PhysicsModelState model = _modelState;
        model.SubRateSeconds += dt;
        if (model.SubRateSeconds < TireSubRateSeconds - 1e-9) return;
        model.SubRateSeconds = 0d;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireModelSettings settings = _specs.GetTireModel(wheel < 2);
            if (settings.Thermal is not { } thermal) continue;
            Span<float> acc = TireAccumulator.Of(model.TireAccumulated, wheel);
            Span<float> laneJoules = model.HasLaneSlipHeating ? model.TireLaneSlipJoules.AsSpan(3 * wheel, 3) : default;
            if (_tireFlatSpot.IsLocalActive(wheel)) StepFlatSpotHeat(wheel, acc, in settings, in thermal, model.TireMassTemperatureC);
            _tireSpatial.IntegrateLayers(wheel, _tireAirC, _tireRoadC, in settings, in thermal, model.TireMassTemperatureC, model.TireRimTemperatureC, acc, laneJoules);
            laneJoules.Clear();
            _tireTempC[wheel] = Math.Clamp(_tireSpatial.MeanTemperature(wheel), _tireAirC - 5f, 180f);
            TireAccumulator.DrainFlatSpot(acc, _tireFlatSpot, wheel, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2), in settings,
                2f * _specs.ContactPatchHalfLengthMeters * settings.WidthMeters);
            acc.Clear();
        }
    }
}
