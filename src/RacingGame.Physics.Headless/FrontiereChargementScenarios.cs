using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence du chargement véhicule (plan 22, prompt 04) : chaque nombre de <see cref="VehicleInfo"/> égale la valeur que le client
/// lisait dans <see cref="VehicleSpecs"/> (égalité exacte), la pose de départ est convertie par le préréglage Godot, et quelques valeurs
/// de la voiture par défaut sont figées en constantes.
/// </summary>
internal static class FrontiereChargementScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "imola_2024";

    // Références relevées sur la Porsche 992 GT3 R au prompt 04, puis figées.
    private const float RefWheelbaseMeters = 2.507f;
    private const float RefWheelRadiusMeters = 0.3475f;
    private const float RefFuelCapacityKg = 86f;
    private const int RefForwardGears = 6;

    public static void Verify()
    {
        string userData = Path.Combine(Path.GetTempPath(), "rg-frontiere-chargement-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userData);
        try { Run(userData); }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Run(string userData)
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        EngineCoordinates godot = new(EngineAxes.Godot);
        using GameHost host = GameHost.Create(new HostOptions
        {
            Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
            VehicleId = VehicleId,
            StageId = StageId,
            WindowHandle = 0,
        });
        Require(Throws(() => _ = host.Info), "Info avant Compose : exception attendue");
        host.Compose();
        SessionInfo info = host.Info;
        Require(ReferenceEquals(info, host.Info), "Info : lue une fois, même instance ensuite");

        VehicleSpecs s = host.Specs;
        VehicleInfo v = info.Vehicle;
        VehicleDynamicsInfo d = v.Dynamics;
        Require(v.Id == host.Definition.Id && v.DisplayName == host.Definition.DisplayName, "identité du véhicule");
        Same(d.WheelRadiusMeters, s.WheelRadiusMeters, "WheelRadiusMeters");
        Same(d.FrontWheelRadiusMeters, s.FrontWheelRadiusMeters, "FrontWheelRadiusMeters");
        Same(d.WheelbaseMeters, s.WheelbaseMeters, "WheelbaseMeters");
        Same(d.FrontAxleOffsetMeters, s.FrontAxleOffsetMeters, "FrontAxleOffsetMeters");
        Same(d.RearAxleOffsetMeters, s.RearAxleOffsetMeters, "RearAxleOffsetMeters");
        Same(d.FrontTrackMeters, s.FrontTrackMeters, "FrontTrackMeters");
        Same(d.RearTrackMeters, s.RearTrackMeters, "RearTrackMeters");
        Same(d.CenterOfMassHeightMeters, s.CenterOfMassHeightMeters, "CenterOfMassHeightMeters");
        Same(d.CenterOfMassLateralOffsetMeters, s.CenterOfMassLateralOffsetMeters, "CenterOfMassLateralOffsetMeters");
        Require(d.CenterOfMassFromAxleMidpointMeters == s.CenterOfMassFromAxleMidpointMeters, "CenterOfMassFromAxleMidpointMeters");
        Same(d.SuspensionTravelFrontMeters, s.GetSuspension(true).TravelMeters, "SuspensionTravelFrontMeters");
        Same(d.SuspensionTravelRearMeters, s.GetSuspension(false).TravelMeters, "SuspensionTravelRearMeters");
        Same(d.StaticSagMeters, host.StaticSagMeters, "StaticSagMeters");
        Same(d.SteeringRatio, s.SteeringRatio, "SteeringRatio");
        Same(d.MaxRoadWheelAngleRad, s.EffectiveMaximumRoadWheelAngleRadians, "MaxRoadWheelAngleRad");
        Same(d.EngineIdleRpm, s.EngineIdleRpm, "EngineIdleRpm");
        Same(d.EngineRedlineRpm, s.EngineRedlineRpm, "EngineRedlineRpm");
        Same(d.WaterAlarmC, s.EngineThermal?.WaterAlarmC ?? EngineThermalSpecs.DefaultWaterAlarmC, "WaterAlarmC");
        Same(d.OilAlarmC, s.EngineThermal?.OilAlarmC ?? EngineThermalSpecs.DefaultOilAlarmC, "OilAlarmC");
        Same(d.FuelCapacityKg, s.FuelCapacityKg, "FuelCapacityKg");
        Same(d.FuelDensityKgPerLiter, host.FuelDensityKgPerLiter, "FuelDensityKgPerLiter");
        Same(d.PitLimitKph, s.PitLimiter?.SpeedLimitKph ?? PitLimiterSpecs.DefaultSpeedLimitKph, "PitLimitKph");
        string[] maps = [.. s.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []];
        Require(d.EngineMapNames.SequenceEqual(maps), "EngineMapNames");
        Require(d.ForwardGearCount == host.ForwardGears, "ForwardGearCount");

        // Zones de dégâts : écrasement maximal de la section, 0,4 m par défaut sans section.
        Require(v.DamageZones.Count == DamageZoneValues.Length, "nombre de zones de dégâts");
        Require(v.HasDamageSpecs == (s.Damage is not null), "HasDamageSpecs");
        for (int z = 0; z < v.DamageZones.Count; z++)
            Same(v.DamageZones[z], s.Damage?.Zone((DamageZone)z).MaxCrushMeters ?? 0.4f, $"DamageZones[{z}]");

        // Pose de départ : convertie par le préréglage Godot.
        VehicleSpawn spawn = host.Spawn;
        Require(v.Spawn.Position == godot.Position(spawn.PositionMeters), "Spawn.Position");
        Require(v.Spawn.Rotation == godot.Rotation(spawn.Orientation), "Spawn.Rotation");

        // Section visuelle.
        VehicleVisualConfiguration visual = host.Definition.Visual;
        Require(v.Visual.Model == visual.Scene, "Visual.Model");
        Same(v.Visual.ImportedWheelRadiusMeters, visual.ImportedWheelRadiusMeters, "ImportedWheelRadiusMeters");
        Same(v.Visual.ImportedFrontWheelRadiusMeters, visual.ResolveImportedFrontWheelRadiusMeters(), "ImportedFrontWheelRadiusMeters");
        Require(v.Visual.CenterMirror.IsCamera == visual.CenterMirrorIsCamera && v.Visual.CenterMirror.YawDegrees == visual.CenterMirrorYawDegrees
            && v.Visual.CenterMirror.PitchDegrees == visual.CenterMirrorPitchDegrees, "CenterMirror");
        Require((v.Visual.Nodes is null) == (visual.Nodes is null) && v.Visual.Nodes?.CenterMirror == visual.Nodes?.CenterMirror
            && v.Visual.Nodes?.Windshield == visual.Nodes?.Windshield && v.Visual.Nodes?.Harness == visual.Nodes?.Harness
            && v.Visual.Nodes?.WindowNet == visual.Nodes?.WindowNet && v.Visual.Nodes?.RearCameraScreen == visual.Nodes?.RearCameraScreen
            && (v.Visual.Nodes?.SideMirrors ?? []).SequenceEqual(visual.Nodes?.SideMirrors ?? [])
            && (v.Visual.Nodes?.Cabin ?? []).SequenceEqual(visual.Nodes?.Cabin ?? []), "Visual.Nodes");
        Require((v.Visual.Keychain is not null) == visual.KeychainEnabled, "Keychain activé");
        if (v.Visual.Keychain is { } k)
        {
            var settings = visual.Keychain!.ToSettings();
            Require(k.Model == visual.Keychain.Model && k.LengthMeters == settings.LengthMeters && k.MassKg == settings.MassKg
                && k.DampingNsPerM == settings.DampingNsPerM && k.StringRestitution == settings.StringRestitution
                && k.TwistPeriodSeconds == settings.TwistPeriodSeconds && k.TwistDampingRatio == settings.TwistDampingRatio
                && k.ContactStiffnessNPerM == settings.ContactStiffnessNPerM && k.ContactDampingNsPerM == settings.ContactDampingNsPerM, "Keychain");
        }
        bool tires = visual.TireDeformation is { Enabled: true, TireMeshes: not null };
        Require((v.Visual.TireDeformation is not null) == tires, "TireDeformation activée");
        if (v.Visual.TireDeformation is { } t)
        {
            VehicleTireDeformationConfiguration c = visual.TireDeformation!;
            for (int w = 0; w < 4; w++) Require(t.TireMeshes[w] == c.TireMeshes![w], $"TireMeshes[{w}]");
            Require(t.RadialGain == c.RadialGain && t.LateralGain == c.LateralGain && t.LongitudinalGain == c.LongitudinalGain
                && t.BulgeFactor == c.BulgeFactor && t.InfluenceAngleDegrees == c.InfluenceAngleDegrees
                && t.MaxDeflectionFraction == c.MaxDeflectionFraction && t.SmoothingSeconds == c.SmoothingSeconds, "TireDeformation");
        }
        Require((v.Visual.RainLight is not null) == (visual.RainLight is not null), "RainLight");
        if (v.Visual.RainLight is { } rain)
            Require(rain.Node == visual.RainLight!.Node && rain.FrequencyHz == visual.RainLight.FrequencyHz
                && rain.Blink == (visual.RainLight.Mode == VehicleRainLightConfiguration.ModeBlink), "RainLight valeurs");
        bool cabin = visual.CabinLighting is { Enabled: true };
        Require((v.Visual.CabinLighting is not null) == cabin, "CabinLighting activée");
        if (v.Visual.CabinLighting is { } cl)
        {
            VehicleCabinLightingConfiguration c = visual.CabinLighting!;
            (float r, float g, float b) = c.AmbientRgb();
            Require(cl.Center.SequenceEqual(c.Center) && cl.Size.SequenceEqual(c.Size) && cl.AmbientR == r && cl.AmbientG == g && cl.AmbientB == b
                && cl.AmbientEnergy == c.AmbientEnergy && cl.ReflectionIntensity == c.ReflectionIntensity, "CabinLighting valeurs");
        }

        // Constantes figées de la voiture par défaut.
        Same(d.WheelbaseMeters, RefWheelbaseMeters, "référence WheelbaseMeters");
        Same(d.WheelRadiusMeters, RefWheelRadiusMeters, "référence WheelRadiusMeters");
        Same(d.FuelCapacityKg, RefFuelCapacityKg, "référence FuelCapacityKg");
        Require(d.ForwardGearCount == RefForwardGears, $"référence ForwardGearCount : {d.ForwardGearCount}");
    }

    private static bool Throws(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return true; }
        return false;
    }

    private static void Same(float actual, float expected, string name) =>
        Require(BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(expected), $"{name} : {actual:R} au lieu de {expected:R}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
