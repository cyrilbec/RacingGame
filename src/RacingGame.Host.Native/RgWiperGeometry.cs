using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_wiper_blade_geometry</c> (rg_host.h) : jumeau à plat de <see cref="WiperBladeGeometry"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgWiperBladeGeometry
{
    public Quaternion GlassFromBody;
    public Vector3 PivotBodyMeters;
}

[InlineArray(RgWiperGeometry.MaxBlades)]
internal struct RgWiperBlades
{
    private RgWiperBladeGeometry _first;
}

/// <summary>Miroir de <c>rg_wiper_geometry</c> (rg_host.h) : jumeau à plat de <see cref="WiperGeometry"/>, ISO 8855, m, repère de la caisse.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgWiperGeometry
{
    public const int MaxBlades = 4;
    /// <summary>Écart toléré du carré de la norme d'un quaternion à 1.</summary>
    private const float UnitTolerance = 1e-3f;

    public uint StructSize;
    public int BladeCount;
    public RgWiperBlades Blades;
    public Vector3 MotorBodyMeters;

    /// <summary>
    /// Géométrie de l'hôte ; <see cref="ArgumentException"/> si le nombre de balais n'est pas <paramref name="declared"/>
    /// (visual.wipers du joueur), si une valeur lue n'est pas finie ou si un quaternion n'est pas unitaire.
    /// </summary>
    public readonly WiperGeometry ToGeometry(int declared)
    {
        if (declared <= 0) throw new ArgumentException("le véhicule du joueur ne déclare aucun balai (visual.wipers).");
        if (BladeCount != declared || declared > MaxBlades) throw new ArgumentException($"blade_count {BladeCount} (attendu {declared}).");
        WiperBladeGeometry[] blades = new WiperBladeGeometry[declared];
        for (int i = 0; i < declared; i++)
        {
            RgWiperBladeGeometry blade = Blades[i];
            Finite(blade.PivotBodyMeters, "pivot_body_m");
            // Une norme non finie échoue aussi à la comparaison.
            if (!(MathF.Abs(blade.GlassFromBody.LengthSquared() - 1f) <= UnitTolerance))
                throw new ArgumentException($"glass_from_body du balai {i} non unitaire.");
            blades[i] = new WiperBladeGeometry(Quaternion.Normalize(blade.GlassFromBody), blade.PivotBodyMeters);
        }
        Finite(MotorBodyMeters, "motor_body_m");
        return new WiperGeometry(blades, MotorBodyMeters);
    }

    private static void Finite(Vector3 v, string name)
    {
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)) throw new ArgumentException($"{name} non fini.");
    }
}
