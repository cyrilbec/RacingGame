using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Planning de rafraîchissement décidé par l'hôte (<see cref="FrameView.RenderSchedule"/>, version 26) : garde la dernière vue reçue.
/// <see cref="ProbeDue"/> commande le redessin du cube de reflet de la carrosserie ; le client ne compte plus les images.
/// </summary>
internal static class RenderScheduleState
{
    internal static uint Frame { get; private set; }
    internal static bool MirrorsDue { get; private set; }
    internal static bool ProbeDue { get; private set; }

    internal static void Present(in RenderScheduleView view)
    {
        Frame = view.Frame;
        MirrorsDue = view.MirrorsDue != 0;
        ProbeDue = view.ProbeDue != 0;
    }
}
