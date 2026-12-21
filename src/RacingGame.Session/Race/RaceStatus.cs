using RacingGame.Race.Protocol;
using System.Runtime.InteropServices;

namespace RacingGame.Session.Race;

/// <summary>
/// Statut de la course tel que la session le publie à chaque pas : copie du dernier classement reçu et dernières marques des événements du
/// joueur. <see cref="Active"/> reste faux en partie libre ; aucun autre champ ne change alors.
/// </summary>
public struct RaceStatus
{
    /// <summary>Un classement a été reçu depuis le dernier <see cref="RaceStatusTracker.Reset"/>.</summary>
    public bool Active;
    public RacePhase Phase;
    /// <summary>Feux allumés, de 0 à 5.</summary>
    public byte LightsOn;
    /// <summary><see cref="RaceFlags"/> du joueur.</summary>
    public byte LocalFlags;
    public short TotalLaps;
    public byte Count;
    /// <summary>Pas du serveur auquel le classement a été publié.</summary>
    public long Step;
    /// <summary>Pas du damier, -1 avant.</summary>
    public long ChequeredStep;
    public StandingsEntries Entries;
    /// <summary>Pas du dernier avertissement du joueur, -1 avant.</summary>
    public long LastWarningStep;
    /// <summary>Pas de la dernière pénalité du joueur, -1 avant.</summary>
    public long LastPenaltyStep;
    /// <summary>0 aucune, 1 départ anticipé, 2 limites de piste.</summary>
    public byte LastPenaltyKind;
    /// <summary>Pas de l'extinction des feux, -1 avant.</summary>
    public long GreenStep;
    /// <summary>Ordre d'arrivée du joueur, 0 avant l'arrivée.</summary>
    public byte PlayerFinishOrder;

    /// <summary>État de départ : rien reçu, aucune marque.</summary>
    public static RaceStatus Initial => new() { ChequeredStep = -1, LastWarningStep = -1, LastPenaltyStep = -1, GreenStep = -1 };

    /// <summary>Mêmes valeurs ; seules les <see cref="Count"/> premières lignes comptent (l'égalité native ne convient pas au tableau en ligne).</summary>
    public readonly bool SameAs(in RaceStatus other)
    {
        if (Active != other.Active || Phase != other.Phase || LightsOn != other.LightsOn || LocalFlags != other.LocalFlags ||
            TotalLaps != other.TotalLaps || Count != other.Count || Step != other.Step || ChequeredStep != other.ChequeredStep ||
            LastWarningStep != other.LastWarningStep || LastPenaltyStep != other.LastPenaltyStep ||
            LastPenaltyKind != other.LastPenaltyKind || GreenStep != other.GreenStep || PlayerFinishOrder != other.PlayerFinishOrder)
            return false;
        ReadOnlySpan<StandingsEntry> mine = Entries, theirs = other.Entries;
        int n = Math.Min((int)Count, mine.Length);
        return MemoryMarshal.AsBytes(mine[..n]).SequenceEqual(MemoryMarshal.AsBytes(theirs[..n]));
    }
}
