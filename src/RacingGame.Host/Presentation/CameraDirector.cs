namespace RacingGame.Host;

/// <summary>Plan 68 : publieur vide, rempli par un prompt suivant.</summary>
internal sealed class CameraDirector : IFramePublisher
{
    /// <summary>Option <c>HostOptions.ReplayCameras</c> : caméras de rejeu actives.</summary>
    internal bool Enabled { get; set; }

    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view) { }
}
