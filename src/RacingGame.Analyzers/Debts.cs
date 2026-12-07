using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RacingGame.Analyzers;

/// <summary>
/// Dettes d'un code dans <c>garde-fous-dettes.txt</c> (« code symbole [plan NN-slug] raison »). Les lignes des autres codes sont
/// ignorées : RG0001 revient à la cible MSBuild, qui refuse aussi les lignes mal formées. Une dette sans violation est RG1000.
/// </summary>
internal sealed class Debts
{
    private const string FileName = "garde-fous-dettes.txt";

    public static readonly DiagnosticDescriptor Stale = new("RG1000", "Dette sans violation", "dette sans violation, à retirer : {0}",
        "GardeFous", DiagnosticSeverity.Error, isEnabledByDefault: true,
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    private static readonly Regex Line = new(@"^(RG\d{4}) (\S+) \[plan (79|80)-[a-z0-9-]+\] \S.*$");

    private readonly Dictionary<string, Location> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _lines = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _used = new(StringComparer.Ordinal);

    public static Debts Read(AnalyzerOptions options, string code, CancellationToken cancellation)
    {
        Debts debts = new();
        foreach ((string text, Location location) in ListFile.Lines(options, FileName, cancellation))
        {
            Match match = Line.Match(text);
            if (!match.Success || match.Groups[1].Value != code) continue;
            debts._entries[match.Groups[2].Value] = location;
            debts._lines[match.Groups[2].Value] = text;
        }
        return debts;
    }

    /// <summary>Vrai si la violation du symbole est listée ; la dette compte alors comme utilisée.</summary>
    public bool Tolerates(string symbol)
    {
        if (!_entries.ContainsKey(symbol)) return false;
        _used[symbol] = true;
        return true;
    }

    public void ReportStale(Action<Diagnostic> report)
    {
        foreach (KeyValuePair<string, Location> entry in _entries)
            if (!_used.ContainsKey(entry.Key))
                report(Diagnostic.Create(Stale, entry.Value, _lines[entry.Key]));
    }
}

/// <summary>Lignes utiles d'une liste passée en <c>AdditionalFiles</c> : ni vides ni commentaires (#).</summary>
internal static class ListFile
{
    public static IEnumerable<(string Text, Location Location)> Lines(AnalyzerOptions options, string name, CancellationToken cancellation)
    {
        foreach (AdditionalText file in options.AdditionalFiles)
        {
            if (!string.Equals(Path.GetFileName(file.Path), name, StringComparison.OrdinalIgnoreCase)) continue;
            SourceText? source = file.GetText(cancellation);
            if (source is null) continue;
            foreach (TextLine line in source.Lines)
            {
                string text = line.ToString().Trim();
                if (text.Length == 0 || text[0] == '#') continue;
                yield return (text, Location.Create(file.Path, line.Span, source.Lines.GetLinePositionSpan(line.Span)));
            }
        }
    }
}
