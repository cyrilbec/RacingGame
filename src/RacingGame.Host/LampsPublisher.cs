using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>Réglage « Phares » de la voiture : règle automatique, toujours allumés ou toujours éteints.</summary>
public enum HostHeadlightsMode : byte { Auto = 0, Always = 1, Never = 2 }

/// <summary>
/// Écrit <see cref="FrameView.Lamps"/> (version 18) : phares (règle <see cref="NightSkyModel.HeadlightsOn"/>), feux arrière, stop, feu de pluie
/// et source de lumière réelle (joueur toujours ; adversaires : les plus proches de la caméra, au plus le réglage « Lumières des adversaires »).
/// À appeler après la météo, le ciel, les adversaires et la caméra. Aucune allocation.
/// </summary>
internal sealed class LampsPublisher : IHostFeature
{
    public string Name => "lamps";

    private readonly float[] _distance = new float[OpponentViews.MaxOpponents];
    private HostHeadlightsMode _mode;
    private int _realLights = 8;

    /// <summary>Réglages lus au départ de la séance.</summary>
    public void Configure(HostHeadlightsMode mode, int opponentLights)
    {
        _mode = mode;
        _realLights = Math.Clamp(opponentLights, 0, OpponentViews.MaxOpponents);
    }


    public void Publish(in FrameContext context, ref FrameView view)
    {
        float rain = view.Weather.Rain01, fog = view.Weather.Look.FogDensity;
        // Mode Actuel : pas de soleil imposé, jour ; mode Date : SunDirection.Z = sin(hauteur).
        double sun = view.Sky.Mode == 0 ? 90 : Math.Asin(Math.Clamp(view.Sky.SunDirection.Z, -1f, 1f)) * 180 / Math.PI;
        bool lowVisibility = rain > 0.2f || fog >= 0.0016f;
        bool on = _mode switch
        {
            HostHeadlightsMode.Always => true,
            HostHeadlightsMode.Never => false,
            _ => NightSkyModel.HeadlightsOn(sun, rain, fog),
        };
        byte lit = on ? (byte)(LampsView.Headlights | LampsView.Tail | (lowVisibility ? LampsView.Rain : 0)) : (byte)0;

        ref LampsView lamps = ref view.Lamps;
        lamps.PlayerFlags = (byte)(lit | LampsView.RealLight | (view.Dynamics.BrakeLightOn != 0 ? LampsView.Brake : 0));

        int count = Math.Min((int)view.OpponentCount, OpponentViews.MaxOpponents);
        Vector3 camera = view.Camera.Pose.Position;
        for (int i = 0; i < count; i++)
        {
            _distance[i] = Vector3.DistanceSquared(view.Opponents[i].Body.Position, camera);
            lamps.OpponentFlags[i] = (byte)(lit | (context.Latest.Opponents[i].BrakeLightOn ? LampsView.Brake : 0));
        }
        // Les N plus proches : rang = nombre d'adversaires strictement plus proches (égalité départagée par l'indice).
        int real = Math.Min(_realLights, count);
        if (real <= 0) return;
        for (int i = 0; i < count; i++)
        {
            int rank = 0;
            for (int j = 0; j < count; j++)
                if (_distance[j] < _distance[i] || (_distance[j] == _distance[i] && j < i)) rank++;
            if (rank < real) lamps.OpponentFlags[i] |= LampsView.RealLight;
        }
    }
}
