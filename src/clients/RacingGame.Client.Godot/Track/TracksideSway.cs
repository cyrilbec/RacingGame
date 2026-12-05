using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Balancement léger des personnages (<c>person_*</c>) : décalage horizontal au shader, nul aux pieds, maximal à la tête, phase propre à
/// l'instance. Aucun squelette ni coût CPU ; la teinte d'instance varie les vêtements.
/// </summary>
internal static class TracksideSway
{
    internal const string Prefix = "person_";

    private const string Code = """
        shader_type spatial;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float amplitude = 0.025;
        uniform float speed = 1.4;
        void vertex() {
            float k = clamp(VERTEX.y / 1.6, 0.0, 1.0);
            float phase = TIME * speed + float(INSTANCE_ID) * 1.7;
            VERTEX.x += sin(phase) * amplitude * k * k;
            VERTEX.z += sin(phase * 0.7 + 1.3) * amplitude * 0.5 * k * k;
        }
        void fragment() {
            ALBEDO = texture(albedo_tex, UV).rgb * COLOR.rgb;
            ROUGHNESS = 0.8;
        }
        """;

    private static Shader? _shader;

    internal static bool Applies(string asset) => asset.StartsWith(Prefix, System.StringComparison.Ordinal);

    internal static ShaderMaterial Create(string library, string asset)
    {
        _shader ??= new Shader { Code = Code };
        ShaderMaterial material = new() { Shader = _shader, ResourceName = $"{asset}_body" };
        string texture = $"{library}/{asset}/{asset}_body_albedo.png";
        if (ResourceLoader.Exists(texture)) material.SetShaderParameter("albedo_tex", ResourceLoader.Load<Texture2D>(texture));
        return material;
    }
}
