using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host;

/// <summary>
/// Forme des pneus publiée par l'hôte : <see cref="TireDeformationVisualizer"/> (gains, bornes, lissage) puis <see cref="TireHudProfile"/>.
/// La géométrie de chaque pneu est mesurée par le client sur son maillage (<see cref="SetGeometry"/>) ; une roue sans géométrie
/// reste au repos avec la géométrie générique du HUD. Seul écrivain du bloc <c>Tyres</c> : sans réglage de déformation, il le remplit
/// sans les formes (<see cref="FrameViewBuilder.FillTyres"/>).
/// </summary>
internal sealed class TyresPublisher(TireDeformationVisualSettings? settings) : IHostFeature, IResettableFeature
{
    public string Name => "tyres";

    private const int Wheels = 4;
    private readonly TireDeformationVisualizer? _visualizer = settings is { } visual ? new(visual) : null;
    private readonly TireVisualGeometry[] _geometry = new TireVisualGeometry[Wheels];
    private readonly bool[] _active = new bool[Wheels];

    /// <summary>Géométrie mesurée de la roue (m) ; une valeur non mesurable (rayon nul) désactive la déformation de cette roue.</summary>
    public void SetGeometry(int wheel, float outer, float rim, float half)
    {
        if ((uint)wheel >= Wheels) throw new ArgumentOutOfRangeException(nameof(wheel));
        if (_visualizer is null) return;
        _active[wheel] = outer > 0f && half > 0f && rim < outer;
        _geometry[wheel] = _active[wheel] ? new TireVisualGeometry(outer, rim, half) : default;
        _visualizer.Reset();
    }

    /// <summary>Remet les quatre pneus au repos (nouvel essai).</summary>
    public void Reset() => _visualizer?.Reset();

    /// <summary>Bloc des pneus entier : mesures, cellules, émissions, puis formes et bit de présence 6 si la déformation est réglée.</summary>
    public void Publish(in FrameContext context, ref FrameView view)
    {
        VehiclePresentation presentation = context.Player.Presentation;
        FrameViewBuilder.FillTyres(in presentation, context.Coordinates, _visualizer is null ? null : this, context.StepSeconds, ref view.Tyres);
    }

    /// <summary>Forme des quatre pneus pour cette image. Sans allocation.</summary>
    public void Fill(in VehiclePresentation presentation, float dt, ref TireShapes4 shapes)
    {
        for (int wheel = 0; wheel < Wheels; wheel++)
        {
            TireShapeParameters shape = default;
            TireVisualGeometry geometry = TireHudProfile.DefaultGeometry;
            if (_active[wheel])
            {
                TireDeformation? published = presentation.TireDeformations is { } set ? set[wheel] : null;
                geometry = _geometry[wheel];
                shape = _visualizer!.Update(wheel, published, geometry, dt);
            }
            Write(in shape, in geometry, ref shapes[wheel]);
        }
    }

    /// <summary>Applique une déformation d'un coup (sans lissage) à une roue et renvoie la forme (vérification) ; au repos si la roue n'est pas déformée.</summary>
    public TireShapeView Force(int wheel, float radial, float lateral, float longitudinal, float inclinationRad)
    {
        TireShapeView view = default;
        if (_visualizer is null) return view;
        TireShapeParameters shape = default;
        TireVisualGeometry geometry = TireHudProfile.DefaultGeometry;
        if ((uint)wheel < Wheels && _active[wheel])
        {
            geometry = _geometry[wheel];
            shape = _visualizer!.Update(wheel, new TireDeformation(true, radial, lateral, longitudinal, inclinationRad), geometry, 0f);
        }
        Write(in shape, in geometry, ref view);
        return view;
    }

    private static void Write(in TireShapeParameters shape, in TireVisualGeometry geometry, ref TireShapeView view)
    {
        view.Enabled = shape.Enabled ? (byte)1 : (byte)0;
        view.Radial = shape.Radial;
        view.Lateral = shape.Lateral;
        view.Longitudinal = shape.Longitudinal;
        view.GroundInclinationRad = shape.GroundInclinationRad;
        view.BulgeFactor = shape.BulgeFactor;
        view.CosInfluence = shape.CosInfluence;
        Span<Vector2> side = view.Side, section = view.Section;
        TireHudProfile.Side(in shape, in geometry, side);
        TireHudProfile.Section(in shape, in geometry, section);
        view.OuterRadiusMeters = geometry.OuterRadius;
        view.HalfWidthMeters = geometry.HalfWidth;
        view.RimRadiusMeters = geometry.RimRadius;
        float reach = 1.1f * geometry.HalfWidth;
        view.GroundDepthNegativeMeters = TireHudProfile.GroundDepth(in shape, in geometry, -reach);
        view.GroundDepthPositiveMeters = TireHudProfile.GroundDepth(in shape, in geometry, reach);
    }
}

/// <summary>Mesure d'un pneu sur ses sommets (repère de la roue : x axial, y avant, z bas, en mètres) ; mêmes règles que <see cref="TireVisualGeometry.TryMeasure"/>.</summary>
public static class HostTireGeometry
{
    public static bool TryMeasure(ReadOnlySpan<Vector3> pointsAfd, out float outer, out float rim, out float half)
    {
        bool ok = TireVisualGeometry.TryMeasure(pointsAfd, out TireVisualGeometry geometry);
        outer = geometry.OuterRadius;
        rim = geometry.RimRadius;
        half = geometry.HalfWidth;
        return ok;
    }
}
