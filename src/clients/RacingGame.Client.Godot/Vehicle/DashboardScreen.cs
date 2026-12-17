using System.Runtime.InteropServices;
using Godot;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Dessine un écran de bord décrit par <see cref="DashboardDisplayInfo"/> (JSON du véhicule résolu par l'hôte) dans un <see cref="SubViewport"/> :
/// les éléments de la page affichée puis ceux des calques, chacun avec les valeurs publiées dans <c>DashboardScreenView.Elements[Slot]</c>.
/// Aucune règle : primitives de docs/ARCHITECTURE.md (« Écrans de bord ») seulement, identiques pour tout véhicule.
/// </summary>
internal sealed partial class DashboardScreen : Control
{
    private readonly DashboardDisplayInfo _info;
    private readonly bool _lapTimer;
    private readonly string? _packageDirectory;
    private readonly Dictionary<string, Texture2D?> _images = [];
    private Font _font = null!;
    private DashboardScreenView _screen;
    private double _clock;
    private double _noticeUntil;
    private string _notice = "";
    private int _page;
    private bool _noticeDrawn;
    // Cases lues par chaque page (calques compris), la dernière entrée pour une page sans mise en page : seules elles décident d'un redessin.
    private int[]?[]? _slots;
    private readonly Utf8TextCache[] _texts = new Utf8TextCache[DashElements.MaxElements];

    /// <param name="lapTimer">Second écran : sa page est <c>LapTimerPage</c> au lieu de <c>Page</c>.</param>
    /// <param name="packageDirectory">Dossier du paquet du véhicule, base des chemins de police et d'images.</param>
    public DashboardScreen(DashboardDisplayInfo info, bool lapTimer, string? packageDirectory)
    {
        _info = info;
        _lapTimer = lapTimer;
        _packageDirectory = packageDirectory;
        _page = info.FirstPage is null ? 0 : Math.Max(0, info.Pages.ToList().IndexOf(info.FirstPage));
    }

    public string CurrentPage => _info.Pages.Count == 0 ? "" : _info.Pages[_page];
    public int PageCount => _info.Pages.Count;

    public override void _Ready()
    {
        _font = LoadFont() ?? ThemeDB.FallbackFont;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private Font? LoadFont()
    {
        if (_info.FontFile is null || _packageDirectory is null) return null;
        string path = _packageDirectory.PathJoin(_info.FontFile).SimplifyPath();
        FontFile font = new();
        if (global::Godot.FileAccess.FileExists(path) && font.LoadDynamicFont(path) == Error.Ok) return font;
        GD.PushWarning($"Dashboard font not found, default font used: {path}");
        return null;
    }

    /// <summary>Outils de vérification seulement : page montrée jusqu'à la prochaine image, dont la page vient de l'hôte.</summary>
    public void SetPage(int index)
    {
        _page = Math.Clamp(index, 0, Math.Max(0, _info.Pages.Count - 1));
        QueueRedraw();
    }

    public bool ShowPage(string page)
    {
        int index = _info.Pages.ToList().IndexOf(page);
        if (index < 0) return false;
        SetPage(index);
        return true;
    }

    public void Notify(string text, double clock)
    {
        _notice = text;
        _noticeUntil = clock + PresentationConstants.DashboardNoticeSeconds;
    }

    /// <summary>
    /// Retient l'image publiée par l'hôte : page et valeurs des éléments. Redessine seulement si la page ou une valeur lue par elle change,
    /// ou tant qu'une notification est affichée (estompage), plus une fois pour l'effacer.
    /// </summary>
    public void Present(in DashboardScreenView screen, double clock)
    {
        int page = _lapTimer ? screen.LapTimerPage : screen.Page;
        int shown = _info.Pages.Count > 0 ? Math.Min(page, _info.Pages.Count - 1) : _page;
        bool redraw = shown != _page || _noticeDrawn || (_info.Notice is not null && clock < _noticeUntil) || !SameValues(in screen, shown);
        _screen = screen;
        _clock = clock;
        _page = shown;
        if (redraw) QueueRedraw();
    }

    private bool SameValues(in DashboardScreenView next, int page)
    {
        foreach (int slot in Slots(page))
            if (!Bytes(in _screen.Elements[slot]).SequenceEqual(Bytes(in next.Elements[slot]))) return false;
        return true;
    }

    private static ReadOnlySpan<byte> Bytes(in DashElementView element) => MemoryMarshal.AsBytes(new ReadOnlySpan<DashElementView>(in element));

    private int[] Slots(int page)
    {
        int index = Math.Min(page, _info.PageLayouts.Count);
        _slots ??= new int[]?[_info.PageLayouts.Count + 1];
        return _slots[index] ??= [.. (index < _info.PageLayouts.Count ? _info.PageLayouts[index].Elements : Enumerable.Empty<DashboardElementInfo>())
            .Concat(_info.Layers).Select(e => e.Slot).Where(slot => slot >= 0 && slot < DashElements.MaxElements).Distinct()];
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), ToColor(_info.Background));
        if (_page < _info.PageLayouts.Count)
        {
            IReadOnlyList<DashboardElementInfo> page = _info.PageLayouts[_page].Elements;
            for (int i = 0; i < page.Count; i++) DrawElement(page[i]);
        }
        IReadOnlyList<DashboardElementInfo> layers = _info.Layers;
        for (int i = 0; i < layers.Count; i++) DrawElement(layers[i]);
        _noticeDrawn = _info.Notice is not null && _clock < _noticeUntil;
        if (_noticeDrawn) DrawNotice(_info.Notice!);
    }

    // ---------------------------------------------------------------- primitives

    private void DrawElement(DashboardElementInfo e)
    {
        if (e.Slot < 0 || e.Slot >= DashElements.MaxElements) return;
        ref readonly DashElementView view = ref _screen.Elements[e.Slot];
        if (view.Visible == 0 || view.Opacity <= 0f) return;
        Color color = ToColor(view.Color), secondary = ToColor(view.Secondary);
        color.A *= view.Opacity;
        secondary.A *= view.Opacity;
        Rect2 box = new(e.X, e.Y, e.Width, e.Height);
        // Transformation reçue de l'hôte : décalage, puis rotation et échelle autour du pivot.
        bool transformed = view.OffsetX != 0f || view.OffsetY != 0f || view.Scale != 1f || view.RotationDegrees != 0f;
        if (transformed)
        {
            Vector2 pivot = new(e.PivotX, e.PivotY);
            Transform2D matrix = Transform2D.Identity.Translated(-pivot).Scaled(new Vector2(view.Scale, view.Scale))
                .Rotated(Mathf.DegToRad(view.RotationDegrees)).Translated(pivot + new Vector2(view.OffsetX, view.OffsetY));
            DrawSetTransformMatrix(matrix);
        }
        DrawPrimitive(e, in view, box, color, secondary);
        if (transformed) DrawSetTransformMatrix(Transform2D.Identity);
    }

    private void DrawPrimitive(DashboardElementInfo e, in DashElementView view, Rect2 box, Color color, Color secondary)
    {
        switch (e.Kind)
        {
            case DashboardPrimitiveKind.Rect:
                if (color.A > 0f) DrawRect(box, color);
                if (e.StrokeWidth > 0f && secondary.A > 0f) DrawRect(box, secondary, false, e.StrokeWidth);
                break;
            case DashboardPrimitiveKind.Text:
                DrawText(e, e.FixedText ?? _texts[e.Slot].Read(in view.Text), color);
                break;
            case DashboardPrimitiveKind.Bar:
                DrawBar(box, e.Direction, view.Value, color, secondary);
                break;
            case DashboardPrimitiveKind.Arc:
            {
                Vector2 center = box.GetCenter();
                float radius = Mathf.Min(box.Size.X, box.Size.Y) / 2f - e.Thickness / 2f;
                float start = Mathf.DegToRad(e.StartDegrees), end = Mathf.DegToRad(e.EndDegrees);
                DrawArc(center, radius, start, end, 64, secondary, e.Thickness, true);
                float fraction = Mathf.Clamp(view.Value, 0f, 1f);
                if (fraction > 0f) DrawArc(center, radius, start, start + (end - start) * fraction, 64, color, e.Thickness, true);
                break;
            }
            case DashboardPrimitiveKind.Led:
            {
                float radius = Mathf.Min(box.Size.X, box.Size.Y) / 2f;
                DrawCircle(box.GetCenter(), radius, color);
                if (e.StrokeWidth > 0f && secondary.A > 0f) DrawArc(box.GetCenter(), radius, 0f, Mathf.Tau, 32, secondary, e.StrokeWidth, true);
                break;
            }
            case DashboardPrimitiveKind.Image:
                if (e.ImagePaths.Count > 0 && Image(e.ImagePaths[view.Frame % e.ImagePaths.Count]) is { } texture)
                    DrawTextureRect(texture, box, false, color);
                break;
        }
    }

    /// <summary>Texte : x = bord gauche, centre ou bord droit de la boîte de largeur <c>Width</c> ; y = ligne de base (haut des chiffres en sept segments).</summary>
    private void DrawText(DashboardElementInfo e, string text, Color color)
    {
        if (text.Length == 0) return;
        HorizontalAlignment align = Align(e.Align);
        if (e.Font == DashboardFont.SevenSegment)
        {
            DashboardSevenSegment.Draw(this, text, e.X, e.Y, e.FontSize, e.Width, align, color);
            return;
        }
        float width = e.Width > 0f ? e.Width : -1f;
        float left = align switch
        {
            HorizontalAlignment.Center when width > 0f => e.X - width / 2f,
            HorizontalAlignment.Right when width > 0f => e.X - width,
            _ => e.X
        };
        int size = Mathf.Max(1, Mathf.RoundToInt(e.FontSize));
        if (e.MaxLines > 1) DrawMultilineString(_font, new Vector2(left, e.Y), text, align, width, size, e.MaxLines, color);
        else DrawString(_font, new Vector2(left, e.Y), text, align, width, size, color);
    }

    private void DrawBar(Rect2 box, DashboardBarDirection direction, float value, Color color, Color track)
    {
        if (track.A > 0f) DrawRect(box, track);
        if (direction == DashboardBarDirection.Centered)
        {
            float half = Mathf.Clamp(value, -1f, 1f) * box.Size.X / 2f, middle = box.GetCenter().X;
            if (half != 0f) DrawRect(new Rect2(Mathf.Min(middle, middle + half), box.Position.Y, Mathf.Abs(half), box.Size.Y), color);
            return;
        }
        float f = Mathf.Clamp(value, 0f, 1f);
        if (f <= 0f) return;
        Rect2 fill = direction switch
        {
            DashboardBarDirection.Left => new Rect2(box.End.X - box.Size.X * f, box.Position.Y, box.Size.X * f, box.Size.Y),
            DashboardBarDirection.Up => new Rect2(box.Position.X, box.End.Y - box.Size.Y * f, box.Size.X, box.Size.Y * f),
            DashboardBarDirection.Down => new Rect2(box.Position, new Vector2(box.Size.X, box.Size.Y * f)),
            _ => new Rect2(box.Position, new Vector2(box.Size.X * f, box.Size.Y))
        };
        DrawRect(fill, color);
    }

    /// <summary>Notification d'une valeur changée (texte des événements de l'hôte) dans le cadre décrit ; estompée à la fin si demandé.</summary>
    private void DrawNotice(DashboardNoticeInfo n)
    {
        float fade = !n.Fade ? 1f
            : Mathf.Clamp((float)(_noticeUntil - _clock) / (float)PresentationConstants.DashboardNoticeFadeSeconds, 0f, 1f);
        Color Faded(HudColor c) { Color color = ToColor(c); color.A *= fade; return color; }
        Rect2 box = new(n.X, n.Y, n.Width, n.Height);
        DrawRect(box, Faded(n.Fill));
        if (n.StrokeWidth > 0f) DrawRect(box, Faded(n.Stroke), false, n.StrokeWidth);
        float width = n.Width - 2f * n.Padding;
        Vector2 position = new(n.X + n.Padding, n.Y + n.TextBaseline);
        int size = Mathf.Max(1, Mathf.RoundToInt(n.FontSize));
        if (n.MaxLines > 1) DrawMultilineString(_font, position, _notice, Align(n.Align), width, size, n.MaxLines, Faded(n.TextColor));
        else DrawString(_font, position, _notice, Align(n.Align), width, size, Faded(n.TextColor));
    }

    private Texture2D? Image(string? path)
    {
        if (path is null || _packageDirectory is null) return null;
        if (_images.TryGetValue(path, out Texture2D? cached)) return cached;
        string full = _packageDirectory.PathJoin(path).SimplifyPath();
        Image? image = global::Godot.Image.LoadFromFile(full);
        Texture2D? texture = image is null ? null : ImageTexture.CreateFromImage(image);
        if (texture is null) GD.PushWarning($"Dashboard image not found: {full}");
        _images[path] = texture;
        return texture;
    }

    private static HorizontalAlignment Align(DashboardTextAlign align) => align switch
    {
        DashboardTextAlign.Center => HorizontalAlignment.Center,
        DashboardTextAlign.Right => HorizontalAlignment.Right,
        _ => HorizontalAlignment.Left
    };

    private static Color ToColor(HudColor color) => new(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);
}
