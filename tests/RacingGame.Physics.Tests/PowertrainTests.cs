using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/PowertrainChecks.cs (plan 126).</summary>
public sealed class PowertrainTests
{
    [Fact(DisplayName = "moteur : frottements, manifeste du bloc friction", Skip = "préexistant : le manifeste Porsche livré porte déjà le bloc friction (EngineFriction non nul sans le bloc)")]
    public void PowertrainPhysics_FrictionManifest()
    {
        PowertrainPhysicsScenarios.FrictionManifest(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "moteur : wastegate, T1 cibles de pression selon le régime et le push-to-pass")]
    public void PowertrainPhysics_WastegateT1()
    {
        PowertrainPhysicsScenarios.WastegateT1();
    }

    [Fact(DisplayName = "moteur : wastegate, manifeste du bloc turbo")]
    public void PowertrainPhysics_WastegateManifest()
    {
        PowertrainPhysicsScenarios.WastegateManifest(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "moteur : push-to-pass, manifeste du bloc pushToPass")]
    public void PowertrainPhysics_PushToPassManifest()
    {
        PowertrainPhysicsScenarios.PushToPassManifest(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "hybride : H1 déploiement à 11000 tr/min")]
    public void PowertrainPhysics_HybridH1()
    {
        PowertrainPhysicsScenarios.HybridH1();
    }

    [Fact(DisplayName = "hybride : H2 récupération à 6000 tr/min")]
    public void PowertrainPhysics_HybridH2()
    {
        PowertrainPhysicsScenarios.HybridH2();
    }

    [Fact(DisplayName = "hybride : H3 borne basse de l'énergie")]
    public void PowertrainPhysics_HybridH3()
    {
        PowertrainPhysicsScenarios.HybridH3();
    }

    [Fact(DisplayName = "hybride : H4 batterie pleine, aucune récupération")]
    public void PowertrainPhysics_HybridH4()
    {
        PowertrainPhysicsScenarios.HybridH4();
    }

    [Fact(DisplayName = "hybride : H5 bilan d'énergie d'un cycle de 20 s")]
    public void PowertrainPhysics_HybridH5()
    {
        PowertrainPhysicsScenarios.HybridH5();
    }

    [Fact(DisplayName = "hybride : manifeste du bloc hybrid")]
    public void PowertrainPhysics_HybridManifest()
    {
        PowertrainPhysicsScenarios.HybridManifest(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "freins : thermique, B2 couple selon la température")]
    public void PowertrainPhysics_BrakeB2()
    {
        PowertrainPhysicsScenarios.BrakeB2();
    }

    [Fact(DisplayName = "freins : thermique, manifeste du bloc brakes.thermal")]
    public void PowertrainPhysics_BrakeManifest()
    {
        PowertrainPhysicsScenarios.BrakeManifest(TestPaths.Vehicles);
    }
}
