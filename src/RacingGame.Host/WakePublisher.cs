using RacingGame.Host.Features;
namespace RacingGame.Host;

/// <summary>
/// Écrit <see cref="FrameView.Wake"/> : voitures qui soufflent la végétation (<see cref="WakeSelector"/>), appelé après la caméra et les
/// gerbes dont il lit les positions et les vitesses. Aucun état, aucune allocation.
/// </summary>
internal sealed class WakePublisher : IHostFeature, IResettableFeature
{
    public string Name => "wake";

    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view) => view.Wake.Count = WakeSelector.Select(in view, view.Wake.Cars);
}
