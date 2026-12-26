using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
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
        TrackRubberState? rubber, TrackWaterState? water, ReplayConditions conditions, IContentStore store, string? liveryId = null,
        CancellationToken? grassZones = null)
    {
        VehicleInfo vehicle = Vehicle(definition, in specs, fuelDensityKgPerLiter, staticSagMeters, in spawn, coordinates, store, liveryId);
        StageInfo stageInfo = Stage(stageId, stage, rubber, water, coordinates);
        StageSceneInfo? scene = StageScene(store, stageId, out StageSceneDescription? description);
        if (grassZones is { } cancel && description is not null) stageInfo = stageInfo with { GrassZones = GrassZones(store, description, cancel) };
        return new(vehicle, stageInfo, Conditions(conditions)) { StageScene = scene };
    }

    /// <summary>
    /// Zones d'herbe du modèle visuel, en tâche de fond (la moitié des cœurs au plus : le client charge sa scène pendant ce temps). Les atlas du cœur sont
    /// publiés tels quels, sans copie. Tâche annulée quand la session se ferme avant la fin (<paramref name="cancel"/>).
    /// </summary>
    internal static Task<GrassZonesInfo> GrassZones(IContentStore store, StageSceneDescription description, CancellationToken cancel) => Task.Run(() =>
    {
        GrassZoneSet set = GrassZoneGrid.Describe(store, description, Math.Max(1, Environment.ProcessorCount / 2), cancel);
        if (set.Zones.Length == 0) return GrassZonesInfo.Empty;
        return new GrassZonesInfo(set.Side, set.Columns, set.Rows, set.Materials,
            [.. set.Zones.Select(z => new GrassZoneInfo(z.CellX, z.CellZ, z.FirstMaterial, z.MaterialCount, z.Low, z.High))], set.ZoneMaterials, set.Ground, set.Edges);
    }, cancel);

    /// <summary>Véhicule du joueur ou d'un adversaire : identité, dynamique, pose de départ, zones de dégâts, section visuelle.</summary>
    public static VehicleInfo Vehicle(VehiclePackageDefinition definition, in VehicleSpecs specs, float fuelDensityKgPerLiter,
        float staticSagMeters, in VehicleSpawn spawn, EngineCoordinates coordinates, IContentStore store, string? liveryId = null)
    {
        VehicleSceneInfo? scene = VehicleScene(store, definition.Id, liveryId);
        return new(definition.Id, definition.DisplayName, Dynamics(definition, in specs, fuelDensityKgPerLiter, staticSagMeters),
            new SpawnInfo(coordinates.Position(spawn.PositionMeters), coordinates.Rotation(spawn.Orientation)),
            DamageZones(specs.Damage), specs.Damage is not null, Visual(definition.Visual) with
            {
                DamageZoneNames = DamageZoneNames(), DashboardDisplay = VehicleConfigurationInfo.Displays(definition).Main,
                LapTimerDisplay = VehicleConfigurationInfo.Displays(definition).LapTimer,
                DashboardLightNodes = DashboardLightNodes(definition),
                DashboardSignals = RacingGame.Physics.Dashboard.DashboardSignal.All,
                LiveryId = scene?.Liveries?.Selected ?? ""
            })
        {
            Scene = scene,
            DriverEyeEngine = scene is null ? default : coordinates.Direction(scene.DriverEyeMeters),
            SteeringPivotEngine = scene is null ? default : coordinates.Direction(scene.SteeringPivotMeters),
        };
    }

    /// <summary>Copie en types de l'hôte de la description du cœur ; absente si le contenu est illisible.</summary>
    internal static VehicleSceneInfo? VehicleScene(IContentStore store, string vehicleId, string? liveryId = null)
    {
        try
        {
            VehicleSceneDescription d = VehicleSceneDescription.Describe(store, vehicleId, liveryId);
            return new VehicleSceneInfo
            {
                TargetDimensionsMeters = d.TargetDimensionsMeters, SteeringWheelGroupPath = d.SteeringWheelGroupPath,
                Nodes = [.. d.Nodes.Select(n => new VehicleNodeInfo(n.Path, n.Placed, n.AxisX, n.AxisY, n.AxisZ, n.Origin))],
                DriverEyeMeters = d.DriverEyeMeters, SteeringPivotMeters = d.SteeringPivotMeters, WheelNodes = [.. d.WheelNodes],
                Groups = [.. d.Groups], VisualModel = d.VisualModel, CabinNodes = [.. d.CabinNodes], ModelScene = d.ModelScene,
                ImportedWheelRadiusMeters = d.ImportedWheelRadiusMeters, ImportedFrontWheelRadiusMeters = d.ImportedFrontWheelRadiusMeters, PaintRoles = d.PaintRoles, FlakeAmount = d.SurfaceSettings.FlakeAmount,
                FlipColor = d.SurfaceSettings.FlipColor, FlipAmount = d.SurfaceSettings.FlipAmount, Clearcoat = d.SurfaceSettings.Clearcoat,
                Keychain = new KeychainSceneInfo(d.Keychain.Enabled, d.Keychain.Model),
                TireDeformation = new TireDeformationSceneInfo(d.TireDeformation.Enabled, d.TireDeformation.TireMeshes),
                Lamps = Lamps(d.Lamps),
                Liveries = d.Liveries is { } l
                    ? new VehicleLiveriesSceneInfo(l.Material, l.Default, l.Selected, [.. l.Items.Select(i => new LiverySceneInfo(i.Id, i.TexturePath))])
                    : null,
            };
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static VehicleLampsInfo? Lamps(VehicleLampsLook? l)
    {
        static LampAnchorInfo[] Anchors(IReadOnlyList<LampAnchor> a) => [.. a.Select(x => new LampAnchorInfo(x.Name, x.PositionMeters))];
        return l is null ? null : new VehicleLampsInfo(
            l.Headlights is { } h ? new HeadlightsInfo(Anchors(h.Anchors), h.Candela, h.InnerConeDeg, h.OuterConeDeg, h.PitchDownDeg, h.ColorK, [.. h.Lens], h.Color) : null,
            l.Tail is { } t ? new TailLampsInfo(Anchors(t.Anchors), [.. t.Lens], t.LuminanceNits, t.BrakeLuminanceNits, t.Color) : null,
            l.Rain is { } r ? new RainLampInfo(Anchors(r.Anchors), [.. r.Lens], r.LuminanceNits) : null,
            l.DashboardNightDim);
    }

    internal static StageSceneInfo? StageScene(IContentStore store, string stageId) => StageScene(store, stageId, out _);

    /// <summary>Aspect seul (<see cref="StageLookPreview"/>), par les mêmes copies que la description complète.</summary>
    internal static StageSceneInfo StageLook(StageSceneDescription d) => new()
    {
        SurfaceFamilies = d.Families.ToDictionary(pair => pair.Key, pair => (int)pair.Value),
        Exposure = d.Look.Exposure, SsaoIntensity = d.Look.SsaoIntensity, ContactShadows = d.Look.ContactShadows, ShadowAtlasHaut = d.Look.ShadowAtlasHaut,
        RenderLooks = RenderLooks(d.Look), Underpasses = Underpasses(d), Look = Look(d.Vocabulary), Roles = Roles(d.Roles), Values = Values(d.Values),
        Grass = new GrassInfo(d.Grass.ChunkMeters, d.Grass.RadiusMeters, d.Grass.MarginMeters, d.Grass.ShadowMeters, d.Grass.PointsPerSide, d.Grass.BladesPerTuft,
            d.Grass.Step, d.Grass.MinUpNormal, d.Grass.MaxRoadEdgeMeters, d.Grass.CoverBelowMeters, d.Grass.CoverAboveMeters, d.Grass.CoverMarginMeters, []),
        Plants = [], Trackside = [], Ribbons = [], ReplacedMaterials = [],
    };

    private static Dictionary<string, RenderLookInfo> RenderLooks(StageLookSettings look) =>
        look.RenderByEngine.ToDictionary(p => p.Key, p => new RenderLookInfo(p.Value.ExposureEv, p.Value.SkyLuminance, p.Value.ToneSlope, p.Value.ToneToe,
            p.Value.Contrast, p.Value.ShadowContrast, p.Value.Vignette, p.Value.Saturation, p.Value.Warmth, p.Value.SunIntensity, p.Value.AmbientIntensity,
            p.Value.FogDensity, p.Value.Glow));

    private static UnderpassInfo[] Underpasses(StageSceneDescription d) => [.. d.Underpasses.Select(u => new UnderpassInfo(u.Station, u.CenterMeters,
        u.Forward, u.LengthMeters, u.WidthMeters, u.CeilingMeters, u.SkewMeters, u.Ambient))];

    private static StageSceneInfo? StageScene(IContentStore store, string stageId, out StageSceneDescription? description)
    {
        description = null;
        try
        {
            StageSceneDescription d = StageSceneDescription.Describe(store, stageId);
            description = d;
            return new StageSceneInfo
            {
                SurfaceFamilies = d.Families.ToDictionary(pair => pair.Key, pair => (int)pair.Value),
                Exposure = d.Look.Exposure, SsaoIntensity = d.Look.SsaoIntensity, ContactShadows = d.Look.ContactShadows,
                ShadowAtlasHaut = d.Look.ShadowAtlasHaut,
                RenderLooks = RenderLooks(d.Look),
                Underpasses = Underpasses(d),
                Grass = new GrassInfo(d.Grass.ChunkMeters, d.Grass.RadiusMeters, d.Grass.MarginMeters, d.Grass.ShadowMeters,
                    d.Grass.PointsPerSide, d.Grass.BladesPerTuft, d.Grass.Step, d.Grass.MinUpNormal, d.Grass.MaxRoadEdgeMeters,
                    d.Grass.CoverBelowMeters, d.Grass.CoverAboveMeters, d.Grass.CoverMarginMeters, d.Grass.CoverProbes())
                {
                    DensityByDistance = d.Grass.DensityTable(SceneConstants.GrassDensitySamples),
                    PointOrder = GrassPointOrder(d.Grass.PointsPerSide),
                    ZoneVariants = GrassZoneVariants(SceneConstants.GrassZoneVariantSide),
                },
                Plants = [.. d.Plants.Select(p => new PlantInfo(p.Species, p.Variant, p.PositionMeters, p.YawRad, p.Scale))],
                Trackside = [.. d.Trackside.Select(t => new TracksideInfo(t.Asset, t.PositionMeters, t.YawRad, t.Scale, t.Cell)
                {
                    SourceFile = t.SourceFile, SourceIndex = t.SourceIndex,
                    ScaleXyz = t.ScaleXyz, Tint = t.Tint,
                })],
                Ribbons = [.. d.Ribbons.Select(r => new RibbonInfo((int)r.Kind, r.PointsMeters, r.WidthMeters, r.Opacity) { Road = r.Road, RowsMeters = r.RowsMeters, Tone = r.Tone })],
                ReplacedMaterials = [.. d.ReplacedMaterials],
                Birds = new BirdSceneInfo([.. d.Birds.Select(b => new BirdSpeciesInfo(b.Id, b.Model, b.Rig.ShoulderHalfWidthMeters, b.Rig.ShoulderHeightMeters,
                    b.Rig.HalfSpanMeters, b.Rig.NeckForwardMeters, b.Rig.NeckHeightMeters, b.Rig.HeadPitchDownDeg))]),
                SoilMaterials = [.. d.MaterialClasses.Soil], GrassMaterials = [.. d.MaterialClasses.Grass], FoliageMaterials = [.. d.MaterialClasses.Foliage],
                MultilayerMaterials = [.. d.MaterialClasses.Multilayer.Select(m => new MultilayerMaterialInfo(m.Name, m.EntryJson))],
                RoadMaterials = [.. d.MaterialClasses.Road.Select(m => new RoadMaterialInfo(m.Name, m.Kind))],
                SpeciesFoliage = d.SpeciesFoliage,
                SpeciesLooks = d.SpeciesLooks.ToDictionary(p => p.Key, p => new SpeciesLookInfo(p.Value.Normal, p.Value.FixedCardNormals, p.Value.AlphaMipScale, p.Value.BloomTexture, p.Value.BloomColor)),
                VisualModel = d.VisualModel,
                TracksideModels = d.TracksideModels.ToDictionary(p => p.Key, p => new TracksideModelInfo(p.Value.File, p.Value.Lod0EndMeters, p.Value.Lod1EndMeters, p.Value.Behavior is null ? TracksideBehaviorKind.None : Enum.Parse<TracksideBehaviorKind>(p.Value.Behavior))),
                Look = Look(d.Vocabulary), Roles = Roles(d.Roles), Values = Values(d.Values),
                NightLights = new NightLightsInfo(
                    [.. d.NightLights.Lights.Select(n => new NightLightInfo(n.Group, n.Kind, n.PositionMeters, n.Direction, n.Candela, n.OuterConeDeg, n.ColorK, n.RangeMeters, n.CastsShadows, n.Color))],
                    [.. d.NightLights.Fixtures.Select(n => new NightFixtureInfo(n.Group, n.PositionMeters, n.SizeXMeters, n.SizeYMeters, n.LuminanceNits, n.ColorK, n.Color))],
                    [.. d.NightLights.EmissiveMaterials.Select(n => new NightEmissiveInfo(n.Match, n.LuminanceNits, n.ColorK, n.LitFraction, n.Assets, n.Color))]),
                WallGround = d.WallGround is { } w ? new WallGroundInfo(w.OriginX, w.OriginZ, WallGroundGrid.CellMeters, w.Width, w.Height, WallGroundGrid.UnknownMeters, w.AltitudesMeters) : null,
            };
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            description = null;
            return null;
        }
    }

    // Ordre fixe et mélangé des points d'un pavé : tout préfixe couvre le pavé uniformément.
    private static int[] GrassPointOrder(int side)
    {
        int[] order = [.. Enumerable.Range(0, side * side)];
        new Random(5).Shuffle(order);
        return order;
    }

    // Variantes des zones d'herbe (côté² entrées, indice z * côté + x) : quart de tour, lacet et décalage de tirage, stables (ScatterHash, sels 5 à 7).
    internal static GrassZoneVariant[] GrassZoneVariants(int side)
    {
        GrassZoneVariant[] variants = new GrassZoneVariant[side * side];
        for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
                variants[z * side + x] = new GrassZoneVariant(Math.Min(3, (int)(ScatterHash.Unit(x, z, 5) * 4f)),
                    ScatterHash.Unit(x, z, 6) * MathF.Tau, ScatterHash.Unit(x, z, 7));
        return variants;
    }

    // Les noms d'énumération de la lecture sont ceux du contrat.
    private static StageLook Look(StageVocabulary v) => new()
    {
        Materials = [.. v.Materials.Select(m => new MaterialOverride
        {
            Match = m.Match, AlphaMode = m.AlphaMode is { } a ? Enum.Parse<GltfAlphaMode>(a) : null, AlphaCutoff = m.AlphaCutoff,
            RoughnessFactor = m.RoughnessFactor, SpecularFactor = m.SpecularFactor, DoubleSided = m.DoubleSided,
            Shadows = m.Shadows is { } s ? Enum.Parse<ShadowMode>(s) : null, Anisotropic = m.Anisotropic, ColorFactor = m.ColorFactor,
        })],
        Layers = [.. v.Layers.Select(l => new SurfaceLayer
        {
            Kind = Enum.Parse<SurfaceLayerKind>(l.Kind), Match = l.Match, MinQuality = Enum.Parse<HostRenderQuality>(l.MinQuality),
            Strength = l.Strength, Tint = l.Tint, Cells = l.Cells, AlbedoMax = l.AlbedoMax, JointSpacing = l.JointSpacing, Top = l.Top,
            Wear = l.Wear, Tile = l.Tile, Relief = l.Relief, Pebble = l.Pebble, TintScale = l.TintScale, Color = l.Color is { } c ? Matrix(c) : null, Roughness = l.Roughness,
        })],
        Ground = v.Ground is { } g ? new GroundLook((GroundStyle)g.Style, g.Tint, g.MaxLuma, g.Backlight) : null,
        Vegetation = v.AlphaCutoffFloor is not null || v.Grass is not null || v.Foliage is not null
            ? new VegetationLook(v.AlphaCutoffFloor, v.Grass is { } grass ? Matrix(grass) : null, v.Foliage is { } foliage ? Matrix(foliage) : null) : null,
        Water = [.. v.Water.Select(w => new WaterSurface { Kind = Enum.Parse<WaterKind>(w.Kind), Match = w.Match })],
        Nodes = [.. v.Nodes.Select(n => new NodeBehavior
        {
            Kind = Enum.Parse<NodeBehaviorKind>(n.Kind), Nodes = n.Nodes, Amplitude = n.Amplitude, Frequency = n.Frequency,
        })],
        Emitters = [.. v.Emitters.Select(j => new Emitter(EmitterKind.WaterJet, j.At, j.Height, j.Lean))],
        Lights = [.. v.Lights.Select(l => new PunctualLight(LightKind.Point, l.Position, l.Color, l.Range, l.Energy, l.CastsShadows))],
    };

    private static ColorMatrix Matrix(RacingGame.Frontend.Scene.ColorMatrix m) => new(m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22);

    private static StageRolesInfo Roles(StageRoles r) => new()
    {
        Road = [.. r.Road], SoilLook = [.. r.SoilLook], HiddenNodes = [.. r.HiddenNodes],
    };

    private static StageValuesInfo Values(StageValues v) => new()
    {
        Multilayer = [.. v.Multilayer.Select(t => new MaterialTuningInfo(t.Material, t.Values))],
        VegetationHigh = v.VegetationHigh is { } h ? new VegetationHighInfo(h.LodMeters, h.ShadowLod) : null,
    };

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

    /// <summary>Nœuds des voyants, dans l'ordre publié par <c>DashScreen.Lights</c> ; refus au-delà de la capacité de la vue.</summary>
    private static IReadOnlyList<string> DashboardLightNodes(VehiclePackageDefinition definition)
    {
        if (Presentation.DashboardLightsConversion.From(definition.DashboardLights) is not { } configuration) return [];
        IReadOnlyList<string> nodes = new Presentation.DashboardLightsEngine(configuration).Nodes;
        if (nodes.Count > DashLeds.MaxLights)
            throw new InvalidDataException($"{definition.Id} : {nodes.Count} voyants (au plus {DashLeds.MaxLights}).");
        return nodes;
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
