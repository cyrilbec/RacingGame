using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// HUD de course (plan 137) : feux de départ, bandeau, position, tour, écarts et tour du classement, lus dans <see cref="FrameView.Race"/>.
/// Les nœuds sont créés une fois ; la disposition suit la hauteur de l'écran h et ne change qu'avec elle ; un texte n'est réécrit que
/// s'il change. Aucun calcul de course ici : l'hôte publie textes et couleurs.
/// </summary>
public partial class MinimalHud
{
    private const int RaceLightCount = 5;
    /// <summary>Lignes de la tour (<see cref="RaceStandingLines"/>).</summary>
    private const int RaceLines = 10;
    private Control? _raceRoot, _raceLights, _raceInfo, _raceStandings;
    private readonly Panel[] _lightDiscs = new Panel[RaceLightCount];
    private Label? _raceBanner, _racePosition, _raceLap, _raceGap, _racePenalty;
    private readonly Label[] _standingLabels = new Label[RaceLines];
    private StyleBoxFlat? _lightLit, _lightOff, _bannerBack, _standingsBack;
    private Utf8TextCache _positionText, _lapText, _gapText, _penaltyText, _bannerText;
    private readonly Utf8TextCache[] _standingTexts = new Utf8TextCache[RaceLines];
    private Vector2 _raceViewport = Vector2.Zero;
    private int _lightsShown = -1, _standingsHighlightShown = -1, _standingsCountShown = -1;
    private bool _bannerShown;
    private static readonly Color StandingsDefault = new(0.92f, 0.94f, 0.93f), StandingsYou = new(1f, 0.87f, 0.2f);

    private void BuildRace()
    {
        _raceRoot = new Control { Name = "RaceHud", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _raceRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_raceRoot);

        _lightLit = Disc(new Color(0.92f, 0.08f, 0.06f));
        _lightOff = Disc(new Color(0.14f, 0.14f, 0.15f));
        _raceLights = new Control { Name = "RaceLights", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _raceRoot.AddChild(_raceLights);
        for (int i = 0; i < RaceLightCount; i++)
        {
            Panel disc = new() { Name = $"Light{i}", MouseFilter = Control.MouseFilterEnum.Ignore };
            disc.AddThemeStyleboxOverride("panel", _lightOff);
            _raceLights.AddChild(disc);
            _lightDiscs[i] = disc;
        }

        _bannerBack = new StyleBoxFlat { BgColor = new Color(0f, 0f, 0f, 0.5f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 4, ContentMarginBottom = 4 };
        _raceBanner = new Label { Name = "RaceBanner", Visible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        _raceBanner.AddThemeStyleboxOverride("normal", _bannerBack);
        _raceRoot.AddChild(_raceBanner);

        _raceInfo = new Control { Name = "RaceInfo", MouseFilter = Control.MouseFilterEnum.Ignore };
        _raceRoot.AddChild(_raceInfo);
        _racePosition = RaceLabel(_raceInfo, "RacePosition", Colors.White);
        _raceLap = RaceLabel(_raceInfo, "RaceLap", Colors.White);
        _raceGap = RaceLabel(_raceInfo, "RaceGap", new Color(0.80f, 0.90f, 0.96f));
        _racePenalty = RaceLabel(_raceInfo, "RacePenalty", new Color(1f, 0.55f, 0.15f));

        _standingsBack = new StyleBoxFlat { BgColor = new Color(0f, 0f, 0f, 0.4f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
        _raceStandings = new PanelContainer { Name = "RaceStandings", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _raceStandings.AddThemeStyleboxOverride("panel", _standingsBack);
        _raceRoot.AddChild(_raceStandings);
        VBoxContainer rows = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 0);
        _raceStandings.AddChild(rows);
        SystemFont mono = new() { FontNames = ["Consolas", "Courier New", "monospace"] };
        for (int i = 0; i < _standingLabels.Length; i++)
        {
            Label line = new() { Name = $"Standing{i}", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            line.AddThemeFontOverride("font", mono);
            line.AddThemeColorOverride("font_color", StandingsDefault);
            rows.AddChild(line);
            _standingLabels[i] = line;
        }
    }

    private static StyleBoxFlat Disc(Color color) => new()
    {
        BgColor = color, CornerRadiusTopLeft = 512, CornerRadiusTopRight = 512, CornerRadiusBottomLeft = 512, CornerRadiusBottomRight = 512,
    };

    private static Label RaceLabel(Control parent, string name, Color color)
    {
        Label label = new() { Name = name, Visible = false, HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 6);
        parent.AddChild(label);
        return label;
    }

    /// <summary>Dessine la course publiée par l'hôte ; sans course, tout est masqué.</summary>
    internal void PresentRace(in RaceHudView race)
    {
        if (_raceRoot is null) return;
        bool visible = race.Visible != 0;
        if (_raceRoot.Visible != visible) _raceRoot.Visible = visible;
        if (!visible) return;
        Vector2 size = GetViewport().GetVisibleRect().Size;
        if (size != _raceViewport)
        {
            _raceViewport = size;
            LayoutRace(size);
            _bannerShown = false;
        }
        PresentRaceLights(in race);
        PresentRaceBanner(in race);
        PresentRaceInfo(in race);
        PresentRaceStandings(in race);
    }

    /// <summary>Disposition en proportion de la hauteur h de l'écran (identique à celle du client Unreal).</summary>
    private void LayoutRace(Vector2 size)
    {
        float h = size.Y;
        float diameter = 0.05f * h, pitch = 0.065f * h, centerY = 0.12f * h;
        for (int i = 0; i < RaceLightCount; i++)
        {
            float cx = size.X * 0.5f + (i - (RaceLightCount - 1) * 0.5f) * pitch;
            _lightDiscs[i].Position = new Vector2(cx - diameter * 0.5f, centerY - diameter * 0.5f);
            _lightDiscs[i].Size = new Vector2(diameter, diameter);
        }
        _raceBanner!.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(0.04f * h));
        float margin = 0.02f * h, width = 0.6f * h;
        int[] fonts = [Mathf.RoundToInt(0.045f * h), Mathf.RoundToInt(0.045f * h), Mathf.RoundToInt(0.025f * h), Mathf.RoundToInt(0.025f * h)];
        Label[] labels = [_racePosition!, _raceLap!, _raceGap!, _racePenalty!];
        float y = margin;
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].AddThemeFontSizeOverride("font_size", fonts[i]);
            labels[i].Position = new Vector2(size.X - margin - width, y);
            labels[i].Size = new Vector2(width, fonts[i] * 1.3f);
            y += fonts[i] * 1.3f;
        }
        int standingFont = Mathf.RoundToInt(0.022f * h);
        foreach (Label line in _standingLabels) line.AddThemeFontSizeOverride("font_size", standingFont);
        _raceStandings!.Position = new Vector2(margin, 0.25f * h);
        _raceStandings.ResetSize();
    }

    private void PresentRaceLights(in RaceHudView race)
    {
        bool shown = race.LightsVisible != 0;
        if (_raceLights!.Visible != shown) _raceLights.Visible = shown;
        if (!shown) { _lightsShown = -1; return; }
        if (_lightsShown == race.LightsOn) return;
        _lightsShown = race.LightsOn;
        for (int i = 0; i < RaceLightCount; i++)
            _lightDiscs[i].AddThemeStyleboxOverride("panel", i < race.LightsOn ? _lightLit : _lightOff);
    }

    private void PresentRaceBanner(in RaceHudView race)
    {
        bool shown = race.BannerVisible != 0;
        if (!shown)
        {
            if (_raceBanner!.Visible) _raceBanner.Visible = false;
            _bannerShown = false;
            return;
        }
        string text = _bannerText.Read(in race.Banner);
        Color color = ToColor(race.BannerColor);
        if (_bannerText.Changed || !_bannerShown)
        {
            _raceBanner!.Text = text;
            _raceBanner.AddThemeColorOverride("font_color", color);
            _raceBanner.Visible = true;
            _raceBanner.ResetSize();
            _raceBanner.Position = new Vector2((_raceViewport.X - _raceBanner.Size.X) * 0.5f, 0.22f * _raceViewport.Y - _raceBanner.Size.Y * 0.5f);
            _bannerShown = true;
        }
        else _raceBanner!.AddThemeColorOverride("font_color", color);
    }

    private void PresentRaceInfo(in RaceHudView race)
    {
        string position = _positionText.Read(in race.Position);
        if (_positionText.Changed) _racePosition!.Text = position;
        string lap = _lapText.Read(in race.Lap);
        if (_lapText.Changed) _raceLap!.Text = lap;
        string gap = _gapText.Read(in race.GapAhead);
        if (_gapText.Changed) { _raceGap!.Text = gap; _raceGap.Visible = gap.Length > 0; }
        string penalty = _penaltyText.Read(in race.Penalty);
        if (_penaltyText.Changed) { _racePenalty!.Text = penalty; _racePenalty.Visible = penalty.Length > 0; }
        if (!_racePosition!.Visible) { _racePosition.Visible = true; _raceLap!.Visible = true; }
    }

    private void PresentRaceStandings(in RaceHudView race)
    {
        int count = Math.Min((int)race.StandingsCount, _standingLabels.Length);
        bool shown = race.StandingsVisible != 0 && count > 0;
        if (_raceStandings!.Visible != shown) _raceStandings.Visible = shown;
        if (!shown) { _standingsCountShown = -1; return; }
        bool relayout = false;
        for (int i = 0; i < _standingLabels.Length; i++)
        {
            Label line = _standingLabels[i];
            bool lineShown = i < count;
            if (line.Visible != lineShown) { line.Visible = lineShown; relayout = true; }
            if (!lineShown) continue;
            string text = _standingTexts[i].Read(in race.StandingsLines[i]);
            if (_standingTexts[i].Changed) { line.Text = text; relayout = true; }
        }
        if (_standingsHighlightShown != race.StandingsHighlight)
        {
            if (_standingsHighlightShown is >= 0 and < RaceLines)
                _standingLabels[_standingsHighlightShown].AddThemeColorOverride("font_color", StandingsDefault);
            _standingsHighlightShown = race.StandingsHighlight;
            if (_standingsHighlightShown < _standingLabels.Length)
                _standingLabels[_standingsHighlightShown].AddThemeColorOverride("font_color", StandingsYou);
        }
        if (relayout || _standingsCountShown != count) { _standingsCountShown = count; _raceStandings.ResetSize(); }
    }
}
