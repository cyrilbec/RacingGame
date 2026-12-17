using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Water film simulated on the GPU in the body UV space: two <see cref="SubViewport"/> in ping-pong, each running
/// <c>WaterFilmStep.gdshader</c> on the other's texture. The viewport read at a step is never the one written at that step.
/// </summary>
internal sealed class WaterFilm
{
    private const string ShaderPath = "res://Vehicle/WaterFilmStep.gdshader";
    private static readonly StringName UniformPrev = "prev_film", UniformAccel = "accel_mps2", UniformDt = "dt", UniformWet = "wet";
    private static readonly StringName UniformRain = "rain_gain", UniformFlow = "flow_gain", UniformMerge = "merge_gain", UniformClear = "clear_film";
    private static Shader? s_shader;

    private readonly SubViewport[] _viewports = new SubViewport[2];
    private readonly ViewportTexture[] _textures = new ViewportTexture[2];
    private readonly ShaderMaterial[] _materials = new ShaderMaterial[2];
    // Variants of the two textures made once: converting the object at every step would allocate a native-variant owner.
    private readonly Variant[] _textureVariants = new Variant[2];
    private int _write;

    private WaterFilm() { }

    /// <summary>Film of the previous step (the viewport written last).</summary>
    public ViewportTexture Texture => _textures[1 - _write];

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
            ColorRect rect = new() { Size = new Vector2(size, size), Material = material, Color = Colors.White };
            viewport.AddChild(rect);
            parent.AddChild(viewport);
            film._viewports[i] = viewport;
            film._materials[i] = material;
            film._textures[i] = viewport.GetTexture();
            film._textureVariants[i] = Variant.From(film._textures[i]);
        }
        film.Reset();
        return film;
    }

    /// <summary>One step per frame, parameters read from the published view.</summary>
    public void Step(in WaterFilmView film)
    {
        int read = 1 - _write;
        ShaderMaterial material = _materials[_write];
        material.SetShaderParameter(UniformPrev, _textureVariants[read]);
        material.SetShaderParameter(UniformAccel, new Vector2(film.AccelXMps2, film.AccelYMps2));
        material.SetShaderParameter(UniformDt, film.Dt);
        material.SetShaderParameter(UniformWet, film.Wet);
        material.SetShaderParameter(UniformRain, film.RainGain);
        material.SetShaderParameter(UniformFlow, film.FlowGain);
        material.SetShaderParameter(UniformMerge, film.MergeGain);
        material.SetShaderParameter(UniformClear, film.ClearFilm > 0.5f);
        _viewports[_write].RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _viewports[read].RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _write = read;
    }

    /// <summary>Empties both viewports (new attempt): the next step writes an empty film.</summary>
    public void Reset()
    {
        for (int i = 0; i < 2; i++)
        {
            _materials[i].SetShaderParameter(UniformClear, true);
            _viewports[i].RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        }
    }
}
