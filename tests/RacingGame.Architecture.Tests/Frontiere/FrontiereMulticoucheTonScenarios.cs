using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Text.RegularExpressions;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 124 : un calque <c>RoadTone</c> dont le <c>match</c> désigne un matériau multicouche (<c>ac_ml_*</c> : asphalte de Sebring, Daytona,
/// Road Atlanta) doit atteindre la couleur du matériau dans les deux clients. Lecture de code (shader et scripts), comme les autres
/// contrôles de frontière : Godot passe la matrice au shader multicouche, Unreal l'expose sur le maître multicouche et l'import la pose.
/// </summary>
internal static class FrontiereMulticoucheTonScenarios
{
    private static string Repository() => TestPaths.Repository;

    /// <summary>Texte d'un fichier sans commentaires de ligne.</summary>
    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"(?m)^\s*(//|#).*$|\s(//|#)\s.*$", "");

    public static void VerifyMultilayerRoadTone()
    {
        string godot = Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot");
        string shader = Code(Path.Combine(godot, "Track", "AcMultilayer.gdshader"));
        Require(Regex.IsMatch(shader, @"uniform\s+mat3\s+color_tone\s*=\s*mat3\(\s*1\.0\s*\)"), "AcMultilayer.gdshader : uniform mat3 color_tone (identité par défaut) absent");
        Require(Regex.IsMatch(shader, @"max\(\s*color_tone\s*\*\s*albedo\b"), "AcMultilayer.gdshader : la matrice color_tone n'est pas appliquée à l'albédo (c' = max(M x c, 0))");
        Require(!shader.Contains("0.2126", StringComparison.Ordinal) && !shader.Contains("0.7152", StringComparison.Ordinal),
            "AcMultilayer.gdshader : poids de luminance du contrat recopiés dans le shader");
        string road = Code(Path.Combine(godot, "Track", "StageMaterials.Road.cs"));
        Match apply = Regex.Match(road, @"static\s+void\s+ApplyMultilayerTone\s*\(.*?\)\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);
        Require(apply.Success && apply.Groups["body"].Value.Contains("\"color_tone\"", StringComparison.Ordinal) && apply.Groups["body"].Value.Contains("MultilayerShaderPath", StringComparison.Ordinal),
            "StageMaterials.Road.cs : ApplyMultilayerTone absente ou sans paramètre color_tone sur le shader multicouche");
        Require(Regex.IsMatch(road, @"ApplyMultilayerTone\(\s*source\b"), "StageMaterials.Road.cs : ApplyRoad n'appelle pas ApplyMultilayerTone");

        string unreal = Path.Combine(Repository(), "tools", "unreal");
        string masters = Code(Path.Combine(unreal, "rg_ground_materials.py"));
        Match multilayer = Regex.Match(masters, @"\(\s*""M_RgMultilayer""\s*,\s*build_multilayer\s*,\s*\((?<names>[^)]*)\)");
        Require(multilayer.Success && new[] { "RoadMatrix0", "RoadMatrix1", "RoadMatrix2" }.All(n => multilayer.Groups["names"].Value.Contains($"\"{n}\"", StringComparison.Ordinal)),
            "rg_ground_materials.py : M_RgMultilayer n'expose pas RoadMatrix0-2");
        Match build = Regex.Match(masters, @"def build_multilayer\(m\):(?<body>.*?)\n\ndef ", RegexOptions.Singleline);
        Require(build.Success && build.Groups["body"].Value.Contains("color_matrix(m, ", StringComparison.Ordinal) && build.Groups["body"].Value.Contains("\"Road\"", StringComparison.Ordinal),
            "rg_ground_materials.py : build_multilayer n'applique pas la matrice Road");
        string import = Code(Path.Combine(unreal, "rg_look_import.py"));
        Match tone = Regex.Match(import, @"def layer_road_tone\(.*?\):(?<body>.*?)\n\ndef ", RegexOptions.Singleline);
        Require(tone.Success && tone.Groups["body"].Value.Contains("M_RgMultilayer", StringComparison.Ordinal) && tone.Groups["body"].Value.Contains("set_matrix(instance, \"Road\"", StringComparison.Ordinal),
            "rg_look_import.py : layer_road_tone ne pose pas la matrice Road sur un matériau M_RgMultilayer");
        Console.WriteLine("    calque RoadTone sur matériau multicouche : shader Godot, ApplyRoad, maître et import Unreal");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
