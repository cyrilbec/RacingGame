using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/ImpactAudioChecks.cs (plan 126).</summary>
public sealed class ImpactAudioTests
{
    [Fact(DisplayName = "suspension guidée : réponse de la caisse et de la roue identique à 400, 1 000 et 2 000 Hz")]
    public void SuspensionFrequence_Verify()
    {
        SuspensionFrequenceScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "butée de torsion : vitesse relative annulée par impulsions égales et opposées (poutre et pont rigide)")]
    public void SuspensionFrequence_VerifyTwistStop()
    {
        SuspensionFrequenceScenarios.VerifyTwistStop(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "rugosité de la route : profil de hauteur par le pneu et la suspension, sans énergie injectée, même réponse à 400 et 2 000 Hz")]
    public void SuspensionFrequence_VerifyRoadProfile()
    {
        SuspensionFrequenceScenarios.VerifyRoadProfile(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "contacts de caisse : roues dans l'enveloppe des sphères face à un mur, tous les véhicules")]
    public void CouvertureRoues_Verify()
    {
        CouvertureRouesScenarios.Verify(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "véhicule IndyCar : charge et cohérence des unités et de la géométrie des roues")]
    public void VehicleContract_VerifyIndyCarGeometry()
    {
        VehicleContractScenarios.VerifyIndyCarGeometry(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "véhicule IndyCar : banc des trois montes Firestone")]
    public void VehicleContract_VerifyIndyCarTires()
    {
        VehicleContractScenarios.VerifyIndyCarTires(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "modèle obligatoire : manifeste sans physicsModel refusé, VehicleSpecs sans modèle refusé par le solveur")]
    public void ModeleObligatoire_Verify()
    {
        ModeleObligatoireScenarios.Verify(TestPaths.Vehicles);
    }

    public static IEnumerable<object[]> ComponentCharacterization_VerifyCas() => ComponentCharacterizationScenarios.Variants.Select(variant => new object[] { variant.Name });

    [Theory(DisplayName = "Caractérisation des composants au bit près : {0}")]
    [MemberData(nameof(ComponentCharacterization_VerifyCas))]
    public void ComponentCharacterization_Verify(string variantName)
    {
        ComponentCharacterizationScenarios.Verify(TestPaths.Vehicles, variantName);
    }

    [Fact(DisplayName = "physique : V1 coin à l'équilibre : compression du pneu et du ressort (400, 1 000, 2 000 Hz)")]
    public void PhysiqueModele_V1()
    {
 PhysiqueAnalytique.V1(); PhysiqueModeleScenarios.V1Mesure(); 
    }

    [Fact(DisplayName = "physique : V3 énergie passive : (1 + (ω dt)²)^-10 à 1 000 et 2 000 Hz, jamais croissante")]
    public void PhysiqueModele_V3()
    {
 PhysiqueAnalytique.V3(); PhysiqueModeleScenarios.V3Mesure(); 
    }

    [Fact(DisplayName = "physique : V4 rebond et perte de contact : chute, impact, durée de contact, Fz ≥ 0, énergie non croissante")]
    public void PhysiqueModele_V4()
    {
 PhysiqueAnalytique.V4(); PhysiqueModeleScenarios.V4Mesure(); 
    }

    [Fact(DisplayName = "physique : V5 pompage et roulis : K_h = 175 kN/m, K_r = 226,8 kN/m")]
    public void PhysiqueModele_V5()
    {
 PhysiqueAnalytique.V5(); PhysiqueModeleScenarios.V5Mesure(); 
    }

    [Fact(DisplayName = "physique : V6 butée progressive : 1 625 N à 5 mm")]
    public void PhysiqueModele_V6()
    {
 PhysiqueAnalytique.V6(); PhysiqueModeleScenarios.V6Mesure(); 
    }

    [Fact(DisplayName = "physique : V7 appui aéro statique : 6 615 N, compression avant 8,505 mm")]
    public void PhysiqueModele_V7()
    {
 PhysiqueAnalytique.V7(); PhysiqueModeleScenarios.V7Mesure(); 
    }

    [Fact(DisplayName = "physique : V8 échelon de vitesse : l'effort aéro du pas n ne dépend pas de la pose du pas n")]
    public void PhysiqueModele_V8()
    {
        PhysiqueModeleScenarios.V8Mesure();
    }

    [Fact(DisplayName = "physique : K1 anti-plongée, frein outboard : 24,4 %")]
    public void PhysiqueModele_K1()
    {
 PhysiqueAnalytique.K1(); PhysiqueModeleScenarios.K1Mesure(); 
    }

    [Fact(DisplayName = "physique : K1b réaction à l'appui, frein inboard : somme des réactions = couple appliqué, pas de double comptage")]
    public void PhysiqueModele_K1b()
    {
        PhysiqueModeleScenarios.K1bMesure();
    }

    [Fact(DisplayName = "physique : T1 arrêt sous la limite statique : roues bloquées sur 6,72 %, e = 0,875 mm, dérive ≤ 10 mm sur 10 s")]
    public void PhysiqueModele_T1()
    {
 PhysiqueAnalytique.T1(); PhysiqueModeleScenarios.T1Mesure(); 
    }

    [Fact(DisplayName = "physique : T2 relaxation à vitesse de roulement : σ = 0,4 m, τ = 19,90 ms (400, 1 000, 2 000 Hz)")]
    public void PhysiqueModele_T2()
    {
 PhysiqueAnalytique.T2(); PhysiqueModeleScenarios.T2Mesure(); 
    }

    [Fact(DisplayName = "physique : T2b relaxation à l'arrêt : ressort, e = 0,988 mm")]
    public void PhysiqueModele_T2b()
    {
 PhysiqueAnalytique.T2b(); PhysiqueModeleScenarios.T2bMesure(); 
    }

    [Fact(DisplayName = "physique : T3 plan incliné : retenue à 0,9 μ, glissement à 1,1 μ au-dessus de la limite statique")]
    public void PhysiqueModele_T3()
    {
 PhysiqueAnalytique.T3(); PhysiqueModeleScenarios.T3Mesure(); 
    }

    [Fact(DisplayName = "physique : T4 compliance de direction : gain établi 0,7407 C_α, états δ et e séparés")]
    public void PhysiqueModele_T4()
    {
 PhysiqueAnalytique.T4(); PhysiqueModeleScenarios.T4Mesure(); 
    }

    [Fact(DisplayName = "physique : T5 freinage et braquage combinés : angle de la force 48,01° puis 53,13°, miroir gauche/droite")]
    public void PhysiqueModele_T5()
    {
 PhysiqueAnalytique.T5(); PhysiqueModeleScenarios.T5Mesure(); 
    }

    [Fact(DisplayName = "physique : T6 poussée de carrossage : 397,5 N vers l'intérieur du virage")]
    public void PhysiqueModele_T6()
    {
 PhysiqueAnalytique.T6(); PhysiqueModeleScenarios.T6Mesure(); 
    }

    [Fact(DisplayName = "physique : T7 couple colonne par travail virtuel : 15,28 puis 35,65 N·m, une contribution par effort, miroir")]
    public void PhysiqueModele_T7()
    {
 PhysiqueAnalytique.T7(); PhysiqueModeleScenarios.T7Mesure(); 
    }

    [Fact(DisplayName = "physique : T8 assistance de direction : T_bt = 10,067 N·m en au plus 2 itérations, sans assistance T_bt = T_col")]
    public void PhysiqueModele_T8()
    {
 PhysiqueAnalytique.T8(); PhysiqueModeleScenarios.T8Mesure(); 
    }

    [Fact(DisplayName = "physique : T9 torsion à l'arrêt : M_ψ sature à 127,2 N·m")]
    public void PhysiqueModele_T9()
    {
 PhysiqueAnalytique.T9(); PhysiqueModeleScenarios.T9Mesure(); 
    }

    [Fact(DisplayName = "physique : T10 raideurs dérivées : a = 0,0852 m, C_α = 99,98 kN/rad, t_0 = 28,40 mm")]
    public void PhysiqueModele_T10()
    {
 PhysiqueAnalytique.T10(); PhysiqueModeleScenarios.T10Mesure(); 
    }

    [Fact(DisplayName = "physique : banc pneu historique : E1 courbes Fy(α) et X(κ) de la brosse, pente, pic, miroir, forces combinées")]
    public void PhysiqueModele_BancPneuHistorique()
    {
        PhysiqueModeleScenarios.BancPneuHistorique();
    }

    [Fact(DisplayName = "physique : banc pneu nouveau : E1 brosse à carcasse, échelon de dérive à 10 et 30 m/s, carrossage, charge ; E7 torsion")]
    public void PhysiqueModele_BancPneuNouveau()
    {
        PhysiqueModeleScenarios.BancPneuNouveau();
    }

    [Fact(DisplayName = "parc : trains pushrod/pullrod : rapport de levier 0,68 et raideur à la roue 36 992 N/m")]
    public void Parc_TrainsPushrod_TR1()
    {
        ParcCouverture.Reference(ParcAnalytique.TR1, ParcTrains.TR1);
    }

    [Fact(DisplayName = "parc : trains MacPherson : rapport de levier cos 12° et raideur à la roue 143,5 kN/m")]
    public void Parc_TrainsMacpherson_TR2()
    {
        ParcCouverture.Reference(ParcAnalytique.TR2, ParcTrains.TR2);
    }

    [Fact(DisplayName = "parc : trains anti-cabrage : 29,5 % en traction arrière à 3°")]
    public void Parc_TrainsAnti_TR4()
    {
        ParcCouverture.Reference(ParcAnalytique.TR4, ParcTrains.TR4);
    }

    [Fact(DisplayName = "parc : trains effort de levage : 300 N pour 6 000 N de poussée et 80 mm de centre de roulis")]
    public void Parc_TrainsEffort_TR5()
    {
        ParcCouverture.Reference(ParcAnalytique.TR5, ParcTrains.TR5);
    }

    [Fact(DisplayName = "parc : trains amortisseur asymétrique basse/haute vitesse : 330 N en compression et 660 N en détente à 0,2 m/s")]
    public void Parc_TrainsAmortisseur_TR6()
    {
        ParcCouverture.Reference(ParcAnalytique.TR6, ParcTrains.TR6);
    }

    [Fact(DisplayName = "parc : liés poutre torsion : 200 N par roue en sens opposés, 0 N à débattements égaux")]
    public void Parc_LiésPoutre_K2()
    {
        ParcCouverture.Reference(ParcAnalytique.K2, ParcLies.K2);
    }

    [Fact(DisplayName = "parc : liés Panhard incliné : centre de roulis 0,31 m, déplacement latéral 2,5 mm par ±50 mm")]
    public void Parc_LiésPanhard_K3()
    {
        ParcCouverture.Reference(ParcAnalytique.K3, ParcLies.K3);
    }

    [Fact(DisplayName = "parc : liés compatibilité du débattement : |q_G − q_D| plafonné à 25 mm par impulsion")]
    public void Parc_LiésCompatibilité_KL1()
    {
        ParcCouverture.Reference(ParcAnalytique.KL1, ParcLies.KL1);
    }

    [Fact(DisplayName = "parc : surfaces aquaplanage : v_on 27,27 m/s, h_eff 0,8 mm (pluie) et 2,0 mm (slick), facteurs 0,575 et 0,6")]
    public void Parc_SurfacesAquaplanage_P5()
    {
        ParcCouverture.Reference(ParcAnalytique.P5, ParcSurfaces.P5);
    }

    [Fact(DisplayName = "parc : surfaces pluie à film variable : h_eff croissant, résultat égal au sec à film nul")]
    public void Parc_SurfacesPluie_SU2()
    {
        ParcCouverture.Reference(ParcAnalytique.SU2, ParcSurfaces.SU2);
    }

    [Fact(DisplayName = "parc : surfaces sol meuble : Janosi 46,87 kPa, Bekker 83,7 mm, traînée de compactage 1 195 N")]
    public void Parc_SurfacesSol_P6()
    {
        ParcCouverture.Reference(ParcAnalytique.P6, ParcSurfaces.P6);
    }

    [Fact(DisplayName = "parc : surfaces catalogue : herbe, terre, gravier, sable, neige et glace distincts (neige et glace dépendantes de la température)")]
    public void Parc_SurfacesCatalogue()
    {
        ParcCouverture.SurfaceCatalogue();
    }

    [Fact(DisplayName = "parc : surfaces neige et glace : coefficient dans les bornes de la littérature, croissant vers le froid")]
    public void Parc_SurfacesNeige()
    {
        ParcSurfaces.SnowIce();
    }
}
