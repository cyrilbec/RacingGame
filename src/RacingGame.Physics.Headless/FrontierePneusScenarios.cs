using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence des pneus (plan 22, prompt 07) : sur 600 images pilotées (gaz, braquage sinusoïdal, freinage appuyé), chaque grandeur
/// de <see cref="TyresView"/> égale <see cref="VehiclePresentation"/> : les six <c>Vector4</c>, les 96 cellules, le masque de présence, les
/// émissions cumulées et l'aéro active ; la forme de chaque pneu égale la sortie de <see cref="TireDeformationVisualizer"/> et de
/// <see cref="TireHudProfile"/> sur les mêmes entrées (une roue sans géométrie reste au repos, géométrie générique).
/// </summary>
internal static class FrontierePneusScenarios
{
    private const int Frames = 600, SubSteps = 16;
    private const float SimStep = 1f / 1000f, FrameDelta = SubSteps * SimStep;
    // Valeurs relevées sur le code d'avant migration (Porsche 992 GT3 R) puis figées.
    private const float ReferenceMaxRadialMm = 26.53f;
    private const int ReferenceShapeFrames = 1800;
    private static readonly TireDeformationVisualSettings Settings = new(1.5f, 1.5f, 1.5f, 0.3f, 0.6f, 0.5f, 0.05f);
    private static readonly TireVisualGeometry Measured = new(0.33f, 0.22f, 0.15f);

    public static void Verify(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        TyresPublisher publisher = new(Settings);
        TireDeformationVisualizer reference = new(Settings);
        for (int wheel = 0; wheel < 3; wheel++) publisher.SetGeometry(wheel, Measured.OuterRadius, Measured.RimRadius, Measured.HalfWidth);
        FrameView view = default;
        float maxRadial = 0f, maxSmoke = 0f, maxTemperature = 0f;
        int shapeFrames = 0, presenceAll = 0;
        for (int frame = 0; frame < Frames; frame++)
        {
            bool braking = frame is >= 300 and < 380;
            DriverInputs inputs = new()
            {
                RequestedGear = frame < 200 ? 1 : 2, Throttle = braking ? 0f : 1f, Brake = braking ? 1f : 0f, Cockpit = new CockpitSelection { AbsLevel = 0, TcLevel = 0 },
                SteeringWheelAngleRad = 1.2f * MathF.Sin(frame * 0.03f)
            };
            VehicleFrame published = default;
            for (int i = 0; i < SubSteps; i++) published = sim.Step(SimStep, in inputs);
            VehiclePresentation p = published.Presentation;
            FrameViewBuilder.Fill(in published, default, frame, 1, frame * FrameDelta, in camera, coordinates, ref view,
                new FrameInputs(WheelRadiusMeters: specs.WheelRadiusMeters, Tires: publisher, DeltaSeconds: FrameDelta));
            ref readonly TyresView t = ref view.Tyres;

            RequireVector(t.TemperatureC, p.TireTemperatureC, 0, t.Presence, frame, "températures");
            RequireVector(t.PressureBar, p.TirePressureBar, 1, t.Presence, frame, "pressions");
            RequireVector(t.Wear01, p.TireWear01, 2, t.Presence, frame, "usures");
            RequireVector(t.BrakeDiscTemperatureC, p.BrakeDiscTemperatureC, 3, t.Presence, frame, "disques");
            RequireVector(t.FlatSpotDepthMm, p.TireFlatSpotDepthMm, 5, t.Presence, frame, "méplats");
            Require(((t.Presence >> 4) & 1) == (p.HasTireSpatialCells ? 1 : 0), $"image {frame} : bit des cellules");
            if (p.HasTireSpatialCells)
            {
                for (int i = 0; i < 96; i++) Require(t.Cells[i] == p.TireCells[i], $"image {frame} : cellule {i}");
                Require(p.TireOptimalTemperatureC is { } window && t.OptimalTemperatureC == window, $"image {frame} : fenêtre optimale");
            }
            Require(((t.Presence >> 6) & 1) == 1 && ((t.Presence >> 7) & 1) == (p.TireEmissions.HasValue ? 1 : 0), $"image {frame} : bits des formes et des émissions");
            Require(t.AeroCount == p.ActiveAero.Count && t.AeroOpenings == p.ActiveAero.Openings, $"image {frame} : aéro active");
            presenceAll |= t.Presence;
            maxTemperature = MathF.Max(maxTemperature, t.TemperatureC.X);

            for (int wheel = 0; wheel < 4; wheel++)
            {
                TireShapeParameters shape = default;
                TireVisualGeometry geometry = TireHudProfile.DefaultGeometry;
                if (wheel < 3)
                {
                    TireDeformation? deformation = p.TireDeformations is { } set ? set[wheel] : null;
                    geometry = Measured;
                    shape = reference.Update(wheel, deformation, geometry, FrameDelta);
                }
                RequireShape(in t.Shapes[wheel], in shape, in geometry, frame, wheel);
                if (shape.Enabled) shapeFrames++;
                maxRadial = MathF.Max(maxRadial, shape.Radial);
            }

            if (p.TireEmissions is { } emissions)
            {
                for (int wheel = 0; wheel < 4; wheel++)
                {
                    TireEmission e = wheel switch { 0 => emissions.FrontLeft, 1 => emissions.FrontRight, 2 => emissions.RearLeft, _ => emissions.RearRight };
                    ref readonly TireEmissionView v = ref t.Emissions[wheel];
                    Require(v.RubberSmokeKg == e.RubberSmokeKg && v.SteamKg == e.SteamKg && v.WaterSprayKg == e.WaterSprayKg
                        && v.SoilDustKg == e.SoilDustKg && v.SoilDebrisKg == e.SoilDebrisKg, $"image {frame}, roue {wheel} : masses cumulées");
                    Require(v.EjectionVelocity == coordinates.Direction(e.EjectionVelocityMps) && v.Surface == (int)e.Surface, $"image {frame}, roue {wheel} : éjection et surface");
                    maxSmoke = MathF.Max(maxSmoke, (float)v.RubberSmokeKg);
                }
            }
        }
        Require(maxRadial > 1e-4f && shapeFrames > 600, $"la déformation reste au repos (radial max {maxRadial:E2} m, {shapeFrames} formes actives)");
        Require(maxTemperature > 21f && maxSmoke > 0f, $"la suite n'échauffe ni ne fume (température {maxTemperature:F1} C, fumée {maxSmoke:E2} kg)");
        Require(MathF.Abs(maxRadial * 1000f - ReferenceMaxRadialMm) < 0.05f && shapeFrames == ReferenceShapeFrames, $"valeurs de référence : radial max {maxRadial * 1000f:F2} mm (attendu {ReferenceMaxRadialMm}), {shapeFrames} formes actives (attendu {ReferenceShapeFrames})");
        Require((presenceAll & 0xFF) == 0xFF, $"masque de présence incomplet : 0x{presenceAll:X2}");

        // Publication vide : aucun bit, aucune ouverture d'aéro.
        FrameView bare = default;
        VehicleFrame empty = new(new VehicleState(Vector3.Zero, Quaternion.Identity, Vector3.Zero, default, 1000f, 1), default);
        FrameViewBuilder.Fill(in empty, default, 1, 1, 0, in camera, coordinates, ref bare);
        Require(bare.Tyres.Presence == 0 && bare.Tyres.AeroCount == 0, $"publication vide : masque 0x{bare.Tyres.Presence:X2}");
        Console.WriteLine($"  pneus : {Frames} images, déformation radiale max {maxRadial * 1000f:F2} mm ({shapeFrames} formes actives), fumée cumulée max {maxSmoke:E2} kg, température max {maxTemperature:F1} C, masque 0x{presenceAll:X2}");
    }

    private static void RequireVector(Vector4 value, Vector4? source, int bit, byte presence, int frame, string name)
    {
        Require(((presence >> bit) & 1) == (source.HasValue ? 1 : 0), $"image {frame} : présence des {name}");
        Require(value == (source ?? default), $"image {frame} : {name} différentes de VehiclePresentation");
    }

    private static void RequireShape(in TireShapeView view, in TireShapeParameters shape, in TireVisualGeometry geometry, int frame, int wheel)
    {
        Require((view.Enabled != 0) == shape.Enabled && view.Radial == shape.Radial && view.Lateral == shape.Lateral
            && view.Longitudinal == shape.Longitudinal && view.GroundInclinationRad == shape.GroundInclinationRad
            && (!shape.Enabled || (view.BulgeFactor == shape.BulgeFactor && view.CosInfluence == shape.CosInfluence)),
            $"image {frame}, roue {wheel} : forme différente de TireDeformationVisualizer");
        Vector2[] side = new Vector2[TireHudProfile.SidePointCount], section = new Vector2[TireHudProfile.SectionPointCount];
        TireHudProfile.Side(in shape, in geometry, side);
        TireHudProfile.Section(in shape, in geometry, section);
        for (int i = 0; i < side.Length; i++) Require(view.Side[i] == side[i], $"image {frame}, roue {wheel} : profil latéral {i}");
        for (int i = 0; i < section.Length; i++) Require(view.Section[i] == section[i], $"image {frame}, roue {wheel} : profil arrière {i}");
        float reach = 1.1f * geometry.HalfWidth;
        Require(view.OuterRadiusMeters == geometry.OuterRadius && view.HalfWidthMeters == geometry.HalfWidth
            && view.GroundDepthNegativeMeters == TireHudProfile.GroundDepth(in shape, in geometry, -reach)
            && view.GroundDepthPositiveMeters == TireHudProfile.GroundDepth(in shape, in geometry, reach), $"image {frame}, roue {wheel} : géométrie et ligne de sol");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
