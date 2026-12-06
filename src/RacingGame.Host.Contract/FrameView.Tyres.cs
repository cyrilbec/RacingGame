using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TireShapeView
{
    public byte Enabled;
    public float Radial, Lateral, Longitudinal, GroundInclinationRad, BulgeFactor, CosInfluence;
    public ProfilePoints9 Side;
    public ProfilePoints9 Section;
    /// <summary>Géométrie du pneu portée par Side et Section (m) : mesurée sur le maillage, sinon générique (TireHudProfile.DefaultGeometry).</summary>
    public float OuterRadiusMeters, HalfWidthMeters;
    /// <summary>TireHudProfile.GroundDepth à l'abscisse -1,1 x HalfWidthMeters puis +1,1 x HalfWidthMeters : la ligne de sol du HUD.</summary>
    public float GroundDepthNegativeMeters, GroundDepthPositiveMeters;
    /// <summary>Rayon de jante (m) de la géométrie portée par Side et Section ; sert à la déformation (rho &lt;= Rb), version 13.</summary>
    public float RimRadiusMeters;
}

/// <summary>Masses cumulées en kg, jamais interpolées.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TireEmissionView
{
    public double RubberSmokeKg, SteamKg, WaterSprayKg, SoilDustKg, SoilDebrisKg;
    /// <summary>m/s, repère moteur.</summary>
    public Vector3 EjectionVelocity;
    /// <summary><see cref="HostSurfaceKind"/>.</summary>
    public int Surface;
}

/// <summary>Jumelle de SurfaceType.</summary>
public enum HostSurfaceKind
{
    TarmacDry = 0, TarmacWet = 1, Grass = 2, Gravel = 3, Sand = 4, Dirt = 5, Curb = 6
}

[InlineArray(4)]
public struct TireShapes4
{
    private TireShapeView _element0;
}

[InlineArray(4)]
public struct TireEmissions4
{
    private TireEmissionView _element0;
}

[InlineArray(96)]
public struct TireCells96
{
    private Vector2 _element0;
}

[InlineArray(9)]
public struct ProfilePoints9
{
    private Vector2 _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TyresView
{
    public Vector4 TemperatureC, PressureBar, Wear01, BrakeDiscTemperatureC, OptimalTemperatureC, FlatSpotDepthMm;
    /// <summary>Bit 0 TemperatureC, 1 PressureBar, 2 Wear01, 3 BrakeDiscTemperatureC, 4 Cells et OptimalTemperatureC, 5 FlatSpotDepthMm, 6 Shapes, 7 Emissions.</summary>
    public byte Presence;
    public TireCells96 Cells;
    public TireShapes4 Shapes;
    public TireEmissions4 Emissions;
    public int AeroCount;
    public Vector4 AeroOpenings;
}
