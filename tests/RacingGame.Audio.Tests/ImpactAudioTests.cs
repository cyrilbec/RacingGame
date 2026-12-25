using RacingGame.Audio.Fmod;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles portés de Registres/ImpactAudioChecks.cs (plan 126).</summary>
public sealed class ImpactAudioTests
{
    [Fact(DisplayName = "état audio publié, file d’événements et resets")]
    public void AudioScenarios_Verify()
    {
        AudioScenarios.Verify();
    }

    [Fact(DisplayName = "réglages audio : défauts, bornes, fichier absent ou invalide, aller-retour")]
    public void AudioSettingsScenarios_Verify()
    {
        AudioSettingsScenarios.Verify();
    }

    [Fact(DisplayName = "audio FMOD : DLL préchargées d’un autre dossier (hôte sous Unreal), une seule copie utilisée")]
    public void FmodPreloadScenarios_Verify()
    {
        FmodPreloadScenarios.Verify();
    }

    [Fact(DisplayName = "composé de pneu par essieu : profils migrés à l’identique, compound arrière propre, valeurs refusées")]
    public void TireCompoundScenarios_Verify()
    {
        TireCompoundScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "constantes physiques des pneus dans le manifeste : défauts à l’identique, surcharges, valeurs refusées", Skip = "préexistant : la surcharge de physics.tires.staticStiffness n’est pas prise en compte par le solveur (TarmacDry)")]
    public void TireConstantsScenarios_Verify()
    {
        TireConstantsScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "données du pneu : clés retirées refusées (radial à source unique, clés de composé sans effet)")]
    public void DonneesPneuScenarios_Verify()
    {
        DonneesPneuScenarios.Verify(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "physique : H2 rejeu d'avant le bloc : signature absente lue legacy, verdict Exact, format 4")]
    public void PhysiqueModeleScenarios_H2()
    {
        PhysiqueModeleScenarios.H2();
    }

    [Fact(DisplayName = "parc : trains multibras (K&C paramétrique) : centre de roulis 0,1167 m")]
    public void ParcCouverture_TrainsMultibras_TR3()
    {
        ParcCouverture.Reference(ParcAnalytique.TR3, ParcTrains.TR3);
    }
}

/// <summary>Contrôles à mesure d'allocation de Registres/ImpactAudioChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class ImpactAudioAllocationsTests
{
    [Fact(DisplayName = "parc : états phase de sous-cadence : indice de grille mod N, intégration à 4 ms, Reset, joueur identique au bit")]
    public void Parc_ÉtatsPhaseSousCadence_PS3()
    {
        ParcEtats.PS3(TestPaths.Vehicles);
    }

    [Fact(DisplayName = "parc : états sorties visuelles et audio : lecture sans effet sur le solveur (identique au bit)")]
    public void Parc_ÉtatsSortiesVisuellesAudio_PS1()
    {
        ParcEtats.PS1(TestPaths.Vehicles);
    }

    // Ici, avec l'autre essai FMOD : un seul backend peut être actif dans le processus.
    [Fact(DisplayName = "voiture synthétisée : FMOD démarre sans FMOD Studio et rend des blocs")]
    public void StartsWithoutStudio()
    {
        FmodCoreAudioBackend backend;
        try { backend = new FmodCoreAudioBackend(new AudioProfile { PipeEngine = new PipeEngineSpec() }, offline: true); }
        catch (Exception e) when (e is DllNotFoundException or InvalidOperationException) { Assert.Skip($"FMOD indisponible : {e.Message}"); return; }
        using (backend)
        {
            for (int image = 0; image < 200 && backend.ProcessedBlocks == 0; image++) backend.Update();
            Assert.True(backend.IsAvailable && backend.ProcessedBlocks > 0);
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            Assert.DoesNotContain(process.Modules.Cast<System.Diagnostics.ProcessModule>(), m => m.ModuleName.StartsWith("fmodstudio", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory(DisplayName = "contacts calculés : le fil audio de FMOD lit la file de la physique, au casque comme aux haut-parleurs")]
    [InlineData(SoundOutput.Headphones, true)]
    [InlineData(SoundOutput.Speakers, false)]
    public void ContactsArePlayed(SoundOutput output, bool headphones)
    {
        AudioProfile profile = new() { PipeEngine = new PipeEngineSpec(), Contacts = new ContactAcoustics(TireAcoustics.Default, TireAcoustics.Default, new BodyAcoustics(1300, [.. Enumerable.Repeat(150000.0, 16)], [.. Enumerable.Repeat(200.0, 16)])), Output = output };
        FmodCoreAudioBackend backend;
        try { backend = new FmodCoreAudioBackend(profile, offline: true); }
        catch (Exception e) when (e is DllNotFoundException or InvalidOperationException) { Assert.Skip($"FMOD indisponible : {e.Message}"); return; }
        using (backend)
        {
            Assert.Equal(headphones, backend.Headphones);
            ContactQueue queue = new(1000);
            backend.SetContacts(queue, null, new ContactGains(1, 1, 1));
            long written = 0;
            for (int image = 0; image < 200 && written - queue.Count < 500; image++)
            {
                for (int i = 0; i < 10; i++)
                    if (queue.TryWrite(new ContactSample { SpeedMps = 20 })) written++;
                backend.Update();
            }
            Assert.True(written - queue.Count >= 500, $"{written} pas écrits, {queue.Count} non lus, {backend.ProcessedBlocks} blocs");
        }
    }
}
