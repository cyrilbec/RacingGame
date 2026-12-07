using Godot;
using RacingGame.Client.Godot.Track;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Herbe : mottes de terre et de gazon qui rebondissent, lambeaux de brins qui tournoient et retombent lentement, peu de poussière au sec,
/// gerbes de boue quand le sol hors piste est très mouillé.
/// </summary>
internal sealed partial class VehicleTireEmissions
{
    private const string DebrisShaderPath = "res://Vehicle/GrassDebris.gdshader";

    private static readonly Color Earth = new(0.30f, 0.22f, 0.14f), Mud = new(0.19f, 0.14f, 0.09f);

    private ShaderMaterial? _turfDraw;
    private SphereMesh? _turfMesh;
    private QuadMesh? _shredMesh;

    private void AttachGrass(Wheel wheel, Node3D steering)
    {
        if (_turfMesh is null || _shredMesh is null)
        {
            Shader shader = GD.Load<Shader>(DebrisShaderPath);
            _turfDraw = new ShaderMaterial { Shader = shader };
            _turfMesh = new SphereMesh { Radius = 0.011f, Height = 0.013f, RadialSegments = 7, Rings = 4, Material = _turfDraw };
            ShaderMaterial shredDraw = new() { Shader = shader };
            shredDraw.SetShaderParameter("shred", true);
            _shredMesh = new QuadMesh { Size = new Vector2(0.01f, 0.07f), Material = shredDraw };
        }
        wheel.Turf = AddEmitter(steering, "TireTurf", _turfMesh, ParticleKind.Turf, out wheel.TurfProcess);
        wheel.Turf.DrawOrder = GpuParticles3D.DrawOrderEnum.Index;
        wheel.Shreds = AddEmitter(steering, "TireShreds", _shredMesh, ParticleKind.Shred, out wheel.ShredProcess);
        wheel.Shreds.DrawOrder = GpuParticles3D.DrawOrderEnum.Index;
    }

    /// <summary>Teintes des projections d'herbe d'une roue : terre ou boue, gazon et brins à la teinte du circuit.</summary>
    private void SetGrassTint(Wheel wheel, bool muddy)
    {
        Color turf = SoilPalette.For(HostSurfaceKind.Grass);
        Color soil = muddy ? Mud : Earth;
        Color blade = new(turf.R, MathF.Min(turf.G * 1.2f, 1f), turf.B * 0.75f);
        wheel.GrainProcess!.Color = soil;
        wheel.SheetProcess!.Color = soil.Darkened(0.1f);
        wheel.TurfProcess!.Color = soil;
        wheel.TurfProcess.CollisionBounce = muddy ? 0.08f : 0.42f;
        wheel.ShredProcess!.Color = blade;
        wheel.DustProcess!.Color = soil.Lightened(0.35f);
        // Les bouffées à l'impact des grains sont de la poussière : discrètes sur l'herbe, absentes dans la boue.
        wheel.ImpactProcess!.Color = soil.Lightened(0.3f) with { A = muddy ? 0f : 0.4f };
        _turfDraw?.SetShaderParameter("turf_color", turf.Darkened(0.25f));
    }
}
