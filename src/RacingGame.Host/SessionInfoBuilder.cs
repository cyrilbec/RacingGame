using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Track;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>Fabrique <see cref="SessionInfo"/> à partir du manifeste, des spécifications résolues et de la session composée.</summary>
internal static class SessionInfoBuilder
{
    public static SessionInfo Build(VehiclePackageDefinition definition, in VehicleSpecs specs, float fuelDensityKgPerLiter,
        float staticSagMeters, in VehicleSpawn spawn, EngineCoordinates coordinates, string stageId, StageSetup stage,
        TrackRubberState? rubber, TrackWaterState? water, ReplayConditions conditions) =>
        new(Vehicle(definition, in specs, fuelDensityKgPerLiter, staticSagMeters, in spawn, coordinates),
            Stage(stageId, stage, rubber, water, coordinates), Conditions(conditions));

    /// <summary>Véhicule du joueur ou d'un adversaire : identité, dynamique, pose de départ, zones de dégâts, section visuelle.</summary>
    public static VehicleInfo Vehicle(VehiclePackageDefinition definition, in VehicleSpecs specs, float fuelDensityKgPerLiter,
        float staticSagMeters, in VehicleSpawn spawn, EngineCoordinates coordinates) =>
        new(definition.Id, definition.DisplayName, Dynamics(definition, in specs, fuelDensityKgPerLiter, staticSagMeters),
            new SpawnInfo(coordinates.Position(spawn.PositionMeters), coordinates.Rotation(spawn.Orientation)),
            DamageZones(specs.Damage), specs.Damage is not null, Visual(definition.Visual) with
            {
                DamageZoneNames = DamageZoneNames(), DashboardDisplay = VehicleConfigurationInfo.Display(definition.DashboardDisplay),
                LapTimerDisplay = VehicleConfigurationInfo.Display(definition.LapTimerDisplay)
            });

    private static StageInfo Stage(string id, StageSetup stage, TrackRubberState? rubber, TrackWaterState? water, EngineCoordinates coordinates)
    {
        StageCourse course = stage.Course;
        RoadAlignment road = course.Road;
        var triangles = stage.Terrain.Triangles;
        Task<OverlayMeshInfo> mesh = Task.Run(() =>
        {
            RubberOverlayMesh data = RubberOverlayGeometry.Build(triangles, road);
            return new OverlayMeshInfo([.. data.Positions.Select(coordinates.Position)], [.. data.Normals.Select(coordinates.Direction)], data.Uvs, data.Indices);
        });
        return new StageInfo(id, road.Length, course.StartStation, course.FinishStation, course.CheckpointStations.ToArray(), mesh,
            rubber is { } r ? new RubberGridInfo(r.Grid.StationCells, r.Grid.LateralCells, r.Grid.HalfWidthMeters) : null,
            water is { } w ? new WaterGridInfo(w.Layout.StationCells, w.Layout.LateralCells, w.Layout.HalfWidthMeters, w.Settings.WetnessReferenceMeters) : null,
            station =>
            {
                RoadFrame frame = road.At(station);
                return new RoadFrameInfo(coordinates.Position(frame.Center), coordinates.Direction(new Vector3(frame.Forward.X, frame.Forward.Y, 0f)));
            },
            rubber is { } rg ? TextureInfo(rg.Grid.StationCells, rg.Grid.LateralCells, HostTextureFormat.Rgb8) : null,
            water is { } wl ? TextureInfo(wl.Layout.StationCells, wl.Layout.LateralCells, HostTextureFormat.R8) : null);
    }

    private static RubberTextureInfo TextureInfo(int stationCells, int lateralCells, HostTextureFormat format)
    {
        (int width, int height) = RubberOverlayGeometry.FoldedSize(stationCells, lateralCells);
        return new RubberTextureInfo(width, height, format);
    }

    private static ConditionsInfo Conditions(ReplayConditions conditions) =>
        new([.. conditions.Weather.Keys.Select(k => new WeatherKeyInfo(k.TimeSeconds, k.Intensity, k.CloudCover01, k.AirTemperatureC))],
            conditions.Weather.TimeScale, conditions.TireCompound);

    private static VehicleDynamicsInfo Dynamics(VehiclePackageDefinition definition, in VehicleSpecs specs, float fuelDensity, float sag) => new()
    {
        WheelRadiusMeters = specs.WheelRadiusMeters,
        FrontWheelRadiusMeters = specs.FrontWheelRadiusMeters,
        WheelbaseMeters = specs.WheelbaseMeters,
        FrontAxleOffsetMeters = specs.FrontAxleOffsetMeters,
        RearAxleOffsetMeters = specs.RearAxleOffsetMeters,
        FrontTrackMeters = specs.FrontTrackMeters,
        RearTrackMeters = specs.RearTrackMeters,
        CenterOfMassHeightMeters = specs.CenterOfMassHeightMeters,
        CenterOfMassLateralOffsetMeters = specs.CenterOfMassLateralOffsetMeters,
        CenterOfMassFromAxleMidpointMeters = specs.CenterOfMassFromAxleMidpointMeters,
        SuspensionTravelFrontMeters = specs.GetSuspension(true).TravelMeters,
        SuspensionTravelRearMeters = specs.GetSuspension(false).TravelMeters,
        StaticSagMeters = sag,
        SteeringRatio = specs.SteeringRatio,
        MaxRoadWheelAngleRad = specs.EffectiveMaximumRoadWheelAngleRadians,
        EngineIdleRpm = specs.EngineIdleRpm,
        EngineRedlineRpm = specs.EngineRedlineRpm,
        WaterAlarmC = specs.EngineThermal?.WaterAlarmC ?? EngineThermalSpecs.DefaultWaterAlarmC,
        OilAlarmC = specs.EngineThermal?.OilAlarmC ?? EngineThermalSpecs.DefaultOilAlarmC,
        FuelCapacityKg = specs.FuelCapacityKg,
        FuelDensityKgPerLiter = fuelDensity,
        PitLimitKph = specs.PitLimiter?.SpeedLimitKph ?? PitLimiterSpecs.DefaultSpeedLimitKph,
        EngineMapNames = [.. specs.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []],
        ForwardGearCount = definition.Physics.Gearbox.ForwardRatios.Count,
    };

    internal static float[] DamageZones(DamageSpecs? damage)
    {
        float[] zones = new float[DamageZoneValues.Length];
        for (int z = 0; z < zones.Length; z++) zones[z] = damage?.Zone((DamageZone)z).MaxCrushMeters ?? 0.4f;
        return zones;
    }

    private static string[] DamageZoneNames()
    {
        string[] names = new string[DamageZoneValues.Length];
        for (int z = 0; z < names.Length; z++) names[z] = DamageSpecs.ZoneName((DamageZone)z);
        return names;
    }

    private static VehicleVisualInfo Visual(VehicleVisualConfiguration visual) => new()
    {
        Model = visual.Scene,
        ImportedWheelRadiusMeters = visual.ImportedWheelRadiusMeters,
        ImportedFrontWheelRadiusMeters = visual.ResolveImportedFrontWheelRadiusMeters(),
        Nodes = visual.Nodes is { } n ? new VisualNodesInfo(n.Harness, n.WindowNet, n.CenterMirror, n.Windshield, n.SideMirrors, n.RearCameraScreen, n.Cabin) : null,
        CenterMirror = new CenterMirrorInfo(visual.CenterMirrorIsCamera, visual.CenterMirrorYawDegrees, visual.CenterMirrorPitchDegrees),
        Keychain = visual.KeychainEnabled ? Keychain(visual.Keychain!) : null,
        TireDeformation = visual.TireDeformation is { Enabled: true, TireMeshes: { } meshes } tires
            ? new TireDeformationInfo([meshes[0], meshes[1], meshes[2], meshes[3]], tires.RadialGain, tires.LateralGain, tires.LongitudinalGain,
                tires.BulgeFactor, tires.InfluenceAngleDegrees, tires.MaxDeflectionFraction, tires.SmoothingSeconds)
            : null,
        RainLight = visual.RainLight is { } rain
            ? new RainLightInfo(rain.Node, rain.Mode == VehicleRainLightConfiguration.ModeBlink, rain.FrequencyHz) : null,
        CabinLighting = visual.CabinLighting is { Enabled: true } cabin ? Cabin(cabin) : null,
        Wipers = VehicleConfigurationInfo.Wipers(visual.Wipers),
        HoodCamera = visual.ResolveHoodCamera() is { } hood ? HoodCamera(hood) : null,
    };

    private static HoodCameraInfo HoodCamera(VehicleHoodCameraConfiguration hood) => new(hood.PitchDownDegrees, hood.FovDegrees,
        hood.Mount is { } m ? new HoodMountInfo(m.PitchHz, m.RollHz, m.HeaveHz, m.Damping, m.ArmMeters, m.MaxAngleDegrees, m.MaxHeaveMeters) : null);

    private static KeychainInfo Keychain(VehicleKeychainConfiguration keychain)
    {
        var s = keychain.ToSettings();
        return new KeychainInfo(keychain.Model!, s.LengthMeters, s.MassKg, s.DampingNsPerM, s.StringRestitution, s.TwistPeriodSeconds,
            s.TwistDampingRatio, s.ContactStiffnessNPerM, s.ContactDampingNsPerM);
    }

    private static CabinLightingInfo Cabin(VehicleCabinLightingConfiguration cabin)
    {
        (float r, float g, float b) = cabin.AmbientRgb();
        return new CabinLightingInfo([.. cabin.Center], [.. cabin.Size], r, g, b, cabin.AmbientEnergy, cabin.ReflectionIntensity);
    }
}
