namespace RacingGame.Physics.Dashboard;

/// <summary>Types d'éléments d'écran (<c>type</c> d'un élément de <c>dashboardDisplay</c>).</summary>
public static class DashboardElementType
{
    public const string Rect = "rect";
    public const string Text = "text";
    public const string Bar = "bar";
    public const string Arc = "arc";
    public const string Led = "led";
    public const string Image = "image";
    /// <summary>Rangée de rectangles allumés jusqu'à une fraction ; développée par l'hôte en <c>count</c> rectangles.</summary>
    public const string Segments = "segments";
    /// <summary>Un point par page ; développé par l'hôte en une LED par page.</summary>
    public const string PageDots = "pageDots";

    public static IReadOnlyList<string> All { get; } = [Rect, Text, Bar, Arc, Led, Image, Segments, PageDots];
}

/// <summary>
/// Écran de bord décrit par les données (<c>dashboardDisplay</c> ou <c>lapTimerDisplay</c> de vehicle.json) : le maillage du modèle qui reçoit
/// l'image, sa taille, le rectangle UV, puis les pages, calques et éléments que l'hôte évalue et que les clients dessinent tels quels.
/// Aucune mise en page n'est codée : voir docs/ARCHITECTURE.md, « Écrans de bord ».
/// </summary>
public sealed class DashboardDisplayConfiguration
{
    /// <summary>Path of the screen node in the model; its meshes get the picture.</summary>
    public required string Node { get; init; }
    public int WidthPixels { get; set; } = 1024;
    public int HeightPixels { get; set; } = 512;
    /// <summary>UV of the picture's top-left corner on the mesh.</summary>
    public float[] UvOrigin { get; set; } = [0f, 0f];
    /// <summary>UV extent covered by the picture; negative values flip the axis.</summary>
    public float[] UvSize { get; set; } = [1f, 1f];
    /// <summary>The picture's horizontal axis follows the mesh's V and its vertical axis the mesh's U; <see cref="UvOrigin"/> and <see cref="UvSize"/> are then (V, U).</summary>
    public bool UvTransposed { get; init; }
    /// <summary>Couleur du fond.</summary>
    public string Background { get; set; } = "#040508";
    /// <summary>Fichier de police TrueType de l'écran, relatif au paquet du véhicule ; absent = police par défaut du client.</summary>
    public string? FontFile { get; init; }
    /// <summary>Palette nommée de l'écran.</summary>
    public Dictionary<string, string>? Colors { get; init; }
    /// <summary>Pages, dans l'ordre de défilement.</summary>
    public List<DashboardPageConfiguration> Pages { get; set; } = [];
    /// <summary>Page affichée d'abord ; la première sans valeur.</summary>
    public string? FirstPage { get; init; }
    /// <summary>Calques dessinés sur toutes les pages, après la page, dans l'ordre.</summary>
    public List<DashboardLayerConfiguration>? Layers { get; init; }
    /// <summary>Cadre de la notification d'une valeur changée ; absent = cadre par défaut.</summary>
    public DashboardNoticeConfiguration? Notice { get; init; }
    /// <summary>Valeurs locales nommées : expressions (<see cref="DashboardExpression"/>) évaluées dans l'ordre à chaque image, utilisables comme sources.</summary>
    public Dictionary<string, string>? Values { get; init; }
    /// <summary>Interpolations nommées : valeurs qui rejoignent en douceur leur cible, utilisables comme sources.</summary>
    public Dictionary<string, DashboardAnimationConfiguration>? Animations { get; init; }

    /// <summary>Valeurs locales au plus par écran (cadence : évaluées à chaque image).</summary>
    public const int MaxValues = 64;
    /// <summary>Interpolations au plus par écran (cadence : évaluées à chaque image).</summary>
    public const int MaxAnimations = 32;

    /// <summary>Noms des sources locales : valeurs, puis interpolations.</summary>
    public IReadOnlyList<string> LocalNames => [.. (Values?.Keys ?? Enumerable.Empty<string>()), .. (Animations?.Keys ?? Enumerable.Empty<string>())];

    private bool IsSource(string name) => DashboardSource.IndexOf(name) >= 0 || LocalNames.Contains(name);

    private bool IsTemplateSource(string name) => DashboardSource.IsText(name) || IsSource(name);

    /// <summary>Identifiants des pages, dans l'ordre.</summary>
    public IReadOnlyList<string> PageIds => [.. Pages.Select(page => page.Id)];

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Node))
            throw Fail("dashboardDisplay.node", "is required");
        if (WidthPixels is < 128 or > 4096 || HeightPixels is < 64 or > 4096)
            throw Fail("dashboardDisplay", "widthPixels and heightPixels must be between 128 and 4096");
        if (UvOrigin is not { Length: 2 } || UvSize is not { Length: 2 } ||
            !UvOrigin.All(float.IsFinite) || !UvSize.All(float.IsFinite) || UvSize.Any(size => MathF.Abs(size) < 1e-4f))
            throw Fail("dashboardDisplay", "uvOrigin and uvSize need two finite values, with a non-zero size");
        RequireColor(Background, "background");
        if (FontFile is not null && (FontFile.Length == 0 || Path.IsPathRooted(FontFile)))
            throw Fail("dashboardDisplay.fontFile", "must be a path relative to the vehicle package");
        if (Colors is not null)
            foreach ((string name, string value) in Colors)
                if (name.StartsWith('#') || !DashboardScreenColor.TryParse(value, null, out _))
                    throw Fail($"dashboardDisplay.colors.{name}", "needs a name without '#' and a #RRGGBB or #RRGGBBAA value");
        if ((Values?.Count ?? 0) > MaxValues || (Animations?.Count ?? 0) > MaxAnimations)
            throw Fail("dashboardDisplay", $"at most {MaxValues} values and {MaxAnimations} animations");
        foreach (string name in LocalNames)
            if (name.Length == 0 || !char.IsLetter(name[0]) || !name.All(char.IsLetterOrDigit) || DashboardSource.IsKnown(name))
                throw Fail($"dashboardDisplay.values/animations.{name}", "needs a letter-and-digit name that is not a catalogue source");
        if (LocalNames.Distinct().Count() != LocalNames.Count) throw Fail("dashboardDisplay.values/animations", "names must be distinct");
        foreach ((string name, string expression) in Values ?? [])
            Expression(expression, $"values.{name}");
        foreach ((string name, DashboardAnimationConfiguration animation) in Animations ?? [])
        {
            Expression(animation.Target, $"animations.{name}.target");
            if (!(animation.DurationSeconds > 0f) || animation.DurationSeconds > 60f) throw Fail($"dashboardDisplay.animations.{name}", "durationSeconds must be in ]0, 60]");
            if (!DashboardAnimationConfiguration.Easings.Contains(animation.Easing))
                throw Fail($"dashboardDisplay.animations.{name}.easing", $"must be one of {string.Join(", ", DashboardAnimationConfiguration.Easings)}");
        }
        IReadOnlyList<string> ids = PageIds;
        if (ids.Count == 0 || ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Count)
            throw Fail("dashboardDisplay.pages", "must list at least one page, with distinct non-empty ids");
        if (FirstPage is not null && !ids.Contains(FirstPage))
            throw Fail("dashboardDisplay.firstPage", "must be one of the pages");
        foreach (DashboardPageConfiguration page in Pages)
            foreach (DashboardScreenElementConfiguration element in page.Elements)
                ValidateElement(element, $"pages.{page.Id}");
        for (int i = 0; i < (Layers?.Count ?? 0); i++)
        {
            DashboardLayerConfiguration layer = Layers![i];
            if (layer.When is not null) ValidateCondition(layer.When, $"layers[{i}].when");
            foreach (DashboardScreenElementConfiguration element in layer.Elements)
                ValidateElement(element, $"layers[{i}]");
        }
        if (Notice is { } notice)
        {
            if (!float.IsFinite(notice.X) || !float.IsFinite(notice.Y) || notice.W <= 0f || notice.H <= 0f || notice.Size <= 0f || notice.MaxLines < 1)
                throw Fail("dashboardDisplay.notice", "needs a positive box, size and maxLines");
            RequireColor(notice.Color, "notice.color");
            RequireColor(notice.Stroke, "notice.stroke");
            RequireColor(notice.TextColor, "notice.textColor");
            RequireAlign(notice.Align, "notice.align");
        }
    }

    private void ValidateElement(DashboardScreenElementConfiguration e, string where)
    {
        if (!DashboardElementType.All.Contains(e.Type))
            throw Fail(where, $"unknown element type '{e.Type}' (known: {string.Join(", ", DashboardElementType.All)})");
        where = $"{where}.{e.Type}";
        if (!float.IsFinite(e.X) || !float.IsFinite(e.Y) || !float.IsFinite(e.W) || !float.IsFinite(e.H) || e.W < 0f || e.H < 0f)
            throw Fail(where, "x, y, w and h must be finite, w and h not negative");
        RequireAlign(e.Align, where + ".align");
        if (e.Color is not null) RequireColor(e.Color, where + ".color");
        if (e.Stroke is not null) RequireColor(e.Stroke, where + ".stroke");
        if (e.Track is not null) RequireColor(e.Track, where + ".track");
        if (e.CurrentColor is not null) RequireColor(e.CurrentColor, where + ".currentColor");
        if (e.When is not null) ValidateCondition(e.When, where + ".when");
        if (e.Value is not null) ValidateValue(e.Value, where + ".value");
        if (e.ColorTo is not null) RequireColor(e.ColorTo, where + ".colorTo");
        if ((e.ColorTo is null) != (e.ColorMix is null)) throw Fail(where, "colorTo and colorMix go together");
        if (e.ColorMix is not null) Expression(e.ColorMix, where + ".colorMix");
        if (e.Transform is { } t)
            foreach ((string? expression, string field) in new[] { (t.OffsetX, "offsetX"), (t.OffsetY, "offsetY"), (t.Scale, "scale"), (t.RotationDeg, "rotationDeg"), (t.Opacity, "opacity") })
                if (expression is not null) Expression(expression, $"{where}.transform.{field}");
        foreach (DashboardCaseConfiguration c in e.Cases ?? [])
        {
            ValidateCondition(c.When, where + ".cases.when");
            if (c.Text is not null) DashboardTextTemplate.Parse(c.Text, IsTemplateSource);
            if (c.Color is not null) RequireColor(c.Color, where + ".cases.color");
            if (c.Stroke is not null) RequireColor(c.Stroke, where + ".cases.stroke");
            if (c.Track is not null) RequireColor(c.Track, where + ".cases.track");
        }
        switch (e.Type)
        {
            case DashboardElementType.Text:
                if (e.Text is null) throw Fail(where, "needs text");
                DashboardTextTemplate.Parse(e.Text, IsTemplateSource);
                if (e.Size <= 0f || e.MaxLines < 1) throw Fail(where, "needs a positive size and maxLines");
                if (e.Font is not ("default" or "sevenSegment")) throw Fail(where + ".font", "must be default or sevenSegment");
                break;
            case DashboardElementType.Bar or DashboardElementType.Arc or DashboardElementType.Segments:
                if (e.Value is null) throw Fail(where, "needs value");
                if (e.W <= 0f || e.H <= 0f) throw Fail(where, "needs a positive w and h");
                if (e.Direction is not ("right" or "left" or "up" or "down" or "centered")) throw Fail(where + ".direction", "must be right, left, up, down or centered");
                if (e.Type == DashboardElementType.Segments)
                {
                    if (e.Count is < 1 or > 64 || e.Gap < 0f) throw Fail(where, "count must be 1 to 64, gap not negative");
                    if (e.Zones is not { Count: > 0 }) throw Fail(where, "needs zones");
                    foreach (DashboardZoneConfiguration zone in e.Zones)
                    {
                        RequireColor(zone.Color, where + ".zones.color");
                        if (zone.AboveSource is not null) RequireSource(zone.AboveSource, where + ".zones.aboveSource");
                    }
                }
                break;
            case DashboardElementType.PageDots:
                if (e.Radius <= 0f || e.Gap < 0f) throw Fail(where, "needs a positive radius");
                break;
            case DashboardElementType.Image:
                IReadOnlyList<string> images = e.ImagePaths;
                if (images.Count == 0 || images.Count > 256 || images.Any(path => string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path)))
                    throw Fail(where, "needs image or images (1 to 256 paths relative to the vehicle package)");
                if (e.Frame is not null) Expression(e.Frame, where + ".frame");
                break;
        }
    }

    private void ValidateValue(DashboardValueConfiguration value, string where)
    {
        if ((value.Source is null) == (value.Expr is null)) throw Fail(where, "needs source or expr");
        if (value.Source is not null) RequireSource(value.Source, where + ".source");
        if (value.Expr is not null) Expression(value.Expr, where + ".expr");
        if (value.MinSource is not null) RequireSource(value.MinSource, where + ".minSource");
        if (value.MaxSource is not null) RequireSource(value.MaxSource, where + ".maxSource");
        if (value.MinSource is null && value.MaxSource is null && value.Min == value.Max) throw Fail(where, "min and max must differ");
    }

    private void ValidateCondition(DashboardConditionConfiguration c, string where)
    {
        int kinds = (c.Source is not null ? 1 : 0) + (c.All is not null ? 1 : 0) + (c.Any is not null ? 1 : 0) + (c.Not is not null ? 1 : 0)
            + (c.BlinkHz is not null ? 1 : 0) + (c.Page is not null ? 1 : 0);
        if (kinds != 1) throw Fail(where, "needs exactly one of source, all, any, not, blinkHz, page");
        if (c.Source is not null && DashboardSource.IsText(c.Source))
        {
            if (c.Available is null || c.Op is not null || c.ChangedWithinSeconds is not null)
                throw Fail(where, $"the text source '{c.Source}' only takes available");
        }
        else if (c.Source is not null)
        {
            RequireSource(c.Source, where + ".source");
            if (c.Op is not null && c.Op is not ("<" or "<=" or ">" or ">=" or "==" or "!="))
                throw Fail(where + ".op", "must be <, <=, >, >=, == or !=");
            if (c.Op is not null && (c.Value is null) == (c.Ref is null)) throw Fail(where, "a comparison needs value or ref");
            if (c.Ref is not null) RequireSource(c.Ref, where + ".ref");
            if (c.ChangedWithinSeconds is { } seconds && seconds <= 0f) throw Fail(where, "changedWithinSeconds must be positive");
        }
        if (c.BlinkHz is { } hz && hz <= 0f) throw Fail(where, "blinkHz must be positive");
        if (c.Page is not null && !PageIds.Contains(c.Page)) throw Fail(where + ".page", $"unknown page '{c.Page}'");
        foreach (DashboardConditionConfiguration child in (c.All ?? []).Concat(c.Any ?? []))
            ValidateCondition(child, where);
        if (c.Not is not null) ValidateCondition(c.Not, where + ".not");
    }

    private void RequireSource(string name, string where)
    {
        if (!IsSource(name))
            throw Fail(where, $"unknown source '{name}' (see DashboardSource, values, animations)");
    }

    private void Expression(string expression, string where)
    {
        try { DashboardExpression.Parse(expression, IsSource); }
        catch (InvalidDataException exception) { throw Fail("dashboardDisplay." + where, exception.Message); }
    }

    private void RequireColor(string? color, string where)
    {
        if (!DashboardScreenColor.TryParse(color, Colors, out _))
            throw Fail("dashboardDisplay." + where, $"'{color}' is neither #RRGGBB, #RRGGBBAA nor a name of colors");
    }

    private static void RequireAlign(string align, string where)
    {
        if (align is not ("left" or "center" or "right")) throw Fail(where, "must be left, center or right");
    }

    private static InvalidDataException Fail(string where, string message) => new($"{where}: {message}.");
}

/// <summary>Une page : identifiant et éléments, dessinés dans l'ordre.</summary>
public sealed class DashboardPageConfiguration
{
    public required string Id { get; init; }
    public List<DashboardScreenElementConfiguration> Elements { get; set; } = [];
}

/// <summary>Calque dessiné sur toutes les pages tant que <see cref="When"/> est vrai ; <see cref="HidesPage"/> masque la page et les calques précédents.</summary>
public sealed class DashboardLayerConfiguration
{
    public DashboardConditionConfiguration? When { get; init; }
    public bool HidesPage { get; init; }
    public List<DashboardScreenElementConfiguration> Elements { get; set; } = [];
}

/// <summary>Élément d'écran ; les champs utiles dépendent de <see cref="Type"/> (<see cref="DashboardElementType"/>). Coordonnées en pixels de l'image.</summary>
public sealed class DashboardScreenElementConfiguration
{
    public required string Type { get; init; }
    public float X { get; init; }
    /// <summary>Haut de la boîte ; ligne de base pour un texte de police <c>default</c>.</summary>
    public float Y { get; init; }
    public float W { get; init; }
    public float H { get; init; }
    /// <summary>Modèle de texte (<see cref="DashboardTextTemplate"/>).</summary>
    public string? Text { get; init; }
    public float Size { get; set; } = 24f;
    /// <summary><c>left</c> (x = bord gauche), <c>center</c> (x = centre), <c>right</c> (x = bord droit) ; w = largeur de la boîte.</summary>
    public string Align { get; set; } = "left";
    /// <summary><c>default</c> (police de l'écran) ou <c>sevenSegment</c> (chiffres à sept segments, y = haut, size = hauteur).</summary>
    public string Font { get; set; } = "default";
    public int MaxLines { get; set; } = 1;
    /// <summary>Texte affiché à la place du modèle (ou de son groupe) quand une source manque.</summary>
    public string Missing { get; set; } = "—";
    /// <summary>Couleur principale : texte, remplissage d'un rectangle, d'une barre, d'une LED, teinte d'une image, points des pages non affichées.</summary>
    public string? Color { get; init; }
    /// <summary>Contour d'un rectangle ou d'une LED.</summary>
    public string? Stroke { get; init; }
    public float StrokeWidth { get; set; } = 2f;
    /// <summary>Fond d'une barre ou d'un arc ; défaut blanc à 10 %.</summary>
    public string? Track { get; init; }
    public DashboardValueConfiguration? Value { get; init; }
    /// <summary>Barre : <c>right</c>, <c>left</c>, <c>up</c>, <c>down</c> ou <c>centered</c> (fraction de −1 à 1 depuis le milieu).</summary>
    public string Direction { get; set; } = "right";
    public float StartDeg { get; set; } = 135f;
    public float EndDeg { get; set; } = 405f;
    public float Thickness { get; set; } = 8f;
    /// <summary>Segments : nombre ; pageDots : sans objet.</summary>
    public int Count { get; set; } = 10;
    public float Gap { get; set; } = 3f;
    public float Radius { get; set; } = 6f;
    public List<DashboardZoneConfiguration>? Zones { get; init; }
    /// <summary>Opacité relative d'un segment éteint.</summary>
    public float UnlitAlpha { get; set; } = 0.12f;
    /// <summary>pageDots : couleur du point de la page affichée.</summary>
    public string? CurrentColor { get; init; }
    /// <summary>Image : chemin relatif au paquet du véhicule.</summary>
    public string? Image { get; init; }
    /// <summary>Séquence d'images : chemins relatifs au paquet ; l'image affichée est <see cref="Frame"/> modulo leur nombre.</summary>
    public List<string>? Images { get; init; }
    /// <summary>Expression de l'indice d'image d'une séquence (partie entière), par exemple <c>clockSeconds * 12</c> ou une source ; 0 sans valeur.</summary>
    public string? Frame { get; init; }
    /// <summary>Transformation animable de l'élément (expressions).</summary>
    public DashboardTransformConfiguration? Transform { get; init; }
    /// <summary>Couleur vers laquelle <see cref="Color"/> (après les cas) est mélangée selon <see cref="ColorMix"/>.</summary>
    public string? ColorTo { get; init; }
    /// <summary>Expression du mélange de couleur, bornée à [0, 1].</summary>
    public string? ColorMix { get; init; }

    /// <summary>Images de l'élément : <see cref="Images"/>, sinon <see cref="Image"/>.</summary>
    public IReadOnlyList<string> ImagePaths => Images is { Count: > 0 } ? Images : Image is null ? [] : [Image];
    public DashboardConditionConfiguration? When { get; init; }
    public List<DashboardCaseConfiguration>? Cases { get; init; }
}

/// <summary>Fraction d'une barre : <c>(source − min) / (max − min)</c> bornée ; la valeur est une source ou une expression (<see cref="Expr"/>),
/// min et max des nombres ou des sources.</summary>
public sealed class DashboardValueConfiguration
{
    public string? Source { get; init; }
    public string? Expr { get; init; }
    public float Min { get; set; }
    public string? MinSource { get; init; }
    public float Max { get; set; } = 1f;
    public string? MaxSource { get; init; }
}

/// <summary>Zone de couleur d'un élément <c>segments</c> : s'applique aux segments dont le centre (0 à 1) dépasse <c>above</c> (ou la source + décalage).</summary>
public sealed class DashboardZoneConfiguration
{
    public float? Above { get; init; }
    public string? AboveSource { get; init; }
    public float Offset { get; init; }
    public required string Color { get; init; }
}

/// <summary>Cas d'un élément : le premier dont la condition est vraie remplace texte, couleurs ou fraction, ou masque l'élément.</summary>
public sealed class DashboardCaseConfiguration
{
    public required DashboardConditionConfiguration When { get; init; }
    public string? Text { get; init; }
    public string? Color { get; init; }
    public string? Stroke { get; init; }
    public string? Track { get; init; }
    public float? Fraction { get; init; }
    public bool Hidden { get; init; }
}

/// <summary>
/// Condition : une seule de <see cref="Source"/> (vraie si disponible et &gt; 0,5 ; ou <see cref="Available"/> ; ou comparaison
/// <see cref="Op"/> à <see cref="Value"/> ou à <see cref="Ref"/> + <see cref="Offset"/> ; ou changement depuis moins de
/// <see cref="ChangedWithinSeconds"/>), <see cref="All"/>, <see cref="Any"/>, <see cref="Not"/>, <see cref="BlinkHz"/> (phase allumée d'un
/// clignotant) ou <see cref="Page"/> (page affichée).
/// </summary>
public sealed class DashboardConditionConfiguration
{
    public string? Source { get; init; }
    public bool? Available { get; init; }
    public string? Op { get; init; }
    public float? Value { get; init; }
    public string? Ref { get; init; }
    public float Offset { get; init; }
    public float? ChangedWithinSeconds { get; init; }
    public List<DashboardConditionConfiguration>? All { get; init; }
    public List<DashboardConditionConfiguration>? Any { get; init; }
    public DashboardConditionConfiguration? Not { get; init; }
    public float? BlinkHz { get; init; }
    public string? Page { get; init; }
}

/// <summary>Cadre de la notification d'une valeur changée (texte des événements de l'hôte).</summary>
public sealed class DashboardNoticeConfiguration
{
    public float X { get; init; }
    public float Y { get; init; }
    public float W { get; init; }
    public float H { get; init; }
    public string Color { get; set; } = "#000000E0";
    public string Stroke { get; set; } = "#4CE6F2";
    public float StrokeWidth { get; set; } = 3f;
    public string TextColor { get; set; } = "#F2F7FF";
    public float Size { get; set; } = 56f;
    /// <summary>Ligne de base du texte depuis le haut du cadre.</summary>
    public float TextY { get; init; }
    /// <summary>Marge horizontale du texte dans le cadre.</summary>
    public float Padding { get; init; }
    public string Align { get; set; } = "center";
    public int MaxLines { get; set; } = 1;
    /// <summary>Le cadre s'estompe à la fin de la notification.</summary>
    public bool Fade { get; init; }
}

/// <summary>Interpolation : la valeur rejoint <see cref="Target"/> (expression) en <see cref="DurationSeconds"/> selon <see cref="Easing"/> ;
/// une nouvelle cible repart de la valeur courante.</summary>
public sealed class DashboardAnimationConfiguration
{
    public static IReadOnlyList<string> Easings { get; } = ["linear", "easeIn", "easeOut", "easeInOut"];

    public required string Target { get; init; }
    public float DurationSeconds { get; set; } = 0.2f;
    public string Easing { get; set; } = "easeOut";
}

/// <summary>
/// Transformation animable d'un élément : chaque champ est une expression. Décalage (px), échelle (1 = taille d'origine), rotation (degrés,
/// sens horaire), opacité (0 à 1) ; autour du pivot (px depuis le coin haut gauche de la boîte ; défaut le centre de la boîte).
/// </summary>
public sealed class DashboardTransformConfiguration
{
    public string? OffsetX { get; init; }
    public string? OffsetY { get; init; }
    public string? Scale { get; init; }
    public string? RotationDeg { get; init; }
    public string? Opacity { get; init; }
    public float? PivotX { get; init; }
    public float? PivotY { get; init; }
}
