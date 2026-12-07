using System.Text;
using RacingGame.Host;

namespace RacingGame.HeaderGenerator;

/// <summary>
/// Génère <c>tools/unreal/rg_vocab.py</c> à partir des énumérations du vocabulaire de spéciale (<see cref="StageLook"/>).
/// Écrit avec <c>rg_frame_view.h</c> (<c>--write</c>) ; sa fraîcheur est vérifiée par le scénario « vocabulaire : deux clients ».
/// </summary>
public static class VocabularyWriter
{
    private static readonly Type[] Enums =
    [
        typeof(GltfAlphaMode), typeof(ShadowMode), typeof(SurfaceLayerKind), typeof(GroundStyle), typeof(WaterKind),
        typeof(NodeBehaviorKind), typeof(TracksideBehaviorKind), typeof(EmitterKind), typeof(LightKind),
    ];

    /// <summary>Chemin du fichier suivi, à partir de la racine du dépôt qui porte l'en-tête.</summary>
    public static string FilePath() =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(NativeHeaderWriter.HeaderPath())!, "..", "..", "..", "tools", "unreal", "rg_vocab.py"));

    public static string Generate()
    {
        StringBuilder text = new();
        void Line(string value) => text.Append(value).Append('\n');
        Line("# Fichier genere par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. Ne pas modifier.");
        Line("\"\"\"Vocabulaire generique de la description de speciale : valeurs de chaque enumeration du contrat d'hote.\"\"\"");
        Line("");
        Line("VOCABULARY = {");
        foreach (Type type in Enums)
        {
            string[] values = [.. Enum.GetNames(type).Select(n => $"\"{n}\"")];
            Line($"    \"{type.Name}\": ({string.Join(", ", values)}{(values.Length == 1 ? "," : "")}),");
        }
        Line("}");
        return text.ToString();
    }

    public static void Write() => File.WriteAllText(FilePath(), Generate(), new UTF8Encoding(false));

    /// <summary>Vrai si le fichier porte le texte généré (fins de ligne LF ou CRLF).</summary>
    public static bool IsCurrent(string path) =>
        File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) == Generate();
}
