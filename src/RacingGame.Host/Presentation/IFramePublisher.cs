namespace RacingGame.Host;

/// <summary>Publieur de présentation : complète <see cref="FrameView"/> après <c>FrameViewBuilder.Fill</c>, sur le thread principal, sans allocation.</summary>
internal interface IFramePublisher
{
    /// <summary>Changement d'essai : oublie l'état lissé.</summary>
    void Reset();

    void Publish(in FrameContext context, ref FrameView view);
}
