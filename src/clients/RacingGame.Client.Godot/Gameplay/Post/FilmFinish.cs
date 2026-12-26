using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Vignette et grain : calque -1, dessiné après la 3D, FSR2 et le tonemapping, sous le HUD (calque 1).
/// Pas de compositeur : un <c>ColorRect</c> plein écran lit l'écran.
/// </summary>
internal sealed partial class FilmFinish : CanvasLayer
{
    private static readonly StringName FrameName = "frame";

    private const float DefaultVignette = 0.15f; // défaut de l'uniforme ci-dessous

    private const string Code = """
        shader_type canvas_item;
        uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_nearest;
        uniform float grain_size = 1.0;
        uniform float frame = 0.0;
        uniform float vignette = 0.15;

        float hash(vec2 p) {
            return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
        }

        void fragment() {
            vec3 c = texture(screen_tex, SCREEN_UV).rgb;
            float r = distance(SCREEN_UV, vec2(0.5)) / 0.7071;
            c *= 1.0 - vignette * smoothstep(0.45, 1.0, r);
            float lum = dot(c, vec3(0.2126, 0.7152, 0.0722));
            float n = hash(SCREEN_UV * (1.0 / SCREEN_PIXEL_SIZE) * grain_size + vec2(frame));
            c += (n - 0.5) * 0.025 * 4.0 * lum * (1.0 - lum);
            COLOR = vec4(clamp(c, 0.0, 1.0), 1.0);
        }
        """;

    private ShaderMaterial? _material;
    private float _frame;

    public FilmFinish()
    {
        Name = "FilmFinish";
        Layer = -1;
    }

    public override void _Ready()
    {
        _material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        ApplyVignette();
        ColorRect rect = new() { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(rect);
    }

    /// <summary>Vignettage du circuit, valeur du shader à défaut.</summary>
    internal void ApplyVignette() => _material?.SetShaderParameter("vignette", StageLook.Vignette ?? DefaultVignette);

    public override void _Process(double delta)
    {
        // Le grain change à chaque image ; modulo pour garder la précision du hachage.
        _frame = (_frame + 1f) % 4096f;
        _material?.SetShaderParameter(FrameName, _frame);
    }
}
