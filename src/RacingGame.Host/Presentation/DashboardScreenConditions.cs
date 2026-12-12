using RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>Condition compilée (<see cref="DashboardConditionConfiguration"/>).</summary>
internal abstract class DashCondition
{
    internal abstract bool Eval(DashboardSourceValues s);

    internal static DashCondition Compile(DashboardConditionConfiguration c, DashNames names)
    {
        if (c.All is not null) return new AllOf([.. c.All.Select(child => Compile(child, names))]);
        if (c.Any is not null) return new AnyOf([.. c.Any.Select(child => Compile(child, names))]);
        if (c.Not is not null) return new NotOf(Compile(c.Not, names));
        if (c.BlinkHz is { } hz) return new Blink(hz);
        if (c.Page is not null) return new PageIs(names.PageIndex(c.Page));
        string source = c.Source ?? throw new InvalidDataException("condition sans source.");
        if (DashboardSource.IsText(source)) return new TextAvailable(c.Available ?? true);
        int index = names.Index(source);
        if (c.ChangedWithinSeconds is { } seconds) return new Changed(index, seconds);
        if (c.Op is not null)
            return new Compare(index, c.Op, c.Value ?? 0f, c.Ref is null ? -1 : names.Index(c.Ref), c.Offset);
        if (c.Available is { } expected) return new Availability(index, expected);
        return new Truthy(index);
    }

    private sealed class Truthy(int index) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => s.Available[index] && s.Values[index] > 0.5f;
    }

    private sealed class Availability(int index, bool expected) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => s.Available[index] == expected;
    }

    private sealed class TextAvailable(bool expected) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => s.EngineMapNameAvailable == expected;
    }

    /// <summary>Comparaison à une constante ou à une autre source (+ décalage) ; fausse si une source manque.</summary>
    private sealed class Compare(int index, string op, float value, int reference, float offset) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s)
        {
            if (!s.Available[index] || (reference >= 0 && !s.Available[reference])) return false;
            float left = s.Values[index], right = (reference >= 0 ? s.Values[reference] : value) + offset;
            return op switch
            {
                "<" => left < right,
                "<=" => left <= right,
                ">" => left > right,
                ">=" => left >= right,
                "==" => left == right,
                _ => left != right
            };
        }
    }

    /// <summary>Vraie pendant <paramref name="seconds"/> après un changement de la source ; la première valeur vue n'est pas un changement.</summary>
    private sealed class Changed(int index, float seconds) : DashCondition
    {
        private bool _seen;
        private float _last;
        private double _changedAt = double.NegativeInfinity;

        internal override bool Eval(DashboardSourceValues s)
        {
            if (!s.Available[index]) return false;
            float value = s.Values[index];
            if (_seen && value != _last) _changedAt = s.Clock;
            _seen = true;
            _last = value;
            return s.Clock < _changedAt + seconds;
        }
    }

    /// <summary>Phase allumée d'un clignotant à <paramref name="hertz"/> sur l'horloge de l'écran.</summary>
    private sealed class Blink(float hertz) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => (long)(s.Clock * hertz * 2d) % 2 == 0;
    }

    private sealed class PageIs(int page) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => s.Page == page;
    }

    private sealed class AllOf(DashCondition[] children) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s)
        {
            foreach (DashCondition child in children) if (!child.Eval(s)) return false;
            return true;
        }
    }

    private sealed class AnyOf(DashCondition[] children) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s)
        {
            foreach (DashCondition child in children) if (child.Eval(s)) return true;
            return false;
        }
    }

    private sealed class NotOf(DashCondition child) : DashCondition
    {
        internal override bool Eval(DashboardSourceValues s) => !child.Eval(s);
    }
}
