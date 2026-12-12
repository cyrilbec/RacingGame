using System;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RacingGame.Analyzers;

/// <summary>Portée d'une règle : assemblage compilé et chemins relatifs au dossier du projet (propriété MSBuildProjectDirectory).</summary>
internal static class ProjectScope
{
    public static string? Directory(AnalyzerOptions options)
    {
        options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out string? directory);
        return string.IsNullOrEmpty(directory) ? null : directory!.Replace('\\', '/').TrimEnd('/') + "/";
    }

    /// <summary>Chemin du fichier relatif au projet, séparateurs « / » ; le chemin complet s'il est hors du dossier.</summary>
    public static string Relative(string? directory, string path)
    {
        string normalized = path.Replace('\\', '/');
        return directory is not null && normalized.StartsWith(directory, StringComparison.OrdinalIgnoreCase)
            ? normalized.Substring(directory.Length)
            : normalized;
    }

    public static bool Has(AnalyzerOptions options, string fileName)
    {
        foreach (AdditionalText file in options.AdditionalFiles)
            if (string.Equals(Path.GetFileName(file.Path), fileName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static DiagnosticDescriptor Rule(string code, string title) => new(code, title, "{0}", "GardeFous",
        DiagnosticSeverity.Error, isEnabledByDefault: true, customTags: new[] { WellKnownDiagnosticTags.NotConfigurable });
}
