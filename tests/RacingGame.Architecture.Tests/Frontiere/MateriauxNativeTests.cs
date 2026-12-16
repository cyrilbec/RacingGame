using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>Règles de frontière des matériaux portées de Registres/MateriauxNativeChecks.cs (plan 126).</summary>
public sealed class MateriauxNativeTests
{
    [Fact(DisplayName = "frontière : Godot ne lit pas materials_look.json (jetons hors liste justifiée, chaque propriété de Roles et Values lue par Godot)")]
    public void FrontiereMateriaux_VerifyGodotDoesNotRead() => FrontiereMateriauxScenarios.VerifyGodotDoesNotRead();

    [Fact(DisplayName = "frontière : rôles de la description (listes égales aux anciennes expressions de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)")]
    public void FrontiereMateriaux_VerifyRoles() => FrontiereMateriauxScenarios.VerifyRoles();

    [Fact(DisplayName = "frontière : valeurs de la description (champs égaux aux valeurs de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)")]
    public void FrontiereMateriaux_VerifyValues() => FrontiereMateriauxScenarios.VerifyValues();

    [Fact(DisplayName = "frontière : Unreal ne lit pas materials_look.json (tools/unreal/*.py)")]
    public void FrontiereMateriaux_VerifyUnrealReads() => FrontiereMateriauxScenarios.VerifyUnrealReads();

    [Fact(DisplayName = "frontière : scène de véhicule : données de model.tscn pour Unreal (dimensions cibles, groupe de volant, transformations des nœuds ; valeurs en dur, chaque voiture)")]
    public void FrontiereSceneVehicule_Verify() => FrontiereSceneVehiculeScenarios.Verify();
}
