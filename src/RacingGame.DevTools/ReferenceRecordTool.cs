using System.Globalization;
using RacingGame.Harness.References;

namespace RacingGame.DevTools;

/// <summary><c>--reference-record &lt;id|all&gt; --justification "&lt;texte&gt;" [--data dossier]</c> : réécrit les références .rgref et ajoute une ligne au journal.</summary>
internal static class ReferenceRecordTool
{
    public const string Flag = "--reference-record";
    public const string Usage = "         RacingGame.DevTools --reference-record <id|all> --justification \"<texte, 15 caractères au moins>\" [--data dossier]";
    private const int MinimumJustification = 15;

    public static int Run(string[] args)
    {
        string? id = ValueAfter(args, Flag), justification = ValueAfter(args, "--justification"), data = ValueAfter(args, "--data");
        if (string.IsNullOrWhiteSpace(id) || justification is null || justification.Trim().Length < MinimumJustification)
        {
            Console.Error.WriteLine($"Justification d'au moins {MinimumJustification} caractères requise.\n{Usage}");
            return 2;
        }
        data ??= FindDataDirectory();
        if (data is null) { Console.Error.WriteLine("Dossier tests/RacingGame.Reference.Tests/Data introuvable. Indiquez-le avec --data."); return 2; }
        var courses = id == "all" ? ReferenceCatalog.All.ToList() : ReferenceCatalog.All.Where(c => c.Id == id).ToList();
        if (courses.Count == 0)
        {
            Console.Error.WriteLine(id == "all" ? "Catalogue vide : rien à enregistrer." : $"Course de référence inconnue : {id}.");
            return id == "all" ? 0 : 2;
        }
        Directory.CreateDirectory(data);
        string journal = Path.Combine(data, "journal.tsv");
        if (!File.Exists(journal)) File.WriteAllText(journal, "date\tid\tsha256\tjustification\n");
        foreach (IReferenceCourse course in courses)
        {
            string path = Path.Combine(data, course.Id + ".rgref");
            ReferenceFile.Write(path, course.Run());
            string line = string.Join('\t', DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), course.Id,
                ReferenceFile.Sha256(path), justification.Trim().Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '));
            File.AppendAllText(journal, line + "\n");
            Console.WriteLine($"{course.Id} : {path}");
        }
        return 0;
    }

    private static string? ValueAfter(string[] args, string flag)
    {
        int at = Array.IndexOf(args, flag);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string? FindDataDirectory()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "tests", "RacingGame.Reference.Tests");
                if (Directory.Exists(candidate)) return Path.Combine(candidate, "Data");
            }
        return null;
    }
}
