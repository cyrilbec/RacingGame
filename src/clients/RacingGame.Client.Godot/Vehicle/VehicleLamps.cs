using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Couleur d'un corps noir (K) en sRGB, approximation de Tanner Helland (1 000 à 40 000 K).</summary>
internal static class ColorTemperature
{
    public static Color ToColor(float kelvin)
    {
        float t = Mathf.Clamp(kelvin, 1000f, 40000f) / 100f;
        float r = t <= 66f ? 255f : 329.698727446f * Mathf.Pow(t - 60f, -0.1332047592f);
        float g = t <= 66f ? 99.4708025861f * Mathf.Log(t) - 161.1195681661f : 288.1221695283f * Mathf.Pow(t - 60f, -0.0755148492f);
        float b = t >= 66f ? 255f : t <= 19f ? 0f : 138.5177312231f * Mathf.Log(t - 10f) - 305.0447927307f;
        return new Color(Mathf.Clamp(r, 0f, 255f) / 255f, Mathf.Clamp(g, 0f, 255f) / 255f, Mathf.Clamp(b, 0f, 255f) / 255f);
    }
}

/// <summary>
/// Feux de nuit d'une voiture (bloc <c>lamps</c> de <c>vehicle.json</c>, <see cref="LampsView"/>) : projecteurs des phares aux ancres du modèle,
/// lentilles émissives (phares, feux arrière, stop, feu de pluie) et, pour une voiture sans lumière réelle (bit 4), halo au sol par décalque additif.
/// Joueur et adversaires : mêmes calculs, aucune allocation par image. Mode 0 du ciel : rien ne change (<see cref="Present"/> éteint tout).
/// </summary>
internal sealed class VehicleLamps
{
    /// <summary>1 énergie de lumière Godot = 59 300 lx (soleil sec 1,4 à la référence 48°) ; les émissifs suivent la même unité.</summary>
    internal const float LuxPerEnergy = 59300f;
    private const float SpotRangeMeters = 120f, HeadlightLensNits = 20000f, HaloEnergy = 0.35f;
    private static readonly Color RainColor = new(1f, 0.1f, 0.03f);

    private sealed class Lens
    {
        public StandardMaterial3D? Standard;
        public ShaderMaterial? Shader;
        public int Roles;
        public float LastEnergy = -1f;
        public Color LastColor;
    }

    private readonly VehicleLampsInfo _info;
    private readonly List<SpotLight3D> _spots = [];
    private readonly List<Decal> _halos = [];
    private readonly List<Lens> _lenses = [];
    private readonly Color _headColor;
    private readonly Color _tailColor;
    private bool _realLightOn;
    private bool _haloOn;
    private float _haloScale = -1f;
    private bool _shadowsApplied;

    public float DashboardNightDim => _info.DashboardNightDim;
    public int SpotCount => _spots.Count;
    public int LensCount => _lenses.Count;
    public int HaloCount => _halos.Count;

    private VehicleLamps(VehicleLampsInfo info)
    {
        _info = info;
        _headColor = ColorTemperature.ToColor(info.Headlights?.ColorK ?? 5600f);
        System.Numerics.Vector3 tail = info.Tail?.Color ?? new System.Numerics.Vector3(1f, 0.05f, 0.02f);
        _tailColor = new Color(tail.X, tail.Y, tail.Z);
    }

    /// <summary>Null sans bloc <c>lamps</c> : aucun feu de nuit. <paramref name="model"/> est le modèle déjà habillé (matériaux de surface convertis).</summary>
    public static VehicleLamps? Create(Node3D model, VehicleLampsInfo? info)
    {
        if (info is null) return null;
        VehicleLamps lamps = new(info);
        if (info.Headlights is { } head)
        {
            foreach (LampAnchorInfo anchor in head.Anchors)
            {
                if (model.GetNodeOrNull<Node3D>(anchor.Name) is not { } node) continue;
                SpotLight3D spot = new()
                {
                    Name = "NightHeadlight",
                    Rotation = new Vector3(-Mathf.DegToRad(head.PitchDownDeg), 0f, 0f),
                    LightColor = lamps._headColor,
                    LightEnergy = head.Candela / LuxPerEnergy,
                    SpotRange = SpotRangeMeters,
                    SpotAngle = head.OuterConeDeg,
                    // Cône intérieur plein, bord extérieur adouci : l'exposant croît quand le cône intérieur est étroit.
                    SpotAngleAttenuation = Mathf.Clamp(head.OuterConeDeg / Mathf.Max(head.InnerConeDeg, 1f) * 0.5f, 0.5f, 4f),
                    ShadowEnabled = false,
                    Visible = false
                };
                node.AddChild(spot);
                lamps._spots.Add(spot);
            }
            if (lamps._spots.Count > 0) lamps.AddHalos(model, head);
        }
        lamps.CollectLenses(model);
        return lamps;
    }

    /// <summary>Halo au sol des phares d'une voiture sans lumière réelle : un décalque additif (émission) devant la voiture.</summary>
    private void AddHalos(Node3D model, HeadlightsInfo head)
    {
        GradientTexture2D texture = new()
        {
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
            Gradient = new Gradient { Colors = [Colors.White, Colors.Black], Offsets = [0f, 1f] }
        };
        foreach (SpotLight3D spot in _spots)
        {
            Node3D anchor = (Node3D)spot.GetParent();
            Decal halo = new()
            {
                Name = "NightHeadlightHalo",
                Size = new Vector3(5f, 3f, 9f),
                TextureEmission = texture,
                EmissionEnergy = 0f,
                Modulate = _headColor,
                // Monde seulement : ni la voiture ni les autres voitures ne reçoivent le halo.
                CullMask = 1u,
                Position = anchor.Position + new Vector3(0f, 0.3f - anchor.Position.Y, -7f),
                Visible = false
            };
            model.AddChild(halo);
            _halos.Add(halo);
        }
    }

    /// <summary>Égalité relative sans plancher de Godot (les énergies de nuit valent 1e-5 à 1e-2).</summary>
    private static bool Same(float a, float b) => MathF.Abs(a - b) <= 1e-9f + 1e-3f * MathF.Max(MathF.Abs(a), MathF.Abs(b));

    /// <summary>Matériaux de lentille (phares, feux arrière, feu de pluie) : convertis par <see cref="VehicleSurfaceMaterials"/> ou propres à la voiture.</summary>
    private void CollectLenses(Node3D model)
    {
        Dictionary<string, int> roles = [];
        void Add(IReadOnlyList<string>? names, int role)
        {
            if (names is null) return;
            foreach (string name in names) roles[name] = roles.GetValueOrDefault(name) | role;
        }
        Add(_info.Headlights?.Lens, 1);
        Add(_info.Tail?.Lens, 2);
        Add(_info.Rain?.Lens, 4);
        if (roles.Count == 0) return;
        Dictionary<string, Lens> made = [];
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? active = instance.GetActiveMaterial(surface);
                if (active is null) continue;
                string name = active.ResourceName;
                if (active is ShaderMaterial && name.EndsWith("_CarSurface", StringComparison.Ordinal)) name = name[..^"_CarSurface".Length];
                if (!roles.TryGetValue(name, out int role)) continue;
                if (!made.TryGetValue(name, out Lens? lens))
                {
                    lens = new Lens { Roles = role };
                    if (active is ShaderMaterial shader) lens.Shader = shader;
                    else if (active is StandardMaterial3D standard)
                    {
                        lens.Standard = (StandardMaterial3D)standard.Duplicate();
                        lens.Standard.EmissionEnabled = true;
                        lens.Standard.Emission = Colors.Black;
                        lens.Standard.EmissionEnergyMultiplier = 0f;
                    }
                    else continue;
                    made[name] = lens;
                    _lenses.Add(lens);
                }
                if (lens.Standard is not null && active is StandardMaterial3D) instance.SetSurfaceOverrideMaterial(surface, lens.Standard);
            }
        }
    }

    /// <summary>
    /// Applique les feux d'une image. <paramref name="flags"/> : bits de <see cref="LampsView"/> ; <paramref name="emissiveScale"/> :
    /// <see cref="SkyView.EmissiveScale"/> ; <paramref name="shadow"/> : un seul projecteur projette une ombre (joueur, réglage actif).
    /// <paramref name="active"/> faux (mode 0 du ciel) : tout est éteint.
    /// </summary>
    public void Present(bool active, byte flags, float emissiveScale, bool shadow)
    {
        bool headlights = active && (flags & LampsView.Headlights) != 0;
        bool real = headlights && (flags & LampsView.RealLight) != 0;
        if (real != _realLightOn)
        {
            _realLightOn = real;
            foreach (SpotLight3D spot in _spots) spot.Visible = real;
        }
        if (_spots.Count > 0 && shadow != _shadowsApplied)
        {
            _shadowsApplied = shadow;
            _spots[0].ShadowEnabled = shadow;
        }
        bool halo = headlights && !real;
        float haloScale = halo ? emissiveScale : 0f;
        if (halo != _haloOn || !Same(haloScale, _haloScale))
        {
            _haloOn = halo;
            _haloScale = haloScale;
            foreach (Decal decal in _halos)
            {
                decal.Visible = halo;
                decal.EmissionEnergy = HaloEnergy * haloScale;
            }
        }

        float scale = active ? emissiveScale / LuxPerEnergy : 0f;
        float head = headlights ? HeadlightLensNits * scale : 0f;
        bool tailOn = active && (flags & LampsView.Tail) != 0;
        bool brake = active && (flags & LampsView.Brake) != 0;
        float tailNits = _info.Tail is { } tail ? (brake ? tail.BrakeLuminanceNits : tailOn ? tail.LuminanceNits : 0f) : 0f;
        float tailEnergy = tailNits * scale;
        float rainEnergy = active && (flags & LampsView.Rain) != 0 && _info.Rain is { } rain ? rain.LuminanceNits * scale : 0f;
        foreach (Lens lens in _lenses)
        {
            float energy = 0f;
            Color color = _tailColor;
            if ((lens.Roles & 1) != 0 && head > energy) { energy = head; color = _headColor; }
            if ((lens.Roles & 2) != 0 && tailEnergy > energy) { energy = tailEnergy; color = _tailColor; }
            if ((lens.Roles & 4) != 0 && rainEnergy > energy) { energy = rainEnergy; color = RainColor; }
            if (Same(energy, lens.LastEnergy) && color == lens.LastColor) continue;
            lens.LastEnergy = energy;
            lens.LastColor = color;
            if (lens.Standard is { } standard)
            {
                standard.Emission = color;
                standard.EmissionEnergyMultiplier = energy;
            }
            else if (lens.Shader is { } shader)
            {
                shader.SetShaderParameter("lens_emission", color);
                shader.SetShaderParameter("lens_energy", energy);
            }
        }
    }
}
