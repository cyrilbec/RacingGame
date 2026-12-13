using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>
/// Écrit <see cref="FrameView.Opponents"/> : interpole chaque adversaire entre les deux dernières publications au même poids que
/// le joueur (<see cref="VehiclePresentationInterpolator.Blend"/>) et intègre la rotation des roues. Tableaux préalloués, aucune allocation par image.
/// </summary>
internal sealed class OpponentPublisher : IHostFeature, IResettableFeature
{
    public string Name => "opponents";

    private readonly SurfaceLevels[] _levels = new SurfaceLevels[OpponentViews.MaxOpponents];
    private readonly float[] _spin = new float[OpponentViews.MaxOpponents * 4];
    private float[][] _maxCrush = [];

    /// <summary>Bornes d'écrasement de chaque zone pour le véhicule de chaque adversaire (<see cref="SessionInfoBuilder.DamageZones"/>) : base des poids de zone publiés.</summary>
    public void Configure(IReadOnlyList<VehicleSpecs> opponents) =>
        _maxCrush = [.. opponents.Select(o => SessionInfoBuilder.DamageZones(o.Damage))];

    /// <summary>Remet la rotation des roues à 0 (changement d'essai).</summary>
    public void Reset()
    {
        Array.Clear(_spin);
        Array.Clear(_levels);
    }

    /// <summary>
    /// Surface de chaque adversaire (<see cref="FrameView.OpponentExtras"/>) : mêmes niveaux que le joueur (<see cref="SurfaceLevels"/>), sans détail par
    /// disque ; la part hors bitume vient de la surface sous les roues de l'adversaire (OpponentState.OffRoadShare01) ; pas de masque de pièces.
    /// </summary>
    public void PublishExtras(in FrameContext context, ref FrameView view)
    {
        float rain = Math.Clamp(view.Weather.Rain01, 0f, 1f);
        int count = Math.Min((int)context.Latest.OpponentCount, OpponentViews.MaxOpponents);
        for (int i = 0; i < count; i++)
        {
            ref SurfaceLevels levels = ref _levels[i];
            levels.Step(context.Latest.Opponents[i].LinearVelocityMps.Length(), rain, context.Latest.Opponents[i].OffRoadShare01, context.Latest.Opponents[i].WetTarmac, context.DeltaSeconds);
            ref OpponentExtraView extra = ref view.OpponentExtras[i];
            extra.Spray = levels.Spray; extra.Front = levels.Front; extra.Top = levels.Top; extra.Wet = levels.Wet; extra.Dust = levels.Dust;
            // Dégâts : même formule que le joueur (écrasement / borne de la zone), bornes du véhicule de l'adversaire.
            OpponentState state = context.Latest.Opponents[i];
            float[]? bounds = i < _maxCrush.Length ? _maxCrush[i] : null;
            for (int z = 0; z < DamageZoneValues.Length; z++)
                extra.ZoneWeight01[z] = bounds is null ? 0f : Math.Clamp(state.CrushMeters[z] / MathF.Max(bounds[z], 1e-4f), 0f, 1f);
            extra.BrokenWheelMask = state.BrokenWheelMask;
            extra.SplitterDetached = state.SplitterDetached ? (byte)1 : (byte)0;
            extra.WingDetached = state.WingDetached ? (byte)1 : (byte)0;
        }
    }

    /// <summary>Poses et roues (<see cref="Fill"/>), puis surface et dégâts (<see cref="PublishExtras"/>, qui lit la pluie déjà publiée : après la météo).</summary>
    public void Publish(in FrameContext context, ref FrameView view)
    {
        PublishedStep previous = context.Previous, latest = context.Latest;
        Fill(in previous, in latest, context.Blend, context.AdvancedSeconds, context.Coordinates, ref view);
        PublishExtras(in context, ref view);
    }

    public void Fill(in PublishedStep previous, in PublishedStep latest, float blend, float deltaSeconds, EngineCoordinates coordinates, ref FrameView view)
    {
        int count = Math.Min((int)latest.OpponentCount, OpponentViews.MaxOpponents);
        view.OpponentCount = (byte)count;
        for (int i = 0; i < count; i++)
        {
            OpponentState to = latest.Opponents[i];
            OpponentState from = previous.OpponentCount > i ? previous.Opponents[i] : to;
            ref OpponentView target = ref view.Opponents[i];
            target.Body.Position = coordinates.Position(Vector3.Lerp(from.PositionMeters, to.PositionMeters, blend));
            target.Body.Rotation = coordinates.Rotation(Quaternion.Slerp(from.Orientation, to.Orientation, blend));
            Vector4 speeds = Vector4.Lerp(from.WheelSpeedsRadPerSec, to.WheelSpeedsRadPerSec, blend);
            Vector4 steer = Vector4.Lerp(from.WheelSteerRad, to.WheelSteerRad, blend);
            Vector4 suspension = Vector4.Lerp(from.SuspensionMeters, to.SuspensionMeters, blend);
            for (int w = 0; w < 4; w++)
            {
                ref float spin = ref _spin[i * 4 + w];
                spin = (spin + speeds[w] * deltaSeconds) % MathF.Tau;
                ref OpponentWheel wheel = ref target.Wheels[w];
                wheel.SpinRad = spin;
                wheel.SteerRad = steer[w];
                wheel.SuspensionMeters = suspension[w];
            }
        }
    }
}
