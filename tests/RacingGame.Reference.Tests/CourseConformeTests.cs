using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class CourseConformeTests
{
    public static TheoryData<string> Courses()
    {
        var data = new TheoryData<string>();
        foreach (var c in ReferenceCatalog.All)
            data.Add(c.Id);
        if (ReferenceCatalog.All.Count == 0)
            data.Add("(catalogue vide)");
        return data;
    }

    [Theory]
    [MemberData(nameof(Courses))]
    public void Course_conforme_a_sa_reference(string id)
    {
        if (id == "(catalogue vide)")
            Assert.Skip("catalogue vide : aucune course de référence avant le prompt 05");

        string chemin = Path.Combine(AppContext.BaseDirectory, "Data", id + ".rgref");
        var attendu = ReferenceFile.Read(chemin);
        var ecarts = ReferenceComparer.Compare(attendu, ReferenceCatalog.Get(id).Run());
        Assert.True(ecarts.Count == 0, ReferenceComparer.Format(id, ecarts));
    }
}
