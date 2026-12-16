using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>Champs feuilles de <see cref="FrameView"/> et lecture de leur chemin dans des sources (plan 84), partagés par les contrôles de frontière client.</summary>
public static class FrameViewLeaves
{
    /// <summary>Racine du dépôt, retrouvée depuis le dossier de sortie (dossier contenant <c>content/vehicles</c>).</summary>
    public static string Repository()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "vehicles"))) return dir.FullName;
        throw new DirectoryNotFoundException("content/ introuvable depuis " + AppContext.BaseDirectory);
    }

    public readonly record struct Leaf(string Path, string[] Segments, Type[] Types, int Offset, int Size);

    public static IEnumerable<Leaf> Leaves(Type root)
    {
        foreach (FieldInfo block in root.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(block.FieldType, [block.Name], [Element(block.FieldType)], Offset(root, block.Name), top: true))
                yield return leaf;
    }

    private static IEnumerable<Leaf> Expand(Type type, string[] segments, Type[] types, int offset, bool top)
    {
        if (IsLeaf(type, top))
        {
            yield return new Leaf(string.Join('.', segments), segments, types[..^1], offset, SizeOf(type));
            yield break;
        }
        if (type.GetCustomAttribute<InlineArrayAttribute>() is { } array)
        {
            Type element = type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType;
            int size = SizeOf(element);
            for (int i = 0; i < array.Length; i++)
                foreach (Leaf leaf in Expand(element, segments, types, offset + i * size, top: false))
                    yield return leaf;
            yield break;
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(field.FieldType, [.. segments, field.Name], [.. types, Element(field.FieldType)], offset + Offset(type, field.Name), top: false))
                yield return leaf;
    }

    // Type d'un niveau du chemin : l'élément pour un tableau en ligne.
    private static Type Element(Type type) =>
        type.GetCustomAttribute<InlineArrayAttribute>() is not null ? type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType : type;

    /// <summary>Chemin entier lu quelque part, ou variable du type du niveau lue dans un groupe de fichiers.</summary>
    public static bool IsReadScoped(string all, string[] groups, Leaf leaf) =>
        Regex.IsMatch(all, Pattern(leaf.Segments)) || groups.Any(group => IsRead(group, leaf));

    /// <summary>
    /// Lecture d'un champ par le code du client (variables et champs d'une classe partielle comptés sur l'ensemble des fichiers) : le chemin entier depuis le bloc (<c>view.Wheels[i].Hub</c>), ou, depuis un niveau du chemin,
    /// une variable de ce niveau (déclarée avec le type du niveau, ou initialisée par le chemin du niveau) suivie du reste du chemin. Jamais le nom seul.
    /// </summary>
    public static bool IsRead(string text, Leaf leaf)
    {
        if (Regex.IsMatch(text, Pattern(leaf.Segments))) return true;
        for (int level = 0; level < leaf.Types.Length; level++)
        {
            string[] prefix = leaf.Segments[..(level + 1)], rest = leaf.Segments[(level + 1)..];
            HashSet<string> aliases = [];
            foreach (Match m in Regex.Matches(text, $@"\b{Regex.Escape(leaf.Types[level].Name)}\s+(\w+)")) aliases.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, $@"\b(\w+)\s*=\s*(?:ref\s+)?(?:readonly\s+)?(?:in\s+)?[\w.\s\[\]]*?{Pattern(prefix)}(?:\s*\[[^\]]*\])?\s*[;,)]"))
                aliases.Add(m.Groups[1].Value);
            if (aliases.Count == 0) continue;
            string pattern = $@"\b(?:{string.Join('|', aliases.Select(Regex.Escape))})(?:\s*\[[^\]]*\])?\s*\.\s*" + Pattern(rest);
            if (Regex.IsMatch(text, pattern)) return true;
        }
        return false;
    }

    private static bool IsLeaf(Type type, bool top) =>
        type.IsPrimitive || type.IsEnum || type.Namespace == "System.Numerics" || type.Name == "Utf8Text32" ||
        (!top && type.Name == "EngineTransform") ||
        (type.GetCustomAttribute<InlineArrayAttribute>() is not null && type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType.IsPrimitive);

    private static int Offset(Type type, string field) => (int)Marshal.OffsetOf(type, field);

    private static int SizeOf(Type type) => (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;

    // Champs lus hors du client : chemin depuis le bloc, raison. Vide (plan 72) : chaque champ de la vue est lu par le client .NET.
    public static readonly Dictionary<string, string> ReadElsewhere = new();

    /// <summary>Chemin depuis le bloc : Bloc, puis champs à la suite, un indice éventuel entre deux noms (jamais le nom du champ seul).</summary>
    private static string Pattern(string[] segments) =>
        @"\b" + string.Join(@"(?:\s*\[[^\]]*\])?\s*\.\s*", segments.Select(Regex.Escape)) + @"\b";
}
