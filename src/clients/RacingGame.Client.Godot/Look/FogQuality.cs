using Godot;

namespace RacingGame.Client.Godot;

/// <summary>Qualité du brouillard volumétrique et rayons de soleil (plan 85). L'interrupteur `VolumetricFog` garde la main : coupé, ni brouillard ni rayons.</summary>
internal sealed partial class FogQuality : RefCounted
{
    private static readonly int[] Sizes = [64, 96, 128, 160];

    /// <summary>Résolution des tranches (size) et profondeur (depth) du volume pour un choix 0 à 3.</summary>
    public int Size(int quality) => Sizes[Math.Clamp(quality, 0, Sizes.Length - 1)];

    public void ApplyQuality(int quality)
    {
        int n = Size(quality);
        RenderingServer.EnvironmentSetVolumetricFogVolumeSize(n, n);
    }

    /// <summary>`shafts` : 0 coupés, 1 actifs (énergie 1.6 du soleil dans le brouillard, diffusion vers l'avant).</summary>
    public void ApplyShafts(global::Godot.Environment env, DirectionalLight3D sun, int shafts, bool fogEnabled)
    {
        bool on = shafts > 0 && fogEnabled;
        sun.LightVolumetricFogEnergy = on ? 1.6f : 0f;
        if (shafts == 1) env.VolumetricFogAnisotropy = 0.6f;
    }
}
