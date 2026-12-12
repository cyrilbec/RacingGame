using System.Globalization;

namespace RacingGame.Physics.Dashboard;

/// <summary>Format d'un champ de modèle de texte.</summary>
public enum DashboardFormatKind
{
    /// <summary>Format numérique .NET (<c>0</c>, <c>0.0</c>, <c>+0.00;-0.00;0.00</c>).</summary>
    Number,
    /// <summary>Partie entière (troncature vers zéro), sans décimale.</summary>
    Int,
    /// <summary><c>m:ss.000</c>.</summary>
    Time,
    /// <summary><c>N min SS s</c>.</summary>
    Minutes,
    /// <summary><c>R</c> en marche arrière, <c>N</c> au point mort, le rapport sinon.</summary>
    Gear,
    /// <summary>Source de texte, recopiée.</summary>
    Text
}

/// <summary>Morceau d'un modèle : texte littéral, ou champ <c>{source*échelle+décalage:format}</c> ; <see cref="Group"/> numérote le groupe <c>[…]</c> (−1 hors groupe).</summary>
public sealed record DashboardTemplatePart(string? Literal, string? Source, float Scale, float Offset, DashboardFormatKind Format, string NumberFormat, int Group);

/// <summary>
/// Modèle de texte d'un élément d'écran : littéral avec champs <c>{source}</c>, <c>{source:format}</c>, <c>{source*k+o:format}</c>.
/// Un champ dont la source est absente remplace tout le texte par le texte de manque, ou seulement le groupe <c>[ … ]</c> qui le contient.
/// <c>{{</c>, <c>}}</c>, <c>[[</c> et <c>]]</c> écrivent l'accolade ou le crochet. Analyse au chargement ; l'hôte formate sans allocation.
/// </summary>
public sealed class DashboardTextTemplate
{
    private DashboardTextTemplate(IReadOnlyList<DashboardTemplatePart> parts, int groupCount)
    {
        Parts = parts;
        GroupCount = groupCount;
    }

    public IReadOnlyList<DashboardTemplatePart> Parts { get; }
    public int GroupCount { get; }

    /// <summary>Vrai quand le texte ne dépend d'aucune source.</summary>
    public bool IsFixed => Parts.All(part => part.Literal is not null);

    /// <summary>Texte d'un modèle fixe.</summary>
    public string FixedText => string.Concat(Parts.Select(part => part.Literal));

    /// <summary>Analyse <paramref name="text"/> ; lève <see cref="InvalidDataException"/> sur une syntaxe ou une source inconnue.</summary>
    public static DashboardTextTemplate Parse(string text) => Parse(text, DashboardSource.IsKnown);

    /// <summary>Analyse avec des sources supplémentaires (valeurs locales de l'écran) : <paramref name="isSource"/> dit si un nom est connu.</summary>
    public static DashboardTextTemplate Parse(string text, Func<string, bool> isSource)
    {
        List<DashboardTemplatePart> parts = [];
        System.Text.StringBuilder literal = new();
        int group = -1, groups = 0;
        void Flush()
        {
            if (literal.Length == 0) return;
            parts.Add(new DashboardTemplatePart(literal.ToString(), null, 1f, 0f, DashboardFormatKind.Number, "", group));
            literal.Clear();
        }
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            bool doubled = i + 1 < text.Length && text[i + 1] == c;
            switch (c)
            {
                case '{' or '}' or '[' or ']' when doubled:
                    literal.Append(c);
                    i++;
                    break;
                case '[':
                    if (group >= 0) throw Fail(text, "groupe imbriqué");
                    Flush();
                    group = groups++;
                    break;
                case ']':
                    if (group < 0) throw Fail(text, "« ] » sans « [ »");
                    Flush();
                    group = -1;
                    break;
                case '{':
                    int end = text.IndexOf('}', i + 1);
                    if (end < 0) throw Fail(text, "« { » sans « } »");
                    Flush();
                    parts.Add(Field(text, text[(i + 1)..end], group, isSource));
                    i = end;
                    break;
                case '}':
                    throw Fail(text, "« } » sans « { »");
                default:
                    literal.Append(c);
                    break;
            }
        }
        if (group >= 0) throw Fail(text, "« [ » sans « ] »");
        Flush();
        return new DashboardTextTemplate(parts, groups);
    }

    private static DashboardTemplatePart Field(string text, string field, int group, Func<string, bool> isSource)
    {
        int colon = field.IndexOf(':');
        string expression = colon < 0 ? field : field[..colon];
        string format = colon < 0 ? "" : field[(colon + 1)..];
        int end = 0;
        while (end < expression.Length && (char.IsLetterOrDigit(expression[end]) || expression[end] == '.')) end++;
        string source = expression[..end];
        if (!isSource(source)) throw Fail(text, $"source inconnue « {source} »");
        float scale = 1f, offset = 0f;
        string rest = expression[end..];
        if (rest.StartsWith('*'))
        {
            int next = rest.IndexOfAny(['+', '-'], 1);
            string factor = next < 0 ? rest[1..] : rest[1..next];
            if (!float.TryParse(factor, NumberStyles.Float, CultureInfo.InvariantCulture, out scale)) throw Fail(text, $"échelle « {factor} »");
            rest = next < 0 ? "" : rest[next..];
        }
        if (rest.Length > 0 && !float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out offset))
            throw Fail(text, $"décalage « {rest} »");
        bool isText = DashboardSource.IsText(source);
        DashboardFormatKind kind = isText ? DashboardFormatKind.Text : format switch
        {
            "int" => DashboardFormatKind.Int,
            "time" => DashboardFormatKind.Time,
            "minutes" => DashboardFormatKind.Minutes,
            "gear" => DashboardFormatKind.Gear,
            _ => DashboardFormatKind.Number
        };
        if (isText && format.Length > 0) throw Fail(text, $"la source de texte « {source} » n'a pas de format");
        string number = kind == DashboardFormatKind.Number ? (format.Length == 0 ? "0" : format) : "";
        if (kind == DashboardFormatKind.Number)
        {
            Span<char> probe = stackalloc char[64];
            if (!(-1.5).TryFormat(probe, out _, number, CultureInfo.InvariantCulture)) throw Fail(text, $"format « {number} »");
        }
        return new DashboardTemplatePart(null, source, scale, offset, kind, number, group);
    }

    private static InvalidDataException Fail(string text, string message) => new($"modèle de texte « {text} » : {message}.");
}

/// <summary>Couleur d'écran : <c>#RRGGBB</c>, <c>#RRGGBBAA</c> ou nom de la palette de l'écran.</summary>
public static class DashboardScreenColor
{
    /// <summary>Composantes 0 à 255 (r, g, b, a) ; faux pour une couleur invalide ou un nom absent de <paramref name="palette"/>.</summary>
    public static bool TryParse(string? text, IReadOnlyDictionary<string, string>? palette, out (byte R, byte G, byte B, byte A) color)
    {
        color = default;
        if (string.IsNullOrEmpty(text)) return false;
        if (text[0] != '#')
            return palette is not null && palette.TryGetValue(text, out string? named) && named.StartsWith('#') && TryParse(named, null, out color);
        if (text.Length is not (7 or 9) || !uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
            return false;
        if (text.Length == 7) value = (value << 8) | 0xFF;
        color = ((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }
}
