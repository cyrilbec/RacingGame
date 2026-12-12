using RacingGame.Physics.Configuration;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>Élément développé : sa configuration, sa primitive, sa boîte et son créneau dans <c>DashboardScreenView.Elements</c> ;
/// <see cref="Part"/> numérote un segment ou un point de page (0 sinon).</summary>
internal sealed record DashExpandedElement(DashboardScreenElementConfiguration Config, DashboardPrimitiveKind Kind, int Slot, float X, float Y, float W, float H,
    int Part, int Parts);

internal sealed record DashExpandedLayer(DashboardLayerConfiguration Config, IReadOnlyList<DashExpandedElement> Elements);

/// <summary>Écran développé : éléments de chaque page et des calques, créneaux de <see cref="SlotStart"/> à <see cref="SlotStart"/> + <see cref="SlotCount"/>.</summary>
internal sealed record DashExpandedScreen(DashboardDisplayConfiguration Config, IReadOnlyList<IReadOnlyList<DashExpandedElement>> Pages,
    IReadOnlyList<DashExpandedLayer> Layers, int SlotStart, int SlotCount);

/// <summary>
/// Développe les écrans du manifeste en primitives (segments et points de pages compris) et leur attribue les créneaux de la vue :
/// écran principal puis second écran ; dans un écran, les calques puis la page, toutes les pages partageant la même plage.
/// Seul point de calcul des créneaux : la description (<see cref="VehicleConfigurationInfo"/>) et l'évaluation (<see cref="DashboardScreenProgram"/>) l'utilisent.
/// </summary>
internal static class DashboardScreenLayout
{
    internal static (DashExpandedScreen? Main, DashExpandedScreen? LapTimer) Expand(VehiclePackageDefinition definition) =>
        Expand(definition.DashboardDisplay, definition.LapTimerDisplay);

    internal static (DashExpandedScreen? Main, DashExpandedScreen? LapTimer) Expand(DashboardDisplayConfiguration? main, DashboardDisplayConfiguration? lapTimer)
    {
        DashExpandedScreen? first = main is null ? null : Expand(main, 0);
        DashExpandedScreen? second = lapTimer is null ? null : Expand(lapTimer, first?.SlotCount ?? 0);
        int total = (first?.SlotCount ?? 0) + (second?.SlotCount ?? 0);
        if (total > DashElements.MaxElements)
            throw new InvalidDataException($"dashboardDisplay et lapTimerDisplay : {total} éléments (calques + plus grande page), au plus {DashElements.MaxElements}.");
        return (first, second);
    }

    private static DashExpandedScreen Expand(DashboardDisplayConfiguration config, int start)
    {
        int pageCount = config.Pages.Count, slot = start;
        List<DashExpandedLayer> layers = [];
        foreach (DashboardLayerConfiguration layer in config.Layers ?? [])
        {
            List<DashExpandedElement> elements = [];
            foreach (DashboardScreenElementConfiguration element in layer.Elements) Add(element, pageCount, ref slot, elements);
            layers.Add(new DashExpandedLayer(layer, elements));
        }
        int pageStart = slot, largest = 0;
        List<IReadOnlyList<DashExpandedElement>> pages = [];
        foreach (DashboardPageConfiguration page in config.Pages)
        {
            int next = pageStart;
            List<DashExpandedElement> elements = [];
            foreach (DashboardScreenElementConfiguration element in page.Elements) Add(element, pageCount, ref next, elements);
            pages.Add(elements);
            largest = Math.Max(largest, next - pageStart);
        }
        return new DashExpandedScreen(config, pages, layers, start, pageStart - start + largest);
    }

    private static void Add(DashboardScreenElementConfiguration e, int pageCount, ref int slot, List<DashExpandedElement> into)
    {
        switch (e.Type)
        {
            case DashboardElementType.Segments:
            {
                bool vertical = e.Direction is "up" or "down";
                float length = vertical ? e.H : e.W;
                float size = (length - e.Gap * (e.Count - 1)) / e.Count;
                for (int i = 0; i < e.Count; i++)
                {
                    float offset = i * (size + e.Gap);
                    (float x, float y, float w, float h) = e.Direction switch
                    {
                        "left" => (e.X + e.W - offset - size, e.Y, size, e.H),
                        "up" => (e.X, e.Y + e.H - offset - size, e.W, size),
                        "down" => (e.X, e.Y + offset, e.W, size),
                        _ => (e.X + offset, e.Y, size, e.H)
                    };
                    into.Add(new DashExpandedElement(e, DashboardPrimitiveKind.Rect, slot++, x, y, w, h, i, e.Count));
                }
                break;
            }
            case DashboardElementType.PageDots:
                // x, y : centre du premier point (left), du dernier (right) ou du milieu de la rangée (center).
                for (int i = 0; i < pageCount; i++)
                {
                    float center = e.Align switch
                    {
                        "right" => e.X - (pageCount - 1 - i) * e.Gap,
                        "center" => e.X + (i - (pageCount - 1) / 2f) * e.Gap,
                        _ => e.X + i * e.Gap
                    };
                    into.Add(new DashExpandedElement(e, DashboardPrimitiveKind.Led, slot++, center - e.Radius, e.Y - e.Radius, 2f * e.Radius, 2f * e.Radius, i, pageCount));
                }
                break;
            default:
                DashboardPrimitiveKind kind = e.Type switch
                {
                    DashboardElementType.Text => DashboardPrimitiveKind.Text,
                    DashboardElementType.Bar => DashboardPrimitiveKind.Bar,
                    DashboardElementType.Arc => DashboardPrimitiveKind.Arc,
                    DashboardElementType.Led => DashboardPrimitiveKind.Led,
                    DashboardElementType.Image => DashboardPrimitiveKind.Image,
                    _ => DashboardPrimitiveKind.Rect
                };
                into.Add(new DashExpandedElement(e, kind, slot++, e.X, e.Y, e.W, e.H, 0, 1));
                break;
        }
    }

    /// <summary>Couleur résolue (palette de l'écran ou hexadécimal) ; <paramref name="fallback"/> sans valeur.</summary>
    internal static HudColor Color(string? text, DashboardDisplayConfiguration config, HudColor fallback) =>
        DashboardScreenColor.TryParse(text, config.Colors, out var c) ? new HudColor { R = c.R, G = c.G, B = c.B, A = c.A } : fallback;

    internal static DashboardTextAlign Align(string align) => align switch
    {
        "center" => DashboardTextAlign.Center,
        "right" => DashboardTextAlign.Right,
        _ => DashboardTextAlign.Left
    };

    internal static DashboardBarDirection Direction(string direction) => direction switch
    {
        "left" => DashboardBarDirection.Left,
        "up" => DashboardBarDirection.Up,
        "down" => DashboardBarDirection.Down,
        "centered" => DashboardBarDirection.Centered,
        _ => DashboardBarDirection.Right
    };

    /// <summary>Texte constant d'un élément texte : modèle sans source et aucun cas qui change le texte ; null sinon.</summary>
    internal static string? FixedText(DashboardScreenElementConfiguration e)
    {
        if (e.Type != DashboardElementType.Text || e.Text is null || (e.Cases?.Any(c => c.Text is not null) ?? false)) return null;
        DashboardTextTemplate template = DashboardTextTemplate.Parse(e.Text);
        return template.IsFixed ? template.FixedText : null;
    }

    /// <summary>Description de l'écran pour les clients (<see cref="DashboardDisplayInfo"/>) ; <paramref name="withNotice"/> donne le cadre par défaut
    /// à un écran sans <c>notice</c> (l'écran principal, seul à recevoir les notifications).</summary>
    internal static DashboardDisplayInfo Describe(DashExpandedScreen screen, bool withNotice)
    {
        DashboardDisplayConfiguration c = screen.Config;
        DashboardElementInfo Info(DashExpandedElement e) => new(e.Kind, e.Slot, e.X, e.Y, e.W, e.H,
            e.Kind == DashboardPrimitiveKind.Text ? FixedText(e.Config) : null, e.Config.Size, Align(e.Config.Align),
            e.Config.Font == "sevenSegment" ? DashboardFont.SevenSegment : DashboardFont.Default, e.Config.MaxLines,
            e.Config.Stroke is null ? 0f : e.Config.StrokeWidth, Direction(e.Config.Direction), e.Config.StartDeg, e.Config.EndDeg,
            e.Config.Thickness, e.Kind == DashboardPrimitiveKind.Image ? e.Config.ImagePaths : [],
            e.X + (e.Config.Transform?.PivotX ?? e.W / 2f), e.Y + (e.Config.Transform?.PivotY ?? e.H / 2f));
        DashboardNoticeInfo? notice = !withNotice && c.Notice is null ? null : c.Notice is { } n
            ? new DashboardNoticeInfo(n.X, n.Y, n.W, n.H, Color(n.Color, c, default), Color(n.Stroke, c, default), n.StrokeWidth,
                Color(n.TextColor, c, default), n.Size, n.TextY, n.Padding, Align(n.Align), n.MaxLines, n.Fade)
            // Cadre par défaut : centré, s'estompe.
            : new DashboardNoticeInfo(c.WidthPixels * 0.12f, c.HeightPixels * 0.3f, c.WidthPixels * 0.76f, c.HeightPixels * 0.32f,
                Color("#000000E0", c, default), Color("#4CE6F2", c, default), 3f, Color("#F2F7FF", c, default), 56f,
                c.HeightPixels * 0.16f + 22f, 0f, DashboardTextAlign.Center, 1, true);
        return new DashboardDisplayInfo(c.Node, c.WidthPixels, c.HeightPixels, [.. c.UvOrigin], [.. c.UvSize], c.UvTransposed, [.. c.PageIds],
            c.FirstPage, Color(c.Background, c, default), c.FontFile,
            [.. c.Pages.Select((page, i) => new DashboardPageInfo(page.Id, [.. screen.Pages[i].Select(Info)]))],
            [.. screen.Layers.SelectMany(layer => layer.Elements).Select(Info)], notice);
    }
}
