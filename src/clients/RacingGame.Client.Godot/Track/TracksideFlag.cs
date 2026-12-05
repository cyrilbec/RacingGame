using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Drapeau animé par le vent : matériau <c>flag_pole_flag</c> de la bibliothèque d'ambiance. L'ondulation se fait au shader
/// (aucun coût CPU) ; son amplitude suit la coordonnée u du maillage (0 au mât, 1 au bord libre). Deux ondes remontent du mât
/// vers le bord libre : battement (0,25 m, longueur d'onde 3 m, 1,1 Hz), visible même sur les niveaux grossiers, et plis (0,08 m,
/// 0,8 m, 2,5 Hz) ; le bord libre se relève et retombe, une rafale lente module le tout. Phase propre à chaque mât (position).
/// L'ancienne onde seule (0,14 m, 0,64 Hz) bougeait trop peu pour se voir à plus de quelques mètres.
/// </summary>
internal static class TracksideFlag
{
    internal const string Asset = "flag_pole", MaterialName = "flag_pole_flag";

    /// <summary>Écart maximal du tissu à sa position de repos (battement + plis + relèvement), marge comprise.</summary>
    private const float MaxSwayMeters = 0.4f;

    private const string Code = """
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float flap = 0.25;
        uniform float flap_speed = 7.0;
        uniform float flap_wavelength = 3.0;
        uniform float ripple = 0.08;
        uniform float ripple_speed = 16.0;
        uniform float ripple_wavelength = 0.8;
        uniform float flag_length = 1.5;
        void vertex() {
            float k = clamp(UV.x, 0.0, 1.0);
            vec3 origin = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
            float seed = origin.x * 0.73 + origin.z * 1.37 + float(INSTANCE_ID) * 1.7;
            float gust = 0.75 + 0.25 * sin(TIME * 0.7 + seed);
            float w1 = 6.2832 / flap_wavelength;
            float w2 = 6.2832 / ripple_wavelength;
            float p1 = VERTEX.x * w1 - TIME * flap_speed + seed;
            float p2 = VERTEX.x * w2 - TIME * ripple_speed + VERTEX.y * 1.3 + seed * 2.3;
            float a1 = flap * gust;
            float a2 = ripple * gust;
            float z = a1 * sin(p1) + a2 * sin(p2);
            float dzdx = z / flag_length + k * (a1 * w1 * cos(p1) + a2 * w2 * cos(p2));
            float dzdy = k * a2 * 1.3 * cos(p2);
            VERTEX.z += z * k;
            VERTEX.y += (0.25 * a1 * sin(p1 + 1.2) - 0.04 * k) * k;
            NORMAL = normalize(vec3(-dzdx, -dzdy, 1.0));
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
    /// Boîte englobante élargie de <see cref="MaxSwayMeters"/> : le tissu déplacé au shader n'est pas coupé au bord de l'écran ni des ombres.
    /// </summary>
    internal static ArrayMesh AnimatedCopy(ArrayMesh source)
    {
        ArrayMesh mesh = new();
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), source.SurfaceGetArrays(s));
            mesh.SurfaceSetName(s, source.SurfaceGetName(s));
            mesh.SurfaceSetMaterial(s, source.SurfaceGetMaterial(s));
        }
        mesh.CustomAabb = mesh.GetAabb().Grow(MaxSwayMeters);
        return mesh;
    }
}
