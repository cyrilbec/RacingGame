using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Facteurs d'une saison par essence, 0 à 255 pour 0 à 1, indexés par le rang de l'essence dans <c>vegetation/species.json</c>.</summary>
[InlineArray(SeasonView.MaxSpecies)]
public struct SeasonFactors
{
    private byte _element0;
}

/// <summary>
/// Saison de la végétation (version 20). Mode 0 (végétation d'aujourd'hui) : <see cref="Leaf"/> à 255, les autres à 0,
/// <see cref="GrassGreen01"/> à 1. Mode 1 : calculé une fois par jour local de <see cref="SkyView.LocalDayNumber"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SeasonView
{
    /// <summary>Nombre d'essences portées par chaque tableau.</summary>
    public const int MaxSpecies = 32;
    /// <summary>0 = végétation d'aujourd'hui, 1 = selon la date.</summary>
    public byte Mode;
    /// <summary>Verdure de l'herbe, 0 à 1 ; mode 0 : 1.</summary>
    public float GrassGreen01;
    /// <summary>Feuillage ; mode 0 : 255.</summary>
    public SeasonFactors Leaf;
    /// <summary>Couleurs d'automne ; mode 0 : 0.</summary>
    public SeasonFactors Autumn;
    /// <summary>Floraison ; mode 0 : 0.</summary>
    public SeasonFactors Bloom;
    /// <summary>Poussée de printemps ; mode 0 : 0.</summary>
    public SeasonFactors SpringFlush;
}
