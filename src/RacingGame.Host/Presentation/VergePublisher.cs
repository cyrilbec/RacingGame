using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Scene;
using RacingGame.Host.Features;
using RacingGame.Physics.Track;

namespace RacingGame.Host;

/// <summary>
/// Carte des bas-côtés publiée par l'hôte (plan 71, prompt 06) : distance au bitume et aux vibreurs, fenêtre de <see cref="VergeMap.WindowMeters"/> m
/// dans le plan du sol du moteur (même repère que <see cref="EffectsView.GroundFieldOriginMeters"/>), reconstruite hors du fil principal quand le véhicule
/// s'éloigne du centre. Les triangles sont ceux de la physique (asphalte et vibreurs), filtrés comme le client Godot (pente, arête courte).
/// Lue par <c>rg_host_copy_road_texture</c> (kinds 4 et 5). Purement visuel.
/// </summary>
internal sealed class VergePublisher : IHostFeature, IResettableFeature, IDisposable
{
    public string Name => "verge";

    public void Publish(in FrameContext context, ref FrameView view) => Update(Ground(context.Coordinates, context.Player.State.PositionMeters));

    public const float RecentreMeters = 28f, MinUpNormal = 0.5f, MaxEdgeMeters = 30f;

    private float[] _triangles = [];
    private readonly BackgroundWorker _worker;
    private bool _building, _discard;
    private byte[]? _built;
    private Vector2 _buildOrigin, _centre;
    private bool _placed;
    private readonly byte[] _map = new byte[VergeMap.Texels * VergeMap.Texels];

    public VergePublisher() => _worker = new BackgroundWorker(Build, "RacingGame.Verge");

    public void Dispose() => _worker.Dispose();

    // Exécuté par le travailleur : la fenêtre se lit dans _triangles et _buildOrigin, déposés avant le lancement. Tampons réutilisés
    // (1,3 Mo par fenêtre sinon) : relus seulement quand le travailleur est au repos.
    private readonly float[] _distance = new float[VergeMap.Texels * VergeMap.Texels];
    private readonly byte[] _buildMap = new byte[VergeMap.Texels * VergeMap.Texels];
    private void Build()
    {
        VergeMap.BuildInto(_triangles, _buildOrigin, _distance, _buildMap);
        _built = _buildMap;
    }

    /// <summary>Distance codée sur un octet (R8, <see cref="VergeMap.Texels"/>²) ; vide tant qu'aucune fenêtre n'est prête.</summary>
    public ReadOnlySpan<byte> Map => _map;
    public Vector2 Origin { get; private set; }
    /// <summary>0 : aucune carte ; croît à chaque fenêtre publiée.</summary>
    public uint Revision { get; private set; }

    /// <summary>Retient les triangles de bitume et de vibreur de la spéciale (plan du sol du moteur) ; sans triangle, aucune carte.</summary>
    public void Configure(IReadOnlyList<TrackTriangle>? triangles, EngineCoordinates coordinates)
    {
        List<float> kept = [];
        if (triangles is not null)
            foreach (TrackTriangle t in triangles)
            {
                if (t.MaterialId is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) continue;
                Vector3 normal = Vector3.Cross(t.B - t.A, t.C - t.A);
                float length = normal.Length();
                if (length < 1e-6f || MathF.Abs(normal.Z) < MinUpNormal * length) continue;
                if ((t.A - t.B).LengthSquared() > MaxEdgeMeters * MaxEdgeMeters || (t.B - t.C).LengthSquared() > MaxEdgeMeters * MaxEdgeMeters
                    || (t.C - t.A).LengthSquared() > MaxEdgeMeters * MaxEdgeMeters) continue;
                foreach (Vector3 p in (ReadOnlySpan<Vector3>)[t.A, t.B, t.C])
                {
                    Vector2 g = Ground(coordinates, p);
                    kept.Add(g.X);
                    kept.Add(g.Y);
                }
            }
        _triangles = [.. kept];
        Reset();
    }

    public void Reset()
    {
        _discard = _building;
        _placed = false;
        Revision = 0;
        Array.Clear(_map);
    }

    /// <summary>Publie la fenêtre finie, en lance une autre si <paramref name="focus"/> (plan du sol, m) a quitté le centre.</summary>
    public void Update(Vector2 focus)
    {
        if (_building && _worker.IsIdle)
        {
            if (!_discard && _worker.Failure is null && _built is { } built)
            {
                built.CopyTo(_map, 0);
                Origin = _buildOrigin;
                _centre = _buildOrigin + Vector2.One * (VergeMap.WindowMeters * 0.5f);
                _placed = true;
                Revision++;
            }
            _built = null;
            _building = _discard = false;
        }
        if (_building || _triangles.Length == 0 || !float.IsFinite(focus.X) || !float.IsFinite(focus.Y)) return;
        if (_placed && (focus - _centre).LengthSquared() < RecentreMeters * RecentreMeters) return;
        float texel = VergeMap.TexelMeters;
        _buildOrigin = new Vector2(MathF.Floor((focus.X - VergeMap.WindowMeters * 0.5f) / texel), MathF.Floor((focus.Y - VergeMap.WindowMeters * 0.5f) / texel)) * texel;
        _building = _worker.Run();
    }

    /// <summary>Plan du sol d'une position ISO, dans le repère du moteur (comme <c>EffectsPublisher</c>), en mètres.</summary>
    internal static Vector2 Ground(EngineCoordinates coordinates, Vector3 iso)
    {
        Vector3 engine = coordinates.Position(iso) / coordinates.MetersToEngineUnits;
        return coordinates.Axes == EngineAxes.Unreal ? new Vector2(engine.X, engine.Y) : new Vector2(engine.X, engine.Z);
    }
}
