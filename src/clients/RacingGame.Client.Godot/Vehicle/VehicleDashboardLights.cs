using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Writes the emission of a model's dashboard LEDs from the states the host publishes (<c>FrameView.DashScreen.Lights</c>).
/// Nodes come from the vehicle description, same order; nothing here is specific to a model. Each LED owns duplicated materials.
/// </summary>
internal sealed class VehicleDashboardLights
{
    private readonly Led[] _leds;

    private VehicleDashboardLights(IReadOnlyList<string> nodes, Led[] leds, IReadOnlyList<string> missing)
    {
        Nodes = nodes;
        _leds = leds;
        MissingNodes = missing;
    }

    /// <summary>Configured node paths that did not resolve to a mesh in the model.</summary>
    public IReadOnlyList<string> MissingNodes { get; }
    public int LedCount => _leds.Length;

    /// <summary>Distinct emissive materials of an LED, for diagnostics and tests.</summary>
    public IReadOnlyList<BaseMaterial3D> MaterialsOf(int led) => _leds[led].Materials;
    public IReadOnlyList<string> Nodes { get; }

    public static VehicleDashboardLights? Create(Node3D model, IReadOnlyList<string> nodes)
    {
        if (nodes.Count == 0) return null;
        List<string> missing = [];
        Led[] leds = new Led[nodes.Count];
        for (int i = 0; i < leds.Length; i++)
        {
            leds[i] = new Led();
            Node3D? node = model.GetNodeOrNull<Node3D>(nodes[i]);
            if (node is null)
            {
                missing.Add(nodes[i]);
                continue;
            }
            IEnumerable<Node> candidates = node.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(node);
            foreach (Node candidate in candidates)
            {
                if (candidate is not MeshInstance3D { Mesh: { } mesh } instance) continue;
                for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                {
                    if (instance.GetActiveMaterial(surface) is not BaseMaterial3D source) continue;
                    BaseMaterial3D material = (BaseMaterial3D)source.Duplicate();
                    // The imported LED material may be alpha-blended with a texture whose alpha mask is (nearly) zero over
                    // some LEDs: they stay invisible even when emissive. The LED is driven by emission alone.
                    if (material.Transparency != BaseMaterial3D.TransparencyEnum.Disabled && material.AlbedoTexture is not null)
                    {
                        material.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                        material.AlbedoTexture = null;
                        material.AlbedoColor = new Color(0.04f, 0.04f, 0.04f);
                    }
                    material.EmissionEnabled = true;
                    material.Emission = Colors.Black;
                    material.EmissionEnergyMultiplier = 0f;
                    instance.SetSurfaceOverrideMaterial(surface, material);
                    leds[i].Materials.Add(material);
                }
            }
            if (leds[i].Materials.Count == 0) missing.Add(nodes[i]);
        }
        return new VehicleDashboardLights(nodes, leds, missing);
    }

    private float _emissiveScale = 1f;

    /// <summary>Gain of the night (EmissiveScale x nightDim); 1 in daytime. A change rewrites every LED at the next <see cref="Present"/>.</summary>
    public void SetEmissiveScale(float scale)
    {
        if (scale == _emissiveScale) return;
        _emissiveScale = scale;
        foreach (Led led in _leds) led.Written = false;
    }

    public void Present(in DashboardScreenView screen)
    {
        int count = Math.Min(_leds.Length, screen.LightCount);
        for (int i = 0; i < count; i++)
        {
            Led led = _leds[i];
            DashLedView state = screen.Lights[i];
            if (led.Written && led.Last.Lit == state.Lit && led.Last.Intensity == state.Intensity &&
                led.Last.R == state.R && led.Last.G == state.G && led.Last.B == state.B)
                continue;
            led.Last = state;
            led.Written = true;
            Color color = new(state.R, state.G, state.B);
            foreach (BaseMaterial3D material in led.Materials)
            {
                material.Emission = color;
                material.EmissionEnergyMultiplier = state.Intensity * _emissiveScale;
            }
        }
    }

    private sealed class Led
    {
        public readonly List<BaseMaterial3D> Materials = [];
        public DashLedView Last;
        public bool Written;
    }
}
