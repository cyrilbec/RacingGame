using RacingGame.Harness;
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

    [Fact(DisplayName = "contrat d'hôte : adaptateur natif (contrat seul, 61 exports, racine NativeAOT)")]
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

    [Fact(DisplayName = "contrat d'hôte : aucune exception sans plan (ReadElsewhere et NotRead)")]
    public void ContratHote_VerifyNoException() => ContratHoteScenarios.VerifyNoException();

    public static TheoryData<string> Clients => [.. ClientRegistry.All.Select(client => client.Name)];

    [Theory(DisplayName = "frontière : champs consommés ({0}) (chaque champ feuille de FrameView lu par son chemin depuis le bloc, hors NotRead)")]
    [MemberData(nameof(Clients))]
    public void Frontiere_VerifyFields(string client) => FrontiereClientScenarios.VerifyFields(ClientRegistry.All.Single(c => c.Name == client));

    [Theory(DisplayName = "frontière : couverture du contrat ({0}) (chaque export de rg_host.h et chaque option de session utilisés, hors catégories fermées et dérogations)")]
    [MemberData(nameof(Clients))]
    public void Frontiere_VerifyCouverture(string client) => FrontiereCouvertureScenarios.Verify(ClientRegistry.All.Single(c => c.Name == client));

    [Fact(DisplayName = "frontière : client Unreal sans règle (aucun jeton supprimé, aucun fichier de contenu lu par un script, JSON lu par les seuls fichiers admis ; Unreal, tools/unreal, tools/reference_client)")]
    public void FrontiereUnreal_VerifyNoRule() => FrontiereUnrealScenarios.VerifyNoRule();

    [Fact(DisplayName = "frontière : client Godot sans fichier de contenu (aucun nom de content/ hors liste admise, JSON lu par les seuls fichiers admis ; src/clients/RacingGame.Client.Godot hors jonctions de contenu)")]
    public void FrontiereGodot_VerifyNoContentFile() => FrontiereGodotScenarios.VerifyNoContentFile();

    [Fact(DisplayName = "frontière : aucun client ne cite l'autre (aucune source Unreal ne nomme un fichier ou un type de Godot, aucune source Godot un fichier ou un type d'Unreal ; auto-test sur des citations fictives)")]
    public void FrontiereDoublons_VerifyNoCrossCitation() => FrontiereDoublonsScenarios.VerifyNoCrossCitation();

    [Fact(DisplayName = "frontière : formules en double (aucun littéral numérique caractéristique commun aux deux clients ; auto-test sur l'ancienne loi de phase de la lune)")]
    public void FrontiereDoublons_VerifyDuplicateFormulas() => FrontiereDoublonsScenarios.VerifyDuplicateFormulas();

    [Fact(DisplayName = "frontière : table de densité de l'herbe (taille du shader Godot et du matériau Unreal = SceneConstants.GrassDensitySamples)")]
    public void FrontiereDoublons_VerifyGrassTableSize() => FrontiereDoublonsScenarios.VerifyGrassTableSize();

    [Fact(DisplayName = "frontière : particules (rendus des deux clients alimentés par ParticleSpawns seul ; témoin EjectionVelocity détecté)")]
    public void FrontiereParticules_Verify() => FrontiereParticulesScenarios.Verify();

    [Fact(DisplayName = "frontière : aucune exception transitoire (aucune valeur de table ne contient « transitoire », aucune table PendingPlan*)")]
    public void FrontiereVueCommune_VerifyNoTransient() => FrontiereVueCommuneScenarios.VerifyNoTransient();

    [Fact(DisplayName = "l'hôte calcule : Godot (aucune source ne cite un membre de IPresentationServices ni un service de menu)")]
    public void HoteCalcule_VerifyGodot() => HoteCalculeScenarios.VerifyGodot();

    [Fact(DisplayName = "l'hôte calcule : Unreal sans port (pendule, pilote, filet, mesure de pneu, table de signaux, sillage, herbe)")]
    public void HoteCalcule_VerifyUnreal() => HoteCalculeScenarios.VerifyUnreal();

    [Fact(DisplayName = "frontière : constantes de présentation (chaque constante lue par les deux clients, anciens noms absents)")]
    public void FrontiereConstantes_Verify() => FrontiereConstantesScenarios.Verify();

    [Fact(DisplayName = "frontière : champs lus par les deux clients (aucune exception de lecture lue par Unreal hors [hôte] et [contrat])")]
    public void FrontiereVueCommune_VerifyBothClients() => FrontiereVueCommuneScenarios.VerifyBothClients();

    [Fact(DisplayName = "frontière : Godot lit les réglages de vue par la vue (aucun jeton de lecture hors vue dans les sources de Godot)")]
    public void FrontiereVueCommune_VerifyGodotSettings() => FrontiereVueCommuneScenarios.VerifyGodotSettings();
}
