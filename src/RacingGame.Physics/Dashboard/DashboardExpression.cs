using System.Globalization;

namespace RacingGame.Physics.Dashboard;

/// <summary>Nœud d'expression : nombre, source, opération unaire ou binaire, appel de fonction.</summary>
public sealed record DashboardExpressionNode(char Op, float Number, string? Source, string? Function, IReadOnlyList<DashboardExpressionNode> Args);

/// <summary>
/// Expression de calcul des écrans de bord : nombres, sources (catalogue <see cref="DashboardSource"/> ou valeurs locales de l'écran),
/// <c>+ - * /</c>, moins unaire, parenthèses et fonctions <c>min(a, b, …)</c>, <c>max(a, b, …)</c>, <c>clamp(x, bas, haut)</c>, <c>abs(x)</c>,
/// <c>floor(x)</c>, <c>lerp(a, b, t)</c>, <c>step(seuil, x)</c> (1 si x ≥ seuil). Une source absente rend l'expression absente.
/// Analyse au chargement ; l'hôte l'évalue sans allocation.
/// </summary>
public static class DashboardExpression
{
    /// <summary>Longueur maximale d'une expression (cadence : l'évaluation est faite à chaque image).</summary>
    public const int MaxLength = 256;

    private static readonly Dictionary<string, (int Min, int Max)> Functions = new()
    {
        ["min"] = (2, 8), ["max"] = (2, 8), ["clamp"] = (3, 3), ["abs"] = (1, 1), ["floor"] = (1, 1), ["lerp"] = (3, 3), ["step"] = (2, 2)
    };

    /// <summary>Analyse <paramref name="text"/> ; <paramref name="isSource"/> dit si un nom est une source connue. Lève <see cref="InvalidDataException"/>.</summary>
    public static DashboardExpressionNode Parse(string text, Func<string, bool> isSource)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength)
            throw new InvalidDataException($"expression « {text} » : vide ou plus de {MaxLength} caractères.");
        int position = 0;
        DashboardExpressionNode node = Sum(text, ref position, isSource);
        Skip(text, ref position);
        if (position != text.Length) throw Fail(text, $"caractère inattendu à la position {position}");
        return node;
    }

    private static DashboardExpressionNode Sum(string t, ref int p, Func<string, bool> isSource)
    {
        DashboardExpressionNode left = Product(t, ref p, isSource);
        while (true)
        {
            Skip(t, ref p);
            if (p >= t.Length || (t[p] != '+' && t[p] != '-')) return left;
            char op = t[p++];
            left = new DashboardExpressionNode(op, 0f, null, null, [left, Product(t, ref p, isSource)]);
        }
    }

    private static DashboardExpressionNode Product(string t, ref int p, Func<string, bool> isSource)
    {
        DashboardExpressionNode left = Unary(t, ref p, isSource);
        while (true)
        {
            Skip(t, ref p);
            if (p >= t.Length || (t[p] != '*' && t[p] != '/')) return left;
            char op = t[p++];
            left = new DashboardExpressionNode(op, 0f, null, null, [left, Unary(t, ref p, isSource)]);
        }
    }

    private static DashboardExpressionNode Unary(string t, ref int p, Func<string, bool> isSource)
    {
        Skip(t, ref p);
        if (p < t.Length && t[p] == '-')
        {
            p++;
            return new DashboardExpressionNode('~', 0f, null, null, [Unary(t, ref p, isSource)]);
        }
        return Primary(t, ref p, isSource);
    }

    private static DashboardExpressionNode Primary(string t, ref int p, Func<string, bool> isSource)
    {
        Skip(t, ref p);
        if (p >= t.Length) throw Fail(t, "fin inattendue");
        if (t[p] == '(')
        {
            p++;
            DashboardExpressionNode inner = Sum(t, ref p, isSource);
            Expect(t, ref p, ')');
            return inner;
        }
        if (char.IsDigit(t[p]) || t[p] == '.')
        {
            int start = p;
            while (p < t.Length && (char.IsDigit(t[p]) || t[p] == '.')) p++;
            if (!float.TryParse(t.AsSpan(start, p - start), NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                throw Fail(t, $"nombre « {t[start..p]} »");
            return new DashboardExpressionNode('n', number, null, null, []);
        }
        if (char.IsLetter(t[p]))
        {
            int start = p;
            while (p < t.Length && (char.IsLetterOrDigit(t[p]) || t[p] == '.')) p++;
            string name = t[start..p];
            Skip(t, ref p);
            if (p < t.Length && t[p] == '(')
            {
                if (!Functions.TryGetValue(name, out var arity)) throw Fail(t, $"fonction inconnue « {name} »");
                p++;
                List<DashboardExpressionNode> args = [Sum(t, ref p, isSource)];
                Skip(t, ref p);
                while (p < t.Length && t[p] == ',')
                {
                    p++;
                    args.Add(Sum(t, ref p, isSource));
                    Skip(t, ref p);
                }
                Expect(t, ref p, ')');
                if (args.Count < arity.Min || args.Count > arity.Max) throw Fail(t, $"{name} attend {arity.Min} à {arity.Max} arguments");
                return new DashboardExpressionNode('f', 0f, null, name, args);
            }
            if (!isSource(name)) throw Fail(t, $"source inconnue « {name} »");
            return new DashboardExpressionNode('s', 0f, name, null, []);
        }
        throw Fail(t, $"caractère inattendu « {t[p]} »");
    }

    private static void Skip(string t, ref int p)
    {
        while (p < t.Length && char.IsWhiteSpace(t[p])) p++;
    }

    private static void Expect(string t, ref int p, char c)
    {
        Skip(t, ref p);
        if (p >= t.Length || t[p] != c) throw Fail(t, $"« {c} » attendu");
        p++;
    }

    private static InvalidDataException Fail(string text, string message) => new($"expression « {text} » : {message}.");
}
