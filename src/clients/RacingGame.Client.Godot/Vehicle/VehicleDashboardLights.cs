using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;
using RacingGame.Host.Presentation;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Writes the emission of a model's dashboard LEDs from the pure <see cref="IDashboardLights"/>.
/// Nodes come from vehicle.json; nothing here is specific to a model. Each LED owns duplicated materials.
/// </summary>
internal sealed class VehicleDashboardLights
{
    private readonly IDashboardLights _engine;
    private readonly Led[] _leds;

    private VehicleDashboardLights(IDashboardLights engine, Led[] leds, IReadOnlyList<string> missing)
    {
        _engine = engine;
        _leds = leds;
        MissingNodes = missing;
    }

    /// <summary>Configured node paths that did not resolve to a mesh in the model.</summary>
    public IReadOnlyList<string> MissingNodes { get; }
    public int LedCount => _leds.Length;

    /// <summary>Distinct emissive materials of an LED, for diagnostics and tests.</summary>
    public IReadOnlyList<BaseMaterial3D> MaterialsOf(int led) => _leds[led].Materials;
    public IReadOnlyList<string> Nodes => _engine.Nodes;

    public static VehicleDashboardLights? Create(Node3D model, DashboardLightsConfiguration? configuration)
    {
        if (configuration is null) return null;
        IDashboardLights engine = ClientHost.Presentation.CreateDashboardLights(configuration);
        List<string> missing = [];
        Led[] leds = new Led[engine.Nodes.Count];
        for (int i = 0; i < leds.Length; i++)
        {
            leds[i] = new Led();
            Node3D? node = model.GetNodeOrNull<Node3D>(engine.Nodes[i]);
            if (node is null)
            {
                missing.Add(engine.Nodes[i]);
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
            if (leds[i].Materials.Count == 0) missing.Add(engine.Nodes[i]);
        }
        return new VehicleDashboardLights(engine, leds, missing);
    }

    public void Reset() => _engine.Reset();

    /// <param name="timeSeconds">Real time, so that blinking does not depend on the frame rate.</param>
    public void Present(in DashboardView dashboard, double timeSeconds)
    {
        ReadOnlySpan<LedState> states = _engine.Update(dashboard.Values, dashboard.AvailableMask, timeSeconds);
        for (int i = 0; i < _leds.Length; i++)
        {
            Led led = _leds[i];
            LedState state = states[i];
            if (led.Written && led.Last.Lit == state.Lit && led.Last.Intensity == state.Intensity &&
                led.Last.R == state.R && led.Last.G == state.G && led.Last.B == state.B)
                continue;
            led.Last = state;
            led.Written = true;
            Color color = new(state.R, state.G, state.B);
            foreach (BaseMaterial3D material in led.Materials)
            {
                material.Emission = color;
                material.EmissionEnergyMultiplier = state.Intensity;
            }
        }
    }

    private sealed class Led
    {
        public readonly List<BaseMaterial3D> Materials = [];
        public LedState Last;
        public bool Written;
    }
}
