using System.Text.RegularExpressions;
using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Éclairage de nuit du circuit d'après <c>night_lights.json</c> (<see cref="NightLightsInfo"/>) : sources réelles (au plus
/// <see cref="MaxVisibleLights"/> visibles, les plus proches de la caméra, coupées à <see cref="CutoffMeters"/>), appareils visibles (émissif seul)
/// et matériaux émissifs de la scène (fenêtres, enseignes, projecteurs ; part allumée tirée par instance, graine fixe).
/// Tout est éteint tant que le ciel est en mode 0, que <see cref="SkyView.TrackLightsOn"/> vaut 0 ou que le réglage « Éclairage des circuits » est coupé ;
/// émissifs × <see cref="SkyView.EmissiveScale"/>, comme les feux des voitures.
/// </summary>
internal sealed partial class NightLights : Node3D
{
    /// <summary>Plafond de sources réelles visibles (contrat-eclairage-circuits.md) : valeur de départ, revue au prompt 12.</summary>
    internal const int MaxVisibleLights = 48;
    internal const float CutoffMeters = 150f, RefreshSeconds = 0.25f;
    private const uint Seed = 0x9E3779B9u;

    /// <summary>Couleur publiée par le contrat (RVB linéaire) dans l'espace des couleurs de Godot (sRGB).</summary>
    private static Color Display(System.Numerics.Vector3 linear) => new Color(linear.X, linear.Y, linear.Z).LinearToSrgb();

    private readonly List<Light3D> _lights = [];
    private readonly List<(StandardMaterial3D Material, float Nits)> _emissives = [];
    private float[] _distance = [];
    private int[] _order = [];
    private bool _on;
    private float _scale = -1f;
    private ulong _nextRefreshMs;

    public int LightCount => _lights.Count;
    public int FixtureCount { get; private set; }
    public int EmissiveSurfaceCount { get; private set; }

    /// <summary>Null sans donnée de nuit ou réglage coupé ; sinon le nœud est ajouté à <paramref name="visual"/>.</summary>
    internal static NightLights? TryAttach(Node3D visual, NightLightsInfo? info)
    {
        if (info is null || (info.Lights.Count == 0 && info.Fixtures.Count == 0 && info.EmissiveMaterials.Count == 0)) return null;
        if (RenderSettingsApply.Effective(HostRenderSetting.TrackLights, [1, 1, 1, 1]) == 0) return null;
        NightLights group = new() { Name = "NightLights", Visible = false };
        visual.AddChild(group);
        group.BuildLights(info.Lights);
        group.BuildFixtures(info.Fixtures);
        group.ApplyEmissives(visual, info.EmissiveMaterials);
        GD.Print($"NUIT circuit sources={group.LightCount} appareils={group.FixtureCount} surfaces émissives={group.EmissiveSurfaceCount}");
        return group;
    }

    private void BuildLights(IReadOnlyList<NightLightInfo> sources)
    {
        foreach (NightLightInfo source in sources)
        {
            Vector3 position = CoordinateConverter.ToGodotPosition(source.PositionMeters);
            Color color = Display(source.Color);
            float energy = source.Candela / VehicleLamps.LuxPerEnergy;
            Light3D light;
            if (string.Equals(source.Kind, "Point", StringComparison.OrdinalIgnoreCase))
                light = new OmniLight3D { OmniRange = source.RangeMeters };
            else
            {
                Vector3 direction = CoordinateConverter.ToGodotPosition(source.Direction);
                direction = direction.LengthSquared() < 1e-6f ? Vector3.Down : direction.Normalized();
                Vector3 up = Mathf.Abs(direction.Y) > 0.999f ? Vector3.Forward : Vector3.Up;
                light = new SpotLight3D { SpotRange = source.RangeMeters, SpotAngle = Mathf.Clamp(source.OuterConeDeg, 1f, 89f), Basis = Basis.LookingAt(direction, up) };
            }
            light.Position = position;
            light.LightColor = color;
            light.LightEnergy = energy;
            light.ShadowEnabled = source.CastsShadows;
            light.LightVolumetricFogEnergy = 1f;
            light.Visible = false;
            AddChild(light);
            _lights.Add(light);
        }
        _distance = new float[_lights.Count];
        _order = new int[_lights.Count];
    }

    /// <summary>Appareils visibles : un MultiMesh par couple (couleur, luminance), émissif seul, sans lumière ni ombre.</summary>
    private void BuildFixtures(IReadOnlyList<NightFixtureInfo> fixtures)
    {
        BoxMesh unit = new() { Size = Vector3.One };
        foreach (IGrouping<(System.Numerics.Vector3, float), NightFixtureInfo> group in fixtures.GroupBy(f => (f.Color, f.LuminanceNits)))
        {
            NightFixtureInfo[] items = [.. group];
            Color color = Display(items[0].Color);
            StandardMaterial3D material = new()
            {
                AlbedoColor = new Color(0.02f, 0.02f, 0.02f), EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 0f
            };
            MultiMesh multi = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = unit, InstanceCount = items.Length };
            for (int i = 0; i < items.Length; i++)
            {
                Vector3 position = CoordinateConverter.ToGodotPosition(items[i].PositionMeters);
                Basis basis = Basis.FromScale(new Vector3(Mathf.Max(items[i].SizeXMeters, 0.05f), 0.08f, Mathf.Max(items[i].SizeYMeters, 0.05f)));
                multi.SetInstanceTransform(i, new Transform3D(basis, position));
            }
            AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _emissives.Add((material, items[0].LuminanceNits));
            FixtureCount += items.Length;
        }
    }

    /// <summary>Matériaux de la scène dont le nom répond à une expression : copie émissive par matériau source, appliquée aux instances tirées allumées.</summary>
    private void ApplyEmissives(Node3D visual, IReadOnlyList<NightEmissiveInfo> rules)
    {
        if (rules.Count == 0) return;
        List<(Regex Match, NightEmissiveInfo Rule)> compiled = [];
        foreach (NightEmissiveInfo rule in rules)
        {
            try { compiled.Add((new Regex(rule.Match, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)), rule)); }
            catch (ArgumentException) { GD.PushWarning($"night_lights.json : expression de matériau illisible : {rule.Match}"); }
        }
        Dictionary<(Material, int), StandardMaterial3D> lit = [];
        foreach (Node node in visual.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance || instance.MaterialOverride is not null) continue;
            uint hash = Fnv(instance.Name.ToString()) ^ Seed;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { ResourceName.Length: > 0 } standard) continue;
                for (int r = 0; r < compiled.Count; r++)
                {
                    bool matches;
                    try { matches = compiled[r].Match.IsMatch(standard.ResourceName); }
                    catch (RegexMatchTimeoutException) { matches = false; }
                    if (!matches) continue;
                    NightEmissiveInfo rule = compiled[r].Rule;
                    // Tirage par instance et par surface : part allumée = litFraction, graine fixe.
                    if (Unit(hash + (uint)surface * 2654435761u) >= rule.LitFraction) break;
                    if (!lit.TryGetValue((source, r), out StandardMaterial3D? copy))
                    {
                        copy = (StandardMaterial3D)standard.Duplicate();
                        copy.EmissionEnabled = true;
                        copy.Emission = Display(rule.Color);
                        copy.EmissionEnergyMultiplier = 0f;
                        if (copy.AlbedoTexture is { } texture)
                        {
                            copy.EmissionTexture = texture;
                            copy.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                        }
                        lit[(source, r)] = copy;
                        _emissives.Add((copy, rule.LuminanceNits));
                    }
                    instance.SetSurfaceOverrideMaterial(surface, copy);
                    EmissiveSurfaceCount++;
                    break;
                }
            }
        }
    }

    private static uint Fnv(string text)
    {
        uint h = 2166136261u;
        foreach (char c in text) h = (h ^ c) * 16777619u;
        return h;
    }

    /// <summary>Hachage vers [0, 1).</summary>
    private static float Unit(uint x)
    {
        x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16;
        return (x >> 8) / 16777216f;
    }

    /// <summary>Allume ou éteint d'après le ciel ; les sources visibles se choisissent 4 fois par seconde au plus.</summary>
    internal void Present(in SkyView sky, Vector3 camera)
    {
        bool on = sky.Mode != 0 && sky.TrackLightsOn != 0;
        if (on != _on)
        {
            _on = on;
            Visible = on;
            _scale = -1f;
            _nextRefreshMs = 0;
            if (!on)
            {
                foreach (Light3D light in _lights) light.Visible = false;
                foreach ((StandardMaterial3D material, _) in _emissives) material.EmissionEnergyMultiplier = 0f;
            }
        }
        if (!on) return;
        float scale = sky.EmissiveScale;
        if (MathF.Abs(scale - _scale) > 1e-4f * MathF.Max(scale, 1e-3f) || _scale < 0f)
        {
            _scale = scale;
            foreach ((StandardMaterial3D material, float nits) in _emissives)
                material.EmissionEnergyMultiplier = nits / VehicleLamps.LuxPerEnergy * scale;
        }
        ulong now = Time.GetTicksMsec();
        if (_lights.Count == 0 || now < _nextRefreshMs) return;
        _nextRefreshMs = now + (ulong)(RefreshSeconds * 1000f);
        for (int i = 0; i < _lights.Count; i++)
        {
            _distance[i] = _lights[i].GlobalPosition.DistanceSquaredTo(camera);
            _order[i] = i;
        }
        Array.Sort(_distance, _order);
        float cutoff = CutoffMeters * CutoffMeters;
        // Les plus proches d'abord : _distance est trié avec _order ; les autres sont éteintes.
        for (int rank = 0; rank < _order.Length; rank++)
            _lights[_order[rank]].Visible = rank < MaxVisibleLights && _distance[rank] <= cutoff;
    }
}
