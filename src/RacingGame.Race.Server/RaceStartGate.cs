namespace RacingGame.Race.Server;

/// <summary>Barrière de départ : propriété du directeur, vraie à l'extinction des feux ; les IA en course restent retenues tant qu'elle est fausse.</summary>
public sealed class RaceStartGate
{
    public bool Released { get; internal set; }
}
