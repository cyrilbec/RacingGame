using System.Globalization;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Balancement léger des personnages (<see cref="TracksideBehaviorKind.PersonSway"/>) : décalage horizontal au shader, nul aux pieds, maximal à la tête, phase propre à
/// l'instance. Aucun squelette ni coût CPU ; la teinte d'instance varie les vêtements.
/// </summary>
internal static class TracksideSway
{
    private static string F(double value) => value.ToString("0.0###", CultureInfo.InvariantCulture);

    private static readonly string Code = $$"""
        shader_type spatial;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float amplitude = {{F(PresentationConstants.PersonSwayAmplitudeMeters)}};
        uniform float speed = {{F(PresentationConstants.PersonSwaySpeed)}};
        void vertex() {
            float k = clamp(VERTEX.y / {{F(PresentationConstants.PersonSwayHeightMeters)}}, 0.0, 1.0);
            float phase = TIME * speed + float(INSTANCE_ID) * {{F(PresentationConstants.PersonSwayPhasePerInstance)}};
            VERTEX.x += sin(phase) * amplitude * k * k;
            VERTEX.z += sin(phase * 0.7 + 1.3) * amplitude * 0.5 * k * k;
        }
        void fragment() {
            ALBEDO = texture(albedo_tex, UV).rgb * COLOR.rgb;
            ROUGHNESS = 0.8;
        }
        """;

    private static Shader? _shader;

    internal static ShaderMaterial Create(string library, string asset)
    {
        _shader ??= new Shader { Code = Code };
        ShaderMaterial material = new() { Shader = _shader, ResourceName = $"{asset}_body" };
        string texture = $"{library}/{asset}/{asset}_body_albedo.png";
        if (ResourceLoader.Exists(texture)) material.SetShaderParameter("albedo_tex", ResourceLoader.Load<Texture2D>(texture));
        return material;
    }
}
