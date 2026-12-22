using RacingGame.Physics.Setup;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Controls.Tests;

/// <summary>Réglages nommés par voiture et par circuit : « Origine » réservé, aller-retour disque, suppression, fichier trop récent.</summary>
public sealed class ReglagesGarageStoreTests
{
    private static string NewDirectory() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-setups-"))).FullName;

    [Fact(DisplayName = "réglages de garage : aller-retour disque par voiture et par circuit, Origine non modifiable")]
    public void Aller_retour_et_origine_reservee()
    {
        string directory = NewDirectory();
        try
        {
            VehicleSetupLibrary library = new();
            VehicleSetup setup = VehicleSetup.Origin.With("springFrontNPerMm", 210).With("camberFrontDeg", -3);
            Assert.False(library.Save("auto", "sebring", "origine", setup));
            Assert.False(library.Save("auto", "sebring", "  ", setup));
            Assert.True(library.Save("auto", "sebring", "  Sec   rapide ", setup));
            new VehicleSetupStore(directory).Save(library);
            VehicleSetupLibrary loaded = new VehicleSetupStore(directory).Load().Library!;
            Assert.Equal("Sec rapide", loaded.SelectedName("auto", "sebring"));
            Assert.Equal(210, loaded.Selected("auto", "sebring").Values["springFrontNPerMm"]);
            Assert.True(loaded.Selected("auto", "autre").IsOrigin);
            Assert.True(loaded.Selected("autre", "sebring").IsOrigin);
            Assert.True(loaded.Delete("auto", "sebring", "SEC RAPIDE"));
            Assert.Equal(VehicleSetupLibrary.OriginName, loaded.SelectedName("auto", "sebring"));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact(DisplayName = "réglages de garage : fichier corrompu récupéré depuis la copie, fichier trop récent refusé")]
    public void Copie_de_secours_et_version()
    {
        string directory = NewDirectory();
        try
        {
            VehicleSetupStore store = new(directory);
            VehicleSetupLibrary library = new();
            library.Save("auto", "sebring", "A", VehicleSetup.Origin.With("rearWingPercent", 95));
            store.Save(library);
            library.Save("auto", "sebring", "B", VehicleSetup.Origin);
            store.Save(library);
            File.WriteAllText(Path.Combine(directory, VehicleSetupStore.FileName), "{ pas du json");
            VehicleSetupLoadResult recovered = store.Load();
            Assert.NotNull(recovered.Library);
            Assert.NotNull(recovered.Warning);
            File.WriteAllText(Path.Combine(directory, VehicleSetupStore.FileName), "{ \"version\": 99, \"vehicles\": {} }");
            File.Delete(Path.Combine(directory, VehicleSetupStore.FileName + ".bak"));
            Assert.Throws<InvalidDataException>(() => store.Save(new VehicleSetupLibrary()));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
