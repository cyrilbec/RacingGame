namespace RacingGame.Host;

/// <summary>Table des apparences des particules, indexée par <see cref="ParticleKind"/> (plan 81, <c>contrat-apparences.md</c>) ; vide jusqu'au prompt 04.</summary>
internal static class ParticleLooks
{
    private static readonly ParticleLookView[] Rows = [];

    public static ReadOnlySpan<ParticleLookView> All => Rows;
}
