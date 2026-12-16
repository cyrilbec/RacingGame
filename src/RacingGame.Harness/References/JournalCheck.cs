namespace RacingGame.Harness.References;

public static class JournalCheck
{
    /// <summary>Contrôle chaque .rgref du dossier contre la dernière ligne de journal.tsv pour son id ; renvoie les problèmes (vide si conforme).</summary>
    public static IReadOnlyList<string> Verify(string dataDirectory)
    {
        var last = new Dictionary<string, string>(StringComparer.Ordinal);
        string journal = Path.Combine(dataDirectory, "journal.tsv");
        if (File.Exists(journal))
            foreach (string line in File.ReadLines(journal).Skip(1))
            {
                string[] cells = line.TrimEnd('\r').Split('\t');
                if (cells.Length >= 3) last[cells[1]] = cells[2];
            }
        var problems = new List<string>();
        foreach (string file in Directory.GetFiles(dataDirectory, "*.rgref").Order(StringComparer.Ordinal))
        {
            string id = Path.GetFileNameWithoutExtension(file);
            if (!last.TryGetValue(id, out string? sha))
                problems.Add($"{id} : aucune ligne de journal (référence modifiée hors commande).");
            else if (!string.Equals(sha, ReferenceFile.Sha256(file), StringComparison.OrdinalIgnoreCase))
                problems.Add($"{id} : référence modifiée hors commande (empreinte différente du journal).");
        }
        return problems;
    }
}
