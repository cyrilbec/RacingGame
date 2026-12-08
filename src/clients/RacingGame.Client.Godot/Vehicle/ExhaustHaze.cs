using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Air chaud des échappements (plan 85) : quad billboard 0,35 m x 0,6 m, 0,1 m derrière le nœud <c>Exhaust</c>,
/// dont le shader décale l'image par un bruit animé. Intensité k = clamp(0,25 + 0,75 x accélérateur, 0, 1), nulle moteur arrêté ou à l'arrêt.
/// </summary>
internal sealed partial class ExhaustHaze : MeshInstance3D
{
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://Vehicle/exhaust_haze.gdshader") };
    private bool _enabled;
    private float _strength;

    public ExhaustHaze()
    {
        Name = "ExhaustHaze";
        Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.6f) };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        // Derrière le nœud : +Z local du modèle Godot (même côté que la flamme de retour).
        Position = new Vector3(0f, 0f, 0.1f);
        Visible = false;
    }

    /// <summary>Intensité k selon l'accélérateur (0 à 1), le régime (tr/min) et la vitesse (m/s).</summary>
    public static float Compute(float throttle01, float rpm, float speedMps)
    {
        if (!(rpm > 0f) || !(speedMps > 0f)) return 0f;
        float t = float.IsFinite(throttle01) ? throttle01 : 0f;
        return Math.Clamp(0.25f + 0.75f * t, 0f, 1f);
    }

    /// <summary>Réglage <c>ExhaustHaze</c> : 0 coupé, 1 actif.</summary>
    public void Set(int value)
    {
        _enabled = value > 0;
        Apply();
    }

    /// <summary>Intensité courante (0 si coupé).</summary>
    public float Strength => _enabled ? _strength : 0f;

    /// <summary>Met à jour l'intensité depuis les données de la vue.</summary>
    public void Present(float throttle01, float rpm, float speedMps)
    {
        _strength = Compute(throttle01, rpm, speedMps);
        Apply();
    }

    private void Apply()
    {
        _material.SetShaderParameter("strength", Strength);
        Visible = Strength > 0f;
    }
}
