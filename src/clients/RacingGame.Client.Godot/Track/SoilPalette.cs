using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Teinte des sols meubles du circuit chargé, mesurée sur ses textures (<see cref="StageMaterials.ApplySoil"/>) :
/// les projections prennent la couleur du sol réellement affiché. À défaut, une teinte par type de surface.
/// </summary>
internal static class SoilPalette
{
    private static readonly Dictionary<HostSurfaceKind, Color> Measured = [];

    public static void Clear() => Measured.Clear();

    public static void Register(HostSurfaceKind kind, Color color) => Measured[kind] = color;

    public static Color For(HostSurfaceKind kind) => Measured.TryGetValue(kind, out Color color) ? color : kind switch
    {
        HostSurfaceKind.Sand => new Color(0.84f, 0.73f, 0.54f),
        HostSurfaceKind.Gravel => new Color(0.58f, 0.56f, 0.53f),
        HostSurfaceKind.Dirt => new Color(0.55f, 0.44f, 0.32f),
        HostSurfaceKind.Grass => new Color(0.40f, 0.38f, 0.26f),
        _ => new Color(0.6f, 0.6f, 0.6f)
    };
}
