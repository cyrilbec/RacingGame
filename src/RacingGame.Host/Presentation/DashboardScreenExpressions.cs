using RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>Résolution des noms d'un écran : sources du catalogue, puis sources locales (valeurs, interpolations) à partir de <see cref="LocalBase"/>.</summary>
internal sealed class DashNames(DashboardDisplayConfiguration config, int localBase)
{
    private readonly List<string> _locals = [.. config.LocalNames];
    private readonly List<string> _pages = [.. config.PageIds];

    internal int LocalBase => localBase;

    internal int Index(string name)
    {
        int index = DashboardSource.IndexOf(name);
        if (index >= 0) return index;
        int local = _locals.IndexOf(name);
        return local >= 0 ? localBase + local : throw new InvalidDataException($"source inconnue « {name} ».");
    }

    internal bool IsSource(string name) => DashboardSource.IndexOf(name) >= 0 || _locals.Contains(name);

    internal bool IsTemplateSource(string name) => DashboardSource.IsText(name) || IsSource(name);

    internal int PageIndex(string page) => _pages.IndexOf(page);
}

/// <summary>Expression compilée (<see cref="DashboardExpression"/>) : faux quand une source manque ou que le résultat n'est pas fini.</summary>
internal abstract class DashExpr
{
    internal abstract bool Eval(DashboardSourceValues s, out float value);

    internal static DashExpr Compile(string text, DashNames names) => Compile(DashboardExpression.Parse(text, names.IsSource), names);

    private static DashExpr Compile(DashboardExpressionNode node, DashNames names) => node.Op switch
    {
        'n' => new Constant(node.Number),
        's' => new Source(names.Index(node.Source!)),
        '~' => new Negate(Compile(node.Args[0], names)),
        'f' => new Call(node.Function!, [.. node.Args.Select(arg => Compile(arg, names))]),
        _ => new Binary(node.Op, Compile(node.Args[0], names), Compile(node.Args[1], names))
    };

    private sealed class Constant(float number) : DashExpr
    {
        internal override bool Eval(DashboardSourceValues s, out float value)
        {
            value = number;
            return true;
        }
    }

    private sealed class Source(int index) : DashExpr
    {
        internal override bool Eval(DashboardSourceValues s, out float value)
        {
            value = s.Values[index];
            return s.Available[index];
        }
    }

    private sealed class Negate(DashExpr inner) : DashExpr
    {
        internal override bool Eval(DashboardSourceValues s, out float value)
        {
            bool ok = inner.Eval(s, out value);
            value = -value;
            return ok;
        }
    }

    private sealed class Binary(char op, DashExpr left, DashExpr right) : DashExpr
    {
        internal override bool Eval(DashboardSourceValues s, out float value)
        {
            value = 0f;
            if (!left.Eval(s, out float a) || !right.Eval(s, out float b)) return false;
            value = op switch { '+' => a + b, '-' => a - b, '*' => a * b, _ => a / b };
            return float.IsFinite(value);
        }
    }

    private sealed class Call(string function, DashExpr[] args) : DashExpr
    {
        internal override bool Eval(DashboardSourceValues s, out float value)
        {
            value = 0f;
            if (!args[0].Eval(s, out float a)) return false;
            float b = 0f, c = 0f;
            if (args.Length > 1 && !args[1].Eval(s, out b)) return false;
            if (args.Length > 2 && !args[2].Eval(s, out c)) return false;
            switch (function)
            {
                case "min" or "max":
                    value = function == "min" ? MathF.Min(a, b) : MathF.Max(a, b);
                    for (int i = 2; i < args.Length; i++)
                    {
                        if (!args[i].Eval(s, out float next)) return false;
                        value = function == "min" ? MathF.Min(value, next) : MathF.Max(value, next);
                    }
                    break;
                case "clamp": value = MathF.Min(MathF.Max(a, b), c); break;
                case "abs": value = MathF.Abs(a); break;
                case "floor": value = MathF.Floor(a); break;
                case "lerp": value = a + (b - a) * c; break;
                default: value = b >= a ? 1f : 0f; break; // step(seuil, x)
            }
            return float.IsFinite(value);
        }
    }
}

/// <summary>Interpolation : rejoint sa cible en <c>durationSeconds</c> selon la courbe ; une nouvelle cible repart de la valeur courante.</summary>
internal sealed class DashAnimation(DashExpr target, float durationSeconds, string easing, int index)
{
    private bool _started;
    private float _from, _to, _current;
    private double _startClock;

    internal void Update(DashboardSourceValues s)
    {
        if (!target.Eval(s, out float goal))
        {
            if (_started) s.Set(index, _current);
            else s.Available[index] = false;
            return;
        }
        if (!_started)
        {
            _started = true;
            _from = _to = _current = goal;
            _startClock = s.Clock;
        }
        else if (goal != _to)
        {
            _from = _current;
            _to = goal;
            _startClock = s.Clock;
        }
        float t = Math.Clamp((float)((s.Clock - _startClock) / durationSeconds), 0f, 1f);
        float eased = easing switch
        {
            "linear" => t,
            "easeIn" => t * t,
            "easeInOut" => t * t * (3f - 2f * t),
            _ => 1f - (1f - t) * (1f - t)
        };
        _current = _from + (_to - _from) * eased;
        s.Set(index, _current);
    }
}
