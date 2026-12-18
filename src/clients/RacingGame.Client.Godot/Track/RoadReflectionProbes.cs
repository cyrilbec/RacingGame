using System.Diagnostics;
using System.Globalization;
using Godot;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Sondes de reflet de la piste : une sonde de boîte tous les <see cref="RenderQualitySettings.ReflectionProbeSpacing"/> m
/// le long de la route, pour que la route mouillée et les vitres reflètent le décor au loin, et non plus le seul ciel. Créées toutes
/// à l'assemblage, derrière l'écran de chargement ; rafraîchies une par image (la plus proche de la caméra d'abord) quand la couverture nuageuse ou la pluie a varié
/// de plus de 0,1 depuis le dernier rafraîchissement. Aucune voiture n'y figure : les sondes ne voient pas les calques des véhicules.
/// </summary>
internal sealed partial class RoadReflectionProbes : Node3D
{
    private const float ChangeThreshold = 0.1f, HeightAboveRoad = 4f, LateralSize = 40f, HeightSize = 24f, LongFactor = 1.5f;
    private const float BlendDistance = 10f, MaxDistance = 400f, MeshLodThreshold = 4f, InteriorMaxDistance = 150f, CoveredMargin = 10f;
    /// <summary>Calques des véhicules exclus des sondes (même masque que <see cref="VehicleSurfaceMaterials"/>).</summary>
    private const uint CullMask = 0xFFFFFu & ~(VehicleView.PlayerRenderLayer | VehicleView.OpponentRenderLayer);
    /// <summary>La voiture du joueur garde sa sonde vivante : elle n'est pas reflétée dans les sondes de piste.</summary>
    private const uint ReflectionMask = 0xFFFFFu & ~VehicleView.PlayerRenderLayer;

    private readonly List<Transform3D> _poses = [];
    private readonly List<ReflectionProbe> _probes = [];
    private readonly List<int> _pass = [];
    private readonly Stopwatch _creation = new();
    private readonly float _spacing;
    private int _next, _active = -1;
    private bool _passOpen, _creationLogged;
    private float _cover, _rain, _lastCover, _lastRain;
    private Vector3 _camera;

    internal RoadReflectionProbes(StageInfo stage, float spacing)
    {
        Name = "RoadReflectionProbes";
        int count = (int)MathF.Floor(stage.RoadLengthMeters / spacing);
        List<(float From, float To)> covered = CoveredStations();
        for (int k = 0; k < count; k++)
        {
            float station = k * spacing;
            // Une sonde de piste sous un ouvrage y verrait le plafond et l'étendrait au dehors : elle est reculée à l'air libre.
            foreach ((float from, float to) in covered)
                if (station > from && station < to) station = station - from < to - station ? from : to;
            RoadFrameInfo frame = stage.RoadFrameAt(station);
            Vector3 forward = new(frame.Forward.X, 0f, frame.Forward.Z);
            forward = forward.LengthSquared() > 1e-6f ? forward.Normalized() : Vector3.Forward;
            Vector3 centre = new(frame.Center.X, frame.Center.Y + HeightAboveRoad, frame.Center.Z);
            _poses.Add(new Transform3D(Basis.LookingAt(forward, Vector3.Up), centre));
        }
        _spacing = spacing;
        _creation.Start();
    }

    /// <summary>
    /// Sonde de boîte intérieure d'un passage couvert : sans ciel, reflets projetés sur la boîte (route mouillée), ambiance sombre fondue
    /// sur <paramref name="blend"/> m depuis les faces. <paramref name="captureHeight"/> : hauteur de capture par rapport au centre de la boîte.
    /// </summary>
    internal static ReflectionProbe CreateInterior(Vector3 size, float captureHeight, float blend, float ambient) => new()
    {
        Size = size,
        OriginOffset = new Vector3(0f, captureHeight, 0f),
        BlendDistance = blend,
        Interior = true,
        BoxProjection = true,
        EnableShadows = false,
        AmbientMode = ReflectionProbe.AmbientModeEnum.Color,
        AmbientColor = new Color(0.52f, 0.55f, 0.6f),
        AmbientColorEnergy = ambient,
        MaxDistance = InteriorMaxDistance,
        MeshLodThreshold = MeshLodThreshold,
        UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
        CullMask = CullMask,
        ReflectionMask = ReflectionMask
    };

    /// <summary>Plages de station des passages à sonde intérieure, élargies de <see cref="CoveredMargin"/> m et fusionnées si proches.</summary>
    private static List<(float From, float To)> CoveredStations()
    {
        List<(float From, float To)> ranges = [];
        foreach (WorldEnvironmentBuilder.Underpass pass in WorldEnvironmentBuilder.Underpasses.Where(p => p.Ambient > 0f).OrderBy(p => p.Station))
        {
            float from = pass.Station - 0.5f * pass.Length - CoveredMargin, to = pass.Station + 0.5f * pass.Length + CoveredMargin;
            if (ranges.Count > 0 && from <= ranges[^1].To) ranges[^1] = (ranges[^1].From, MathF.Max(to, ranges[^1].To));
            else ranges.Add((from, to));
        }
        return ranges;
    }

    /// <summary>Relance une passe de recapture complète (ciel qui change) ; ignorée si une passe est déjà en cours.</summary>
    internal void Recapture()
    {
        if (_probes.Count < _poses.Count || _passOpen || _active >= 0) return;
        _lastCover = _cover;
        _lastRain = _rain;
        _pass.Clear();
        for (int i = 0; i < _poses.Count; i++) _pass.Add(i);
        _pass.Sort((a, b) => (_poses[a].Origin - _camera).LengthSquared().CompareTo((_poses[b].Origin - _camera).LengthSquared()));
        _next = 0;
        _passOpen = true;
    }

    /// <summary>Présente la couverture nuageuse et la pluie de la vue (lissées) et la position de la caméra, chaque image.</summary>
    internal void Present(float cloudCover01, float rain01, Vector3 cameraPosition)
    {
        _cover = cloudCover01;
        _rain = rain01;
        _camera = cameraPosition;
        if (_probes.Count < _poses.Count || _passOpen || _active >= 0) return;
        if (MathF.Abs(_cover - _lastCover) <= ChangeThreshold && MathF.Abs(_rain - _lastRain) <= ChangeThreshold) return;
        _lastCover = _cover;
        _lastRain = _rain;
        _pass.Clear();
        for (int i = 0; i < _poses.Count; i++) _pass.Add(i);
        _pass.Sort((a, b) => (_poses[a].Origin - _camera).LengthSquared().CompareTo((_poses[b].Origin - _camera).LengthSquared()));
        _next = 0;
        _passOpen = true;
    }

    /// <summary>Toutes les sondes sont créées à l'entrée dans l'arbre (assemblage, derrière l'écran de chargement), jamais en course.</summary>
    public override void _Ready() => CreateAll();

    public override void _Process(double delta)
    {
        if (_probes.Count < _poses.Count) return;
        Refresh();
    }

    private void CreateAll()
    {
        while (_probes.Count < _poses.Count)
        {
            int k = _probes.Count;
            var probe = new ReflectionProbe
            {
                Name = $"RoadProbe{k}",
                Size = new Vector3(LateralSize, HeightSize, _spacing * LongFactor),
                BlendDistance = BlendDistance,
                Interior = false,
                EnableShadows = false,
                BoxProjection = false,
                AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
                MaxDistance = MaxDistance,
                MeshLodThreshold = MeshLodThreshold,
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                CullMask = CullMask,
                ReflectionMask = ReflectionMask
            };
            AddChild(probe);
            probe.GlobalTransform = _poses[k];
            _probes.Add(probe);
        }
        _creation.Stop();
        _lastCover = _cover;
        _lastRain = _rain;
        if (!_creationLogged)
        {
            _creationLogged = true;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"PROBES crees={_probes.Count} ecart={_spacing:F0} m duree={_creation.Elapsed.TotalMilliseconds:F1} ms"));
        }
    }

    /// <summary>Une sonde par image : Always pendant une image, puis Once. Le journal sort une fois la passe finie.</summary>
    private void Refresh()
    {
        if (_active >= 0)
        {
            _probes[_active].UpdateMode = ReflectionProbe.UpdateModeEnum.Once;
            _active = -1;
        }
        if (_next < _pass.Count)
        {
            _active = _pass[_next++];
            _probes[_active].UpdateMode = ReflectionProbe.UpdateModeEnum.Always;
            return;
        }
        if (!_passOpen) return;
        _passOpen = false;
        GD.Print($"PROBES rafraichies={_pass.Count}");
    }
}
