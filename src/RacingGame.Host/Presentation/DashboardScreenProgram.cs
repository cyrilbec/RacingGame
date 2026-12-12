using System.Globalization;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Écran de bord compilé depuis son JSON : à chaque image, écrit dans <see cref="DashElements"/> le texte, les couleurs, la fraction et la
/// visibilité des éléments de la page affichée et des calques. Aucune règle propre à un véhicule ni à une mise en page ; aucune allocation par image.
/// </summary>
internal sealed class DashboardScreenProgram
{
    private readonly DashElementProgram[][] _pages;
    private readonly (DashCondition? When, bool HidesPage, DashElementProgram[] Elements)[] _layers;
    private readonly bool[] _active;
    private readonly (int Index, DashExpr Expr)[] _values;
    private readonly DashAnimation[] _animations;

    /// <param name="screenIndex">0 pour l'écran principal, 1 pour le second : place des sources locales dans <see cref="DashboardSourceValues"/>.</param>
    internal DashboardScreenProgram(DashExpandedScreen screen, int screenIndex)
    {
        DashboardDisplayConfiguration config = screen.Config;
        IReadOnlyList<string> pageIds = config.PageIds;
        DashNames names = new(config, DashboardSourceValues.LocalBase(screenIndex));
        _values = [.. (config.Values ?? []).Select(v => (names.Index(v.Key), DashExpr.Compile(v.Value, names)))];
        _animations = [.. (config.Animations ?? []).Select(a => new DashAnimation(DashExpr.Compile(a.Value.Target, names), a.Value.DurationSeconds, a.Value.Easing, names.Index(a.Key)))];
        _pages = [.. screen.Pages.Select(page => page.Select(e => new DashElementProgram(e, config, names)).ToArray())];
        _layers = [.. screen.Layers.Select(layer => (layer.Config.When is { } when ? DashCondition.Compile(when, names) : null, layer.Config.HidesPage,
            layer.Elements.Select(e => new DashElementProgram(e, config, names)).ToArray()))];
        _active = new bool[_layers.Length];
        PageIds = pageIds;
        FirstPage = config.FirstPage is null ? 0 : Math.Max(0, names.PageIndex(config.FirstPage));
    }

    internal IReadOnlyList<string> PageIds { get; }
    internal int PageCount => _pages.Length;
    internal int FirstPage { get; }

    /// <summary>Évalue la page <paramref name="page"/> et les calques ; les sources sont celles de l'image.</summary>
    internal void Evaluate(DashboardSourceValues sources, int page, ref DashElements output)
    {
        sources.SetPage(page, _pages.Length);
        // Valeurs locales dans l'ordre (une valeur peut lire les précédentes), puis interpolations.
        foreach ((int index, DashExpr expr) in _values)
        {
            if (expr.Eval(sources, out float value)) sources.Set(index, value);
            else sources.Available[index] = false;
        }
        foreach (DashAnimation animation in _animations) animation.Update(sources);
        int hide = -1;
        for (int i = 0; i < _layers.Length; i++)
        {
            _active[i] = _layers[i].When?.Eval(sources) ?? true;
            if (_active[i] && _layers[i].HidesPage) hide = i;
        }
        if (hide < 0 && page >= 0 && page < _pages.Length)
            foreach (DashElementProgram element in _pages[page]) element.Evaluate(sources, ref output[element.Slot]);
        for (int i = Math.Max(0, hide); i < _layers.Length; i++)
            if (_active[i])
                foreach (DashElementProgram element in _layers[i].Elements) element.Evaluate(sources, ref output[element.Slot]);
    }
}

/// <summary>Un élément compilé : condition, cas, modèle de texte, fraction, zones de segments.</summary>
internal sealed class DashElementProgram
{
    private static readonly HudColor DefaultTrack = new() { R = 255, G = 255, B = 255, A = 26 };
    private static readonly HudColor DefaultColor = new() { R = 242, G = 247, B = 255, A = 255 };

    private readonly DashCondition? _when;
    private readonly HudColor _color, _secondary, _currentColor;
    private readonly DashTemplate? _text;
    private readonly DashValue? _value;
    private readonly (DashCondition When, bool Hidden, HudColor? Color, HudColor? Secondary, DashTemplate? Text, float? Fraction)[] _cases;
    private readonly (float Above, int AboveSource, float Offset, HudColor Color)[]? _zones;
    private readonly float _unlitAlpha;
    private readonly bool _pageDot;
    private readonly int _part, _parts;
    private readonly DashExpr? _offsetX, _offsetY, _scale, _rotation, _opacity, _frame, _colorMix;
    private readonly HudColor _colorTo;
    private readonly int _frameCount;

    internal DashElementProgram(DashExpandedElement e, DashboardDisplayConfiguration screen, DashNames names)
    {
        DashboardScreenElementConfiguration c = e.Config;
        Slot = e.Slot;
        _part = e.Part;
        _parts = e.Parts;
        _when = c.When is null ? null : DashCondition.Compile(c.When, names);
        DashExpr? Expr(string? text) => text is null ? null : DashExpr.Compile(text, names);
        _offsetX = Expr(c.Transform?.OffsetX);
        _offsetY = Expr(c.Transform?.OffsetY);
        _scale = Expr(c.Transform?.Scale);
        _rotation = Expr(c.Transform?.RotationDeg);
        _opacity = Expr(c.Transform?.Opacity);
        _frame = Expr(c.Frame);
        _frameCount = Math.Max(1, c.ImagePaths.Count);
        _colorMix = Expr(c.ColorMix);
        _colorTo = DashboardScreenLayout.Color(c.ColorTo, screen, default);
        bool filled = c.Type is not (DashboardElementType.Rect or DashboardElementType.Image) || c.Color is not null;
        _color = DashboardScreenLayout.Color(c.Color, screen, c.Type == DashboardElementType.Image ? new HudColor { R = 255, G = 255, B = 255, A = 255 } : filled ? DefaultColor : default);
        bool track = c.Type is DashboardElementType.Bar or DashboardElementType.Arc;
        _secondary = DashboardScreenLayout.Color(track ? c.Track : c.Stroke, screen, track ? DefaultTrack : default);
        _currentColor = DashboardScreenLayout.Color(c.CurrentColor, screen, _color);
        if (c.Type == DashboardElementType.Text && c.Text is not null) _text = new DashTemplate(c.Text, c.Missing, names);
        if (c.Value is { } value) _value = new DashValue(value, c.Direction == "centered", names);
        _cases = [.. (c.Cases ?? []).Select(k => (DashCondition.Compile(k.When, names), k.Hidden,
            k.Color is null ? (HudColor?)null : DashboardScreenLayout.Color(k.Color, screen, default),
            (track ? k.Track : k.Stroke) is { } secondary ? DashboardScreenLayout.Color(secondary, screen, default) : (HudColor?)null,
            k.Text is null ? null : new DashTemplate(k.Text, c.Missing, names), k.Fraction))];
        if (c.Type == DashboardElementType.Segments)
        {
            _zones = [.. c.Zones!.Select(z => (z.Above ?? float.NegativeInfinity, z.AboveSource is null ? -1 : names.Index(z.AboveSource), z.Offset,
                DashboardScreenLayout.Color(z.Color, screen, DefaultColor)))];
            _unlitAlpha = Math.Clamp(c.UnlitAlpha, 0f, 1f);
        }
        _pageDot = c.Type == DashboardElementType.PageDots;
    }

    internal int Slot { get; }

    internal void Evaluate(DashboardSourceValues s, ref DashElementView view)
    {
        view = default;
        if (_when is not null && !_when.Eval(s)) return;
        HudColor color = _color, secondary = _secondary;
        DashTemplate? text = _text;
        float fraction = _value?.Eval(s) ?? 0f;
        // Chaque champ prend la valeur du premier cas vrai qui le donne ; un cas vrai « hidden » masque l'élément.
        bool hasColor = false, hasSecondary = false, hasText = false, hasFraction = false;
        foreach (var k in _cases)
        {
            if (!k.When.Eval(s)) continue;
            if (k.Hidden) return;
            if (!hasColor && k.Color is { } c) { color = c; hasColor = true; }
            if (!hasSecondary && k.Secondary is { } c2) { secondary = c2; hasSecondary = true; }
            if (!hasText && k.Text is not null) { text = k.Text; hasText = true; }
            if (!hasFraction && k.Fraction is { } f) { fraction = f; hasFraction = true; }
        }
        if (_zones is not null)
        {
            // Segment : couleur de la dernière zone dépassée par son centre, allumé jusqu'à la fraction.
            float position = (_part + 0.5f) / _parts;
            HudColor zone = _zones[0].Color;
            foreach (var z in _zones)
            {
                float above = z.AboveSource >= 0 ? (s.Available[z.AboveSource] ? s.Values[z.AboveSource] : float.PositiveInfinity) : z.Above;
                if (position > above + z.Offset) zone = z.Color;
            }
            bool lit = position <= fraction;
            color = zone;
            if (!lit) color.A = (byte)MathF.Round(zone.A * _unlitAlpha);
            fraction = lit ? 1f : 0f;
        }
        if (_pageDot && _part == s.Page) color = _currentColor;
        if (_colorMix is not null && _colorMix.Eval(s, out float mix)) color = Lerp(color, _colorTo, Math.Clamp(mix, 0f, 1f));
        text?.Write(s, ref view);
        view.Color = color;
        view.Secondary = secondary;
        view.Value = fraction;
        view.OffsetX = Number(_offsetX, s, 0f);
        view.OffsetY = Number(_offsetY, s, 0f);
        view.Scale = Number(_scale, s, 1f);
        view.RotationDegrees = Number(_rotation, s, 0f);
        view.Opacity = Math.Clamp(Number(_opacity, s, 1f), 0f, 1f);
        if (_frame is not null && _frame.Eval(s, out float frame))
        {
            // Indice de l'image : partie entière, ramenée dans [0, nombre d'images[ (les négatifs bouclent aussi).
            long index = (long)MathF.Floor(Math.Clamp(frame, -1e9f, 1e9f)) % _frameCount;
            view.Frame = (ushort)(index < 0 ? index + _frameCount : index);
        }
        view.Visible = 1;
    }

    private static float Number(DashExpr? expr, DashboardSourceValues s, float fallback) =>
        expr is not null && expr.Eval(s, out float value) ? value : fallback;

    private static HudColor Lerp(HudColor a, HudColor b, float t) => new()
    {
        R = (byte)MathF.Round(a.R + (b.R - a.R) * t),
        G = (byte)MathF.Round(a.G + (b.G - a.G) * t),
        B = (byte)MathF.Round(a.B + (b.B - a.B) * t),
        A = (byte)MathF.Round(a.A + (b.A - a.A) * t)
    };
}

/// <summary>Fraction d'une barre, d'un arc ou de segments : <c>(source − min) / (max − min)</c>, bornée à [0, 1] ou à [−1, 1] centrée.</summary>
internal sealed class DashValue(DashboardValueConfiguration value, bool centered, DashNames names)
{
    private readonly DashExpr _source = DashExpr.Compile(value.Expr ?? value.Source!, names);
    private readonly int _minSource = value.MinSource is null ? -1 : names.Index(value.MinSource);
    private readonly int _maxSource = value.MaxSource is null ? -1 : names.Index(value.MaxSource);

    internal float Eval(DashboardSourceValues s)
    {
        if (!_source.Eval(s, out float current)) return 0f;
        float min = _minSource >= 0 ? s.Values[_minSource] : value.Min, max = _maxSource >= 0 ? s.Values[_maxSource] : value.Max;
        float f = (current - min) / (max - min);
        if (!float.IsFinite(f)) return 0f;
        return centered ? Math.Clamp(2f * f - 1f, -1f, 1f) : Math.Clamp(f, 0f, 1f);
    }
}

/// <summary>Modèle de texte compilé (<see cref="DashboardTextTemplate"/>), formaté sans allocation.</summary>
internal sealed class DashTemplate
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly (byte[]? Literal, int Source, bool Text, float Scale, float Offset, DashboardFormatKind Format, string Number, int Group)[] _parts;
    private readonly (int Start, int End)[] _groups;
    private readonly byte[] _missing;

    internal DashTemplate(string text, string missing, DashNames names)
    {
        DashboardTextTemplate template = DashboardTextTemplate.Parse(text, names.IsTemplateSource);
        _parts = [.. template.Parts.Select(p => (p.Literal is null ? null : System.Text.Encoding.UTF8.GetBytes(p.Literal),
            p.Source is null || DashboardSource.IsText(p.Source) ? -1 : names.Index(p.Source), p.Source is not null && DashboardSource.IsText(p.Source),
            p.Scale, p.Offset, p.Format, p.NumberFormat, p.Group))];
        _groups = new (int, int)[template.GroupCount];
        for (int g = 0; g < _groups.Length; g++)
        {
            int start = Array.FindIndex(_parts, p => p.Group == g), end = Array.FindLastIndex(_parts, p => p.Group == g) + 1;
            _groups[g] = (start, end);
        }
        _missing = System.Text.Encoding.UTF8.GetBytes(missing);
    }

    private bool Missing(DashboardSourceValues s, int index) => _parts[index] switch
    {
        { Literal: not null } => false,
        { Text: true } => !s.EngineMapNameAvailable,
        var p => !s.Available[p.Source]
    };

    internal void Write(DashboardSourceValues s, ref DashElementView view)
    {
        Span<byte> buffer = stackalloc byte[96];
        HudPublisher.Utf8Line line = new(buffer);
        for (int i = 0; i < _parts.Length; i++)
            if (_parts[i].Group < 0 && Missing(s, i))
            {
                line.Add(_missing);
                line.CopyTo(view.Text);
                return;
            }
        for (int i = 0; i < _parts.Length; i++)
        {
            int group = _parts[i].Group;
            if (group >= 0 && i == _groups[group].Start)
            {
                bool missing = false;
                for (int j = _groups[group].Start; j < _groups[group].End; j++) missing |= Missing(s, j);
                if (missing)
                {
                    line.Add(_missing);
                    i = _groups[group].End - 1;
                    continue;
                }
            }
            Append(ref line, s, i);
        }
        line.CopyTo(view.Text);
    }

    private void Append(ref HudPublisher.Utf8Line line, DashboardSourceValues s, int index)
    {
        var p = _parts[index];
        if (p.Literal is not null) { line.Add(p.Literal); return; }
        if (p.Text) { line.AddString(s.EngineMapName); return; }
        float value = s.Values[p.Source] * p.Scale + p.Offset;
        switch (p.Format)
        {
            case DashboardFormatKind.Int:
                line.AddInt((int)value, default, Inv);
                break;
            case DashboardFormatKind.Time:
            {
                double seconds = value;
                int minutes = (int)(seconds / 60d);
                line.AddInt(minutes, default, Inv);
                line.Add(":"u8);
                line.AddDouble(seconds - minutes * 60d, "00.000", Inv);
                break;
            }
            case DashboardFormatKind.Minutes:
                line.AddInt((int)(value / 60f), default, Inv);
                line.Add(" min "u8);
                line.AddInt((int)(value % 60f), "00", Inv);
                line.Add(" s"u8);
                break;
            case DashboardFormatKind.Gear:
                int gear = (int)value;
                if (gear < 0) line.Add("R"u8); else if (gear == 0) line.Add("N"u8); else line.AddInt(gear, default, Inv);
                break;
            default:
                line.AddFloat(value, p.Number, Inv);
                break;
        }
    }
}
