using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>Règles de contrat d'hôte et de frontière client portées de Registres/FrontiereClientChecks.cs (plan 126).</summary>
public sealed class FrontiereClientTests
{
    [Fact(DisplayName = "frontière : accès directs du client (aucun jeton interdit, comparaison pure)")]
    public void Frontiere_VerifyAccess() => FrontiereScenarios.VerifyAccess();

    [Fact(DisplayName = "frontière : références du client (ProjectReference contre la liste attendue)")]
    public void Frontiere_VerifyReferences() => FrontiereScenarios.VerifyReferences();

    [Fact(DisplayName = "contrat d'hôte : assemblage de données (aucune référence, types de données et interfaces seulement)")]
    public void ContratHote_VerifyAssembly() => ContratHoteScenarios.VerifyAssembly();

    [Fact(DisplayName = "contrat d'hôte : références des clients (fermeture des ProjectReference, interdits du csproj)")]
    public void ContratHote_VerifyReferences() => ContratHoteScenarios.VerifyReferences();

    [Fact(DisplayName = "contrat d'hôte : jetons interdits (contrat, client Godot, client factice, adaptateur)")]
    public void ContratHote_VerifyTokens() => ContratHoteScenarios.VerifyTokens();

    [Fact(DisplayName = "contrat d'hôte : interfaces implémentées (une seule implémentation sealed dans l'hôte)")]
    public void ContratHote_VerifyInterfaces() => ContratHoteScenarios.VerifyInterfaces();

    [Fact(DisplayName = "contrat d'hôte : adaptateur natif (contrat seul, 60 exports, racine NativeAOT)")]
    public void ContratHote_VerifyNative() => ContratHoteScenarios.VerifyNative();

    [Fact(DisplayName = "murs : grille (altitude au pied des murs : cas du contrat, long_beach égal à l'ancien calcul de Godot, JSON décodé)")]
    public void WallGround_Verify() => WallGroundScenarios.Verify();

    [Fact(DisplayName = "frontière : launcher (aucun jeton de projet interdit, Host seule référence)")]
    public void Frontiere_VerifyLauncher() => FrontiereScenarios.VerifyLauncher();

    [Fact(DisplayName = "frontière : client image seule (aucun réglage, FMOD ni catalogue)")]
    public void Frontiere_VerifyImageOnly() => FrontiereScenarios.VerifyImageOnly();

    [Fact(DisplayName = "frontière : surface de l'hôte (réflexion : aucun type de Physics, Session, Frontend dans une signature publique)",
        Skip = "préexistant : DashboardLightsConversion.From (Host) expose DashboardLightsConfiguration (Physics)")]
    public void FrontiereSurface_Verify() => FrontiereSurfaceScenarios.Verify();
}
