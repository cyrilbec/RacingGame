namespace RacingGame.Host.Features;

/// <summary>Module de fonctionnalité de l'hôte : complète <see cref="FrameView"/> après <c>FrameViewBuilder.Fill</c>, sur le thread principal, sans allocation.</summary>
internal interface IHostFeature
{
    /// <summary>Identifiant stable, en minuscules.</summary>
    string Name { get; }

    void Publish(in FrameContext context, ref FrameView view);
}

/// <summary>Module qui oublie son état lissé au changement d'essai.</summary>
internal interface IResettableFeature
{
    void Reset();
}

/// <summary>Champs de premier niveau de <see cref="FrameView"/> écrits par un module (<c>nameof</c>).</summary>
internal interface IFeatureBlocks
{
    ReadOnlySpan<string> Writes { get; }
}
