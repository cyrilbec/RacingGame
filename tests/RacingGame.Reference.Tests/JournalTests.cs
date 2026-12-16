using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class JournalTests : IDisposable
{
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rgjournal-"));

    public JournalTests() => Directory.CreateDirectory(_dossier);

    public void Dispose() => Directory.Delete(_dossier, true);

    private string Ecrire(string id)
    {
        string chemin = Path.Combine(_dossier, id + ".rgref");
        ReferenceFile.Write(chemin, new ReferenceTrace(id, "essai", 100, 20,
            [new ReferenceChannel("speed_mps", "m/s", 0.02, 0.001, [1, 2, 3])]));
        return chemin;
    }

    private void Journal(params string[] lignes) =>
        File.WriteAllText(Path.Combine(_dossier, "journal.tsv"),
            "date\tid\tsha256\tjustification\n" + string.Concat(lignes.Select(l => l + "\n")));

    [Fact]
    public void Fichier_sans_ligne_de_journal_echoue()
    {
        Ecrire("a");
        Journal();
        Assert.NotEmpty(JournalCheck.Verify(_dossier));
    }

    [Fact]
    public void Empreinte_differente_echoue()
    {
        Ecrire("a");
        Journal("2026-01-01\ta\t" + new string('0', 64) + "\tjustification suffisante");
        Assert.Contains(JournalCheck.Verify(_dossier), p => p.Contains("référence modifiée hors commande"));
    }

    [Fact]
    public void Ligne_conforme_passe()
    {
        string chemin = Ecrire("a");
        Journal("2026-01-01\ta\t" + ReferenceFile.Sha256(chemin) + "\tjustification suffisante");
        Assert.Empty(JournalCheck.Verify(_dossier));
    }

    [Fact]
    public void Seule_la_derniere_ligne_de_l_id_compte()
    {
        string chemin = Ecrire("a");
        Journal(
            "2026-01-01\ta\t" + new string('0', 64) + "\tancienne justification",
            "2026-01-02\ta\t" + ReferenceFile.Sha256(chemin) + "\tjustification suffisante");
        Assert.Empty(JournalCheck.Verify(_dossier));
    }
}
