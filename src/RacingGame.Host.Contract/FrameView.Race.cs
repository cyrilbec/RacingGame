using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Lignes de la tour du classement de course (<see cref="RaceHudView.StandingsLines"/>).</summary>
[InlineArray(10)]
public struct RaceStandingLines
{
    private Utf8Text32 _element0;
}

/// <summary>
/// Statut de course et textes du HUD (version 27), composés par l'hôte (<c>RaceHudComposer</c>) ; les clients ne font que les dessiner.
/// Tout est à zéro en partie libre et pendant un rejeu.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct RaceHudView
{
    /// <summary>1 : course en cours.</summary>
    public byte Visible;
    /// <summary>1 : feux de départ affichés ; <see cref="LightsOn"/> (0 à 5) feux allumés.</summary>
    public byte LightsVisible, LightsOn;
    /// <summary>« P3/9 ».</summary>
    public Utf8Text16 Position;
    /// <summary>« Tour 2/5 » ou « Arrivée ».</summary>
    public Utf8Text16 Lap;
    /// <summary>« Devant +1,2 s » ; vide en tête ou avant le départ.</summary>
    public Utf8Text32 GapAhead;
    /// <summary>« Pénalités +5 s · limites 2/3 » ; vide sans pénalité ni avertissement.</summary>
    public Utf8Text64 Penalty;
    /// <summary>Bandeau de course (drapeau, avertissement, pénalité, arrivée) et sa couleur.</summary>
    public Utf8Text64 Banner;
    public HudColor BannerColor;
    public byte BannerVisible;
    /// <summary>Tour du classement : affichée si <see cref="StandingsVisible"/> ; <see cref="StandingsCount"/> lignes (10 au plus) ;
    /// <see cref="StandingsHighlight"/> = indice de la ligne du joueur, 255 si absente.</summary>
    public byte StandingsVisible, StandingsCount, StandingsHighlight;
    public RaceStandingLines StandingsLines;
}
