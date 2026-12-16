using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/TerrainWildlifeChecks.cs (plan 126).</summary>
public sealed class TerrainWildlifeTests
{
    [Fact(DisplayName = "eau sur la piste : température saisonnière (évaporation, chronologie)")]
    public void SeasonTemperatureScenarios_Verify()
    {
        SeasonTemperatureScenarios.Verify();
    }

    [Fact(DisplayName = "oiseaux : envol (voiture à 55 m/s, x entre -85 et -65 m, tous en vol après stagger + 0,2 s)")]
    public void BirdScenarios_Envol()
    {
        BirdScenarios.Envol();
    }

    [Fact(DisplayName = "oiseaux : passages à y = -100 (ni alerte ni envol) et y = -15 (alerte sans envol)")]
    public void BirdScenarios_Passages()
    {
        BirdScenarios.Passages();
    }

    [Fact(DisplayName = "oiseaux : fuite (1,5 s après l'envol, chaque oiseau au-delà de son point)")]
    public void BirdScenarios_Fuite()
    {
        BirdScenarios.Fuite();
    }

    [Fact(DisplayName = "oiseaux : vent (déplacement moyen selon x plus faible avec 8 m/s de vent)")]
    public void BirdScenarios_Vent()
    {
        BirdScenarios.Vent();
    }

    [Fact(DisplayName = "oiseaux : retour (Calm avant calmMax + 25 s, points à 0,05 m, avec et sans alternate)")]
    public void BirdScenarios_Retour()
    {
        BirdScenarios.Retour();
    }

    [Fact(DisplayName = "oiseaux : accoutumance (3 envols de 60 s d'intervalle, h entre 0,3 et 0,6)")]
    public void BirdScenarios_Accoutumance()
    {
        BirdScenarios.Accoutumance();
    }

    [Fact(DisplayName = "oiseaux : continuité (aucun saut > 0,4 m en 1/120 s, second passage à l'atterrissage compris)")]
    public void BirdScenarios_Continuite()
    {
        BirdScenarios.Continuite();
    }

    [Fact(DisplayName = "oiseaux : déterminisme (bit à bit ; Evaluate et point de vue sans effet)")]
    public void BirdScenarios_Determinisme()
    {
        BirdScenarios.Determinisme();
    }

    [Fact(DisplayName = "oiseaux : densité Few et pluie à 90 %")]
    public void BirdScenarios_DensiteEtPluie()
    {
        BirdScenarios.DensiteEtPluie();
    }

    [Fact(DisplayName = "oiseaux : vol plané (toujours en vol, rayon et altitude)")]
    public void BirdScenarios_VolPlane()
    {
        BirdScenarios.VolPlane();
    }

    [Fact(DisplayName = "oiseaux : désactivés (None : ni file, ni publieur, tampon 0, vue identique au bit)")]
    public void OiseauxHoteScenarios_Desactives()
    {
        OiseauxHoteScenarios.Desactives();
    }

    [Fact(DisplayName = "oiseaux : circuits (cinq circuits : espèces de la recette, modèles, publication)")]
    public void OiseauxHoteScenarios_Circuits()
    {
        OiseauxHoteScenarios.Circuits();
    }

    [Fact(DisplayName = "oiseaux : rejeu (30, 60 et 144 Hz : mêmes envols aux mêmes instants)")]
    public void OiseauxHoteScenarios_Rejeu()
    {
        OiseauxHoteScenarios.Rejeu();
    }

    [Fact(DisplayName = "oiseaux : vent (vent de la météo transmis à Step)")]
    public void OiseauxHoteScenarios_Vent()
    {
        OiseauxHoteScenarios.Vent();
    }
}

/// <summary>Contrôles portés de Registres/TerrainWildlifeChecks.cs qui lisent les allocations (plan 126).</summary>
[Collection("Allocations")]
public sealed class TerrainWildlifeAllocationsTests
{
    [Fact(DisplayName = "oiseaux : hôte (Sebring publie, Lod selon la distance, 0 allocation par Tick)")]
    public void OiseauxHoteScenarios_Hote()
    {
        OiseauxHoteScenarios.Hote();
    }
}
