using RacingGame.Controls;
using RacingGame.Physics.Setup;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Page « Réglages » côté hôte : options <c>setup.*</c>, application au lancement, refus en ligne.</summary>
public sealed class ReglagesGarageTests
{
    [Fact(DisplayName = "réglages de garage : Origine verrouillée, copie réglable, résolution à la création, refus en ligne")]
    public void Options_et_resolution()
    {
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-garage-"));
        string user = Directory.CreateDirectory(Path.Combine(root, "godot")).FullName;
        try
        {
            DirectoryHostContent content = new(GameHostScenarios.FindClientRoot(), user);
            OptionCatalog catalog = OptionCatalog.Open(content);
            catalog.Set("session.vehicle", OptionValue.Of("mercedes_amg_gt3"));
            string value = "setup.value.springFrontNPerMm";
            Assert.True(catalog.GetState(value).Visible);
            Assert.False(catalog.GetState("setup.value.heaveSpringFrontNPerMm").Visible);
            Assert.False(catalog.GetState(value).Enabled);
            Assert.Equal(OptionSetStatus.Rejected, catalog.Set(value, OptionValue.Of(220)).Status);

            catalog.Set("setup.name", OptionValue.Of("Sec"));
            catalog.Set("setup.saveAs", OptionValue.Of(true));
            Assert.Equal("Sec", catalog.GetState("setup.profile").Value.Choice);
            Assert.Equal(OptionSetStatus.Applied, catalog.Set(value, OptionValue.Of(220)).Status);
            Assert.Equal(OptionSetStatus.Clamped, catalog.Set(value, OptionValue.Of(9999)).Status);
            catalog.Set(value, OptionValue.Of(220));

            string stage = catalog.GetState("session.stage").Value.Choice!;
            VehicleSetup setup = OptionCatalog.ResolveSetup(content, "mercedes_amg_gt3", stage, replay: false, MultiplayerMode.None);
            Assert.Equal(220, setup.Values["springFrontNPerMm"]);
            Assert.True(OptionCatalog.ResolveSetup(content, "mercedes_amg_gt3", stage, replay: false, MultiplayerMode.Join).IsOrigin);
            Assert.True(OptionCatalog.ResolveSetup(content, "mercedes_amg_gt3", stage, replay: true, MultiplayerMode.None).IsOrigin);

            catalog.Set("session.multiplayer", OptionValue.Of("heberger"));
            Assert.False(catalog.GetState(value).Enabled);
            Assert.Contains("origine", catalog.GetState("setup.status").Value.Choice!, StringComparison.Ordinal);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
