namespace RacingGame.Host.Features;

/// <summary>Recopie les textures des effets dans les tampons de l'hôte, après <see cref="EffectsPublisher"/> et avant les particules.</summary>
internal sealed class EffectsTexturesFeature(EffectsPublisher effects, HostBuffers buffers) : IHostFeature
{
    public string Name => "effects-textures";

    public void Publish(in FrameContext context, ref FrameView view) => effects.CopyTextures(buffers);
}
