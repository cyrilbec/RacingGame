using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Drapeau animé par le vent : matériau <c>flag_pole_flag</c> de la bibliothèque d'ambiance. L'ondulation se fait au shader
/// (aucun coût CPU) ; son amplitude suit la coordonnée u du maillage (0 au mât, 1 au bord libre), la phase dépend de l'instance.
/// </summary>
internal static class TracksideFlag
{
    internal const string Asset = "flag_pole", MaterialName = "flag_pole_flag";

    private const string Code = """
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float amplitude = 0.14;
        uniform float speed = 4.0;
        uniform float wavelength = 0.8;
        void vertex() {
            float k = clamp(UV.x, 0.0, 1.0);
            float phase = VERTEX.x / wavelength * 6.2832 - TIME * speed + float(INSTANCE_ID) * 0.7 + VERTEX.y * 1.3;
            VERTEX.z += sin(phase) * amplitude * k;
            VERTEX.y -= k * k * 0.04;
            NORMAL = normalize(vec3(-cos(phase) * amplitude * k * 6.2832 / wavelength, 0.0, 1.0));
        }
        void fragment() {
            ALBEDO = texture(albedo_tex, UV).rgb * COLOR.rgb;
            ROUGHNESS = 0.8;
        }
        """;

    private static Shader? _shader;

    internal static ShaderMaterial Create(string library)
    {
        _shader ??= new Shader { Code = Code };
        ShaderMaterial material = new() { Shader = _shader, ResourceName = MaterialName };
        string texture = $"{library}/{Asset}/{MaterialName}_albedo.png";
        if (ResourceLoader.Exists(texture)) material.SetShaderParameter("albedo_tex", ResourceLoader.Load<Texture2D>(texture));
        return material;
    }

    /// <summary>
    /// Copie du maillage importé sans ses LOD automatiques (<c>meshes/generate_lods</c>) : le drapeau est plan, l'erreur de simplification
    /// est quasi nulle (0,0001), le GPU dessine donc presque toujours le LOD réduit, qui perd les sommets intérieurs et donc l'ondulation.
    /// </summary>
    internal static ArrayMesh WithoutLods(ArrayMesh source)
    {
        ArrayMesh mesh = new();
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), source.SurfaceGetArrays(s));
            mesh.SurfaceSetName(s, source.SurfaceGetName(s));
            mesh.SurfaceSetMaterial(s, source.SurfaceGetMaterial(s));
        }
        return mesh;
    }
}
