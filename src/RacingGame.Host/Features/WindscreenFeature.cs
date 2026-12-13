using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Features;

/// <summary>
/// Eau du pare-brise : un pas par image sur le tampon décrit par le client (<see cref="HostCommands.SetWindscreen"/>) ; sans tampon, rien.
/// Ne publie aucun champ de <see cref="FrameView"/> : le tampon est lu par <c>rg_host_windscreen_water</c>.
/// </summary>
internal sealed class WindscreenFeature(VehicleBodyMotion motion) : IHostFeature, IResettableFeature
{
    /// <summary>Tampon d'eau, posé quand le client décrit sa vitre ; null avant.</summary>
    internal WindscreenBuffer? Buffer { get; set; }

    public string Name => "windscreen";

    public void Reset() => Buffer?.Reset();

    public void Publish(in FrameContext context, ref FrameView view) =>
        Buffer?.Step(Math.Clamp(context.AdvancedSeconds, 0f, .1f), view.Weather.RainRateMmPerHour, view.WindscreenSprayKgPerM2PerS, in view.Wipers, motion);
}
