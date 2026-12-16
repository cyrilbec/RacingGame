using System.Globalization;
using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class FichierTests : IDisposable
{
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rgref-"));

    public FichierTests() => Directory.CreateDirectory(_dossier);

    public void Dispose() => Directory.Delete(_dossier, true);

    private static ReferenceTrace Exemple() => new("exemple", "course d'essai", 100, 20,
    [
        new ReferenceChannel("speed_mps", "m/s", 0.02, 0.001, [0, 1.0 / 3.0, Math.PI, -1e-300, 123456789.12345678]),
        new ReferenceChannel("gear", "-", 0, 0, [1, 1, 2, 2, 3]),
    ]);

    [Fact]
    public void Aller_retour_egal_au_bit()
    {
        string chemin = Path.Combine(_dossier, "a.rgref");
        var attendu = Exemple();
        ReferenceFile.Write(chemin, attendu);
        var lu = ReferenceFile.Read(chemin);
        Assert.Equal(attendu.Id, lu.Id);
        Assert.Equal(attendu.Description, lu.Description);
        Assert.Equal(attendu.Hz, lu.Hz);
        Assert.Equal(attendu.SampleHz, lu.SampleHz);
        Assert.Equal(attendu.Channels.Length, lu.Channels.Length);
        for (int c = 0; c < attendu.Channels.Length; c++)
        {
            Assert.Equal(attendu.Channels[c].Name, lu.Channels[c].Name);
            Assert.Equal(attendu.Channels[c].Unit, lu.Channels[c].Unit);
            Assert.Equal(attendu.Channels[c].Abs, lu.Channels[c].Abs);
            Assert.Equal(attendu.Channels[c].Rel, lu.Channels[c].Rel);
            Assert.Equal(
                attendu.Channels[c].Values.Select(BitConverter.DoubleToInt64Bits),
                lu.Channels[c].Values.Select(BitConverter.DoubleToInt64Bits));
        }
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    public void Octets_identiques_quelle_que_soit_la_culture(string culture)
    {
        string invariant = Path.Combine(_dossier, "inv.rgref");
        string autre = Path.Combine(_dossier, "autre.rgref");
        var avant = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            ReferenceFile.Write(invariant, Exemple());
            Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
            ReferenceFile.Write(autre, Exemple());
            Assert.Equal(File.ReadAllBytes(invariant), File.ReadAllBytes(autre));
            Assert.Equal(ReferenceFile.Sha256(invariant), ReferenceFile.Sha256(autre));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = avant;
        }
    }

    [Fact]
    public void Fichier_en_utf8_sans_bom_et_lf()
    {
        string chemin = Path.Combine(_dossier, "b.rgref");
        ReferenceFile.Write(chemin, Exemple());
        byte[] octets = File.ReadAllBytes(chemin);
        Assert.False(octets.Length >= 3 && octets[0] == 0xEF && octets[1] == 0xBB && octets[2] == 0xBF);
        Assert.DoesNotContain((byte)'\r', octets);
        Assert.StartsWith("rgref 1\n", System.Text.Encoding.UTF8.GetString(octets));
    }

    [Fact]
    public void Sha256_stable_et_en_hexadecimal_minuscule()
    {
        string chemin = Path.Combine(_dossier, "c.rgref");
        ReferenceFile.Write(chemin, Exemple());
        string h = ReferenceFile.Sha256(chemin);
        Assert.Equal(h, ReferenceFile.Sha256(chemin));
        Assert.Equal(64, h.Length);
        Assert.Equal(h.ToLowerInvariant(), h);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(chemin))).ToLowerInvariant(), h);
    }
}
