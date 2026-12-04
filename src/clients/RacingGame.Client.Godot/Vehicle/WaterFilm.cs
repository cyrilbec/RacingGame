using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Water film simulated on the GPU in the body UV space: two <see cref="SubViewport"/> in ping-pong, each running
/// <c>WaterFilmStep.gdshader</c> on the other's texture. The viewport read at a step is never the one written at that step.
/// </summary>
internal sealed class WaterFilm
{
    private const string ShaderPath = "res://Vehicle/WaterFilmStep.gdshader";
    private const float RainGain = 0.25f, FlowGain = 0.6f, MergeGain = 0.15f, MaxDt = 1f / 30f;
    private static readonly StringName UniformPrev = "prev_film", UniformAccel = "accel_mps2", UniformDt = "dt", UniformWet = "wet";
    private static readonly StringName UniformRain = "rain_gain", UniformFlow = "flow_gain", UniformMerge = "merge_gain", UniformClear = "clear_film";
    private static Shader? s_shader;

    private readonly SubViewport[] _viewports = new SubViewport[2];
    private readonly ShaderMaterial[] _materials = new ShaderMaterial[2];
    private int _write;
    private bool _cleared;

    private WaterFilm() { }

    /// <summary>Film of the previous step (the viewport written last).</summary>
    public ViewportTexture Texture => _viewports[1 - _write].GetTexture();

    public static WaterFilm Create(Node parent, int size = 256)
    {
        s_shader ??= GD.Load<Shader>(ShaderPath);
        WaterFilm film = new();
        for (int i = 0; i < 2; i++)
        {
            SubViewport viewport = new()
            {
                Name = $"WaterFilm{i}",
                Size = new Vector2I(size, size),
                TransparentBg = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                RenderTargetClearMode = SubViewport.ClearMode.Never,
                Disable3D = true,
            };
            ShaderMaterial material = new() { Shader = s_shader };
            material.SetShaderParameter(UniformRain, RainGain);
            material.SetShaderParameter(UniformFlow, FlowGain);
            material.SetShaderParameter(UniformMerge, MergeGain);
            ColorRect rect = new() { Size = new Vector2(size, size), Material = material, Color = Colors.White };
            viewport.AddChild(rect);
            parent.AddChild(viewport);
            film._viewports[i] = viewport;
            film._materials[i] = material;
        }
        film.Reset();
        return film;
    }

    /// <summary>One step per frame. <paramref name="accelMps2"/>: x lateral (right positive), y longitudinal (forward positive); <paramref name="wet"/> in [0, 1].</summary>
    public float Step(double dtSeconds, Vector2 accelMps2, float wet)
    {
        float dt = (float)Math.Clamp(dtSeconds, 0.0, MaxDt);
        float rain = Math.Clamp(wet, 0f, 1f);
        int read = 1 - _write;
        ShaderMaterial material = _materials[_write];
        material.SetShaderParameter(UniformPrev, _viewports[read].GetTexture());
        material.SetShaderParameter(UniformAccel, accelMps2);
        material.SetShaderParameter(UniformDt, dt);
        material.SetShaderParameter(UniformWet, rain);
        material.SetShaderParameter(UniformClear, !_cleared);
        _viewports[_write].RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _viewports[read].RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _cleared = true;
        _write = read;
        return rain;
    }

    /// <summary>Empties both viewports (new attempt): the next step writes an empty film.</summary>
    public void Reset()
    {
        _cleared = false;
        for (int i = 0; i < 2; i++)
        {
            _materials[i].SetShaderParameter(UniformClear, true);
            _viewports[i].RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        }
    }
}
