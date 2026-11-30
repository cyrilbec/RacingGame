using System.Diagnostics;
using Godot;
using RacingGame.Client.Controls;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Host;

namespace RacingGame.Client.Gameplay;

internal partial class ForceFeedbackPanel : CanvasLayer
{
    private readonly ForceFeedbackTelemetry[] _points = new ForceFeedbackTelemetry[1200];
    private ControlsHost _host = null!;
    private ForceFeedbackRuntime Runtime => _host.Feedback;
    private Label _outputDescription = null!;
    private Label _filterDescription = null!;
    private Label _rateDescription = null!;
    private OptionButton _rateSelector = null!;
    private ProfileFfb? _displayed;
    private PanelContainer _hub = null!;
    private PanelContainer _wheel = null!;
    private Label _status = null!;
    private Label _statistics = null!;
    private Label _command = null!;
    private Label _measuredTorque = null!;
    private Label _hubGain = null!;
    private Label _wheelGain = null!;
    private HSlider _hubSlider = null!;
    private HSlider _wheelSlider = null!;
    private ForceFeedbackGraph _torqueGraph = null!;
    private ForceFeedbackGraph _outputGraph = null!;
    private double _refreshTimer;
    private OptionButton _processorSelector = null!;
    private IReadOnlyList<(string Id, string DisplayName, bool UsesMixSettings)> _processors = [];
    public void Bind(ControlsHost host) => _host = host;

    public override void _Ready()
    {
        Layer = 11;
        (_hub, VBoxContainer hub) = BuildPanel("FfbHub", "Télémétrie FFB");
        _status = new Label { Name = "OutputStatus" };
        _statistics = new Label { Name = "TorqueStatistics" };
        _command = new Label { Name = "SentCommand" };
        hub.AddChild(_status);
        hub.AddChild(_statistics);
        hub.AddChild(new Label { Text = "Couple (N·m)   ·   brut en bleu, traité en vert, saturation en orange   ·   efforts latéraux en jaune, charge et route en vert clair, freinage et motricité en rose" });
        _torqueGraph = new ForceFeedbackGraph { Name = "TorqueGraph", ShowComponents = true, CustomMinimumSize = new(0, 145) };
        hub.AddChild(_torqueGraph);
        hub.AddChild(_command);
        _outputGraph = new ForceFeedbackGraph
        {
            Name = "CommandGraph", IsCommand = true, CustomMinimumSize = new(0, 92),
            CommandScale = MathF.Max(5f, MathF.Ceiling(Runtime.Settings.EffectiveSettings.OutputLimit * 20f) * 5f)
        };
        hub.AddChild(_outputGraph);
        _measuredTorque = new Label { Text = "Couple réel à la base indisponible avec cette sortie." };
        hub.AddChild(_measuredTorque);
        (_hubSlider, _hubGain) = AddGain(hub);

        (_wheel, VBoxContainer wheel) = BuildPanel("WheelSettings", "Réglages du volant");
        (_wheelSlider, _wheelGain) = AddGain(wheel);
        wheel.AddChild(new Label { Text = "Traitement du retour de force (enregistré dans le profil)" });
        _processors = _host.FeedbackProcessors;
        _processorSelector = new OptionButton { Name = "FeedbackProcessor", Disabled = _processors.Count <= 1 };
        foreach (var processor in _processors) _processorSelector.AddItem(processor.DisplayName);
        _processorSelector.ItemSelected += index => _host.SetFeedbackProcessor(_processors[(int)index].Id);
        wheel.AddChild(_processorSelector);
        wheel.AddChild(new Label { Text = "Mélange du retour de force (enregistré dans le profil)" });
        AddMix(wheel, "Poids de la direction (échelle de tout le couple)", 0f, 1f, 0.01f, "0.00", s => s.NominalGain, (s, v) => s with { NominalGain = v });
        AddMix(wheel, "Efforts latéraux (forces latérales et moment d’auto-alignement)", 0f, 2f, 0.05f, "0.00", s => s.LateralGain, (s, v) => s with { LateralGain = v });
        AddMix(wheel, "Charge et route (charge verticale, relief, vibreurs, plat de pneu)", 0f, 3f, 0.05f, "0.00", s => s.VerticalGain, (s, v) => s with { VerticalGain = v });
        AddMix(wheel, "Freinage et motricité (efforts longitudinaux, blocage, ABS)", 0f, 3f, 0.05f, "0.00", s => s.LongitudinalGain, (s, v) => s with { LongitudinalGain = v });
        AddMix(wheel, "Mécanique de direction (inertie, frottement, amortissement du véhicule)", 0f, 2f, 0.05f, "0.00", s => s.SteeringSystemGain, (s, v) => s with { SteeringSystemGain = v });
        AddMix(wheel, "Détails (bande haute du couple physique, au-dessus de la coupure)", 0f, 3f, 0.05f, "0.00", s => s.DetailGain, (s, v) => s with { DetailGain = v });
        AddMix(wheel, "Lissage (passe-bas facultatif de la sortie, Hz, 0 = aucun)", 0f, 100f, 1f, "0", s => s.FilterHertz, (s, v) => s with { FilterHertz = v });
        _outputDescription = new Label();
        _filterDescription = new Label();
        wheel.AddChild(_outputDescription);
        wheel.AddChild(_filterDescription);
        _rateDescription = new Label();
        wheel.AddChild(_rateDescription);
        _rateSelector = new OptionButton { Name = "SimulationFrequency" };
        foreach (int hz in HostRates.SelectableSimulationHz) _rateSelector.AddItem(hz == HostRates.DefaultSimulationHz ? "1 000 Hz (défaut)" : hz == 2000 ? "2 000 Hz" : $"{hz} Hz", hz);
        _rateSelector.Select(Math.Max(0, _rateSelector.GetItemIndex(_host.SimulationHz)));
        _rateSelector.ItemSelected += index =>
        {
            int hz = (int)_rateSelector.GetItemId((int)index);
            Error result = _host.SetSimulationRate(hz);
            _rateDescription.Text = result == Error.Ok
                ? $"Fréquence de simulation enregistrée : {hz} Hz. Redémarrez le jeu pour l’appliquer."
                : $"Échec de sauvegarde : {result}";
        };
        wheel.AddChild(_rateSelector);
        _rateDescription.Text = $"Simulation : {_host.SimulationHz} Hz. À 2 000 Hz : pas de 0,5 ms, 2 pas par échéance de 1 ms. Redémarrage nécessaire après modification.";
        Label ffbDescription = new();
        OptionButton ffbSelector = new() { Name = "ForceFeedbackFrequency" };
        foreach (int hz in HostRates.SupportedFeedbackHz)
            ffbSelector.AddItem(hz == HostRates.DefaultFeedbackHz ? $"{hz} Hz (défaut)" : hz == 1000 ? "1 000 Hz" : $"{hz} Hz", hz);
        ffbSelector.Select(ffbSelector.GetItemIndex(_host.FeedbackHz));
        void DescribeFfb() => ffbDescription.Text = $"FFB : {_host.FeedbackHz} Hz demandés, {_host.EffectiveFeedbackHz} Hz effectifs avec la physique à {_host.SimulationHz} Hz. Redémarrage nécessaire après modification.";
        ffbSelector.ItemSelected += index =>
        {
            Error result = _host.SetForceFeedbackRate((int)ffbSelector.GetItemId((int)index));
            if (result == Error.Ok) DescribeFfb();
            else ffbDescription.Text = $"Échec de sauvegarde : {result}";
        };
        wheel.AddChild(ffbDescription);
        wheel.AddChild(ffbSelector);
        DescribeFfb();
        DisplaySettings();
    }

    public bool HasOpenPanel => _hub.Visible || _wheel.Visible;
    public void ToggleHub() => Toggle(_hub, _wheel);
    public void ToggleWheel() => Toggle(_wheel, _hub);

    public void ClosePanels()
    {
        _hub.Hide();
        _wheel.Hide();
    }

    public override void _Process(double delta)
    {
        if (_displayed != Runtime.Settings) DisplaySettings();
        if (!_hub.Visible) return;
        _refreshTimer -= delta;
        if (_refreshTimer > 0) return;
        _refreshTimer = 0.05;
        PresentHistory();
    }

    private void Toggle(PanelContainer panel, PanelContainer other)
    {
        panel.Visible = !panel.Visible;
        other.Hide();
        _refreshTimer = 0;
    }

    private (PanelContainer Panel, VBoxContainer Content) BuildPanel(string name, string title)
    {
        PanelContainer panel = new() { Name = name, Visible = false };
        AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        panel.OffsetRight = -16;
        panel.OffsetLeft = -620;
        panel.OffsetTop = 16;
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.065f, 0.085f, 0.96f),
            ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8
        });
        VBoxContainer content = new();
        content.AddThemeConstantOverride("separation", 7);
        panel.AddChild(content);
        HBoxContainer heading = new();
        content.AddChild(heading);
        Label titleLabel = new() { Text = title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleLabel.AddThemeFontSizeOverride("font_size", 21);
        heading.AddChild(titleLabel);
        Button close = new() { Text = "Fermer" };
        close.Pressed += panel.Hide;
        heading.AddChild(close);
        return (panel, content);
    }

    private readonly List<(HSlider Slider, Label Label, string Title, string Format, Func<ForceFeedbackSettings, float> Read)> _mix = [];

    private void AddMix(VBoxContainer container, string title, float min, float max, float step, string format,
        Func<ForceFeedbackSettings, float> read, Func<ForceFeedbackSettings, float, ForceFeedbackSettings> write)
    {
        Label label = new() { Text = title };
        HSlider slider = new() { MinValue = min, MaxValue = max, Step = step };
        slider.ValueChanged += value => _host.SetFeedbackSettings(settings => write(settings, (float)value));
        container.AddChild(label);
        container.AddChild(slider);
        _mix.Add((slider, label, title, format, read));
    }

    private int IndexOfProcessor(string id)
    {
        for (int i = 0; i < _processors.Count; i++)
            if (_processors[i].Id == id) return i;
        return -1;
    }

    private (HSlider Slider, Label Gain) AddGain(VBoxContainer container)
    {
        Label label = new() { Name = "GainAndLimit" };
        HSlider slider = new() { Name = "GlobalGain", MinValue = 0, MaxValue = 100, Step = 1 };
        slider.ValueChanged += value =>
        {
            _host.SetGain((int)value);
            DisplaySettings();
        };
        container.AddChild(label);
        container.AddChild(slider);
        return (slider, label);
    }

    private void DisplaySettings()
    {
        ProfileFfb profile = Runtime.Settings;
        _displayed = profile;
        _hubSlider.SetValueNoSignal(profile.Gain);
        _wheelSlider.SetValueNoSignal(profile.Gain);
        // Identifiant inconnu : affiché comme le traitement par défaut, comme le runtime le résout.
        int selected = IndexOfProcessor(profile.Processor);
        if (selected < 0) selected = IndexOfProcessor(ForceFeedbackProcessorCatalog.DefaultId);
        if (selected >= 0) _processorSelector.Select(selected);
        bool usesMix = selected < 0 || _processors[selected].UsesMixSettings;
        ForceFeedbackSettings settings = profile.EffectiveSettings;
        foreach (var (slider, label, title, format, read) in _mix)
        {
            float value = read(profile.Settings);
            slider.SetValueNoSignal(value);
            label.Text = $"{title}  {value.ToString(format, System.Globalization.CultureInfo.CurrentCulture)}";
            slider.Visible = label.Visible = usesMix;
        }
        _hubGain.Text = _wheelGain.Text =
            $"Force globale FFB  {profile.Gain} %   ·   Plafond  {settings.OutputLimit:P0} ({settings.CeilingNm:0.00} N·m calculés)";
        string mode = profile.Mode switch
        {
            FfbMode.DirectInput when profile.LowForceTest => "DirectInput, limité à 5 %",
            FfbMode.DirectInput => "DirectInput",
            FfbMode.Simulated => "Simulation",
            _ => "Désactivée"
        };
        _outputDescription.Text = $"Sortie  {mode}   ·   Signe  {settings.Sign:+0;-0}";
        _filterDescription.Text =
            settings.FilterHertz > 0f
                ? $"Lissage  {settings.FilterHertz:0.#} Hz   ·   constante de temps  {settings.FilterTimeConstantMs:0.0} ms"
                : $"Aucun lissage   ·   coupure des détails  {settings.DetailCutoffHertz:0.#} Hz";
        _outputGraph.CommandScale = MathF.Max(5f, MathF.Ceiling(settings.OutputLimit * 20f) * 5f);
    }

    private void PresentHistory()
    {
        long now = Stopwatch.GetTimestamp();
        int count = Runtime.History.CopyLatest(_points);
        if (count == 0)
        {
            _status.Text = "En attente du premier échantillon";
            return;
        }

        ForceFeedbackTelemetry last = _points[count - 1];
        double silence = (now - last.Timestamp) / (double)Stopwatch.Frequency;
        bool outdated = silence > Runtime.Settings.Settings.MaxSampleAgeSeconds;
        float rawPeak = 0f;
        float processedPeak = 0f;
        int valid = 0;
        int clipping = 0;
        int sends = 0;
        long firstSend = 0;
        long lastSend = 0;
        for (int i = 0; i < count; i++)
        {
            ForceFeedbackTelemetry point = _points[i];
            double age = (now - point.Timestamp) / (double)Stopwatch.Frequency;
            if (point.Attempt != last.Attempt || age > ForceFeedbackGraph.WindowSeconds) continue;
            if (point.RawTorqueNm is { } raw)
            {
                rawPeak = MathF.Max(rawPeak, MathF.Abs(raw));
                processedPeak = MathF.Max(processedPeak, MathF.Abs(point.ProcessedTorqueNm.GetValueOrDefault()));
                valid++;
                if (point.Saturated) clipping++;
            }
            if (age <= 1d && point.SentNormalized.HasValue)
            {
                if (sends == 0) firstSend = point.Timestamp;
                lastSend = point.Timestamp;
                sends++;
            }
        }

        float hz = !outdated && last.SentNormalized.HasValue && lastSend > firstSend
            ? (float)((sends - 1) * (double)Stopwatch.Frequency / (lastSend - firstSend)) : 0f;
        var metrics = _host.Service.LoopMetrics;
        string cadence = metrics switch
        {
            { WindowComplete: true } m => $"Physique {m.AchievedHz:0}/{m.RequestedHz} Hz · lots {m.AchievedBatchHz:0} Hz · calcul {m.AverageCalculationMs:0.00} ms (max {m.MaxCalculationMs:0.00}, hors budget {m.OverBudgetBatches}) · retard de réveil moy. {m.AverageLatenessMs:0.000} / max {m.MaxLatenessMs:0.00} ms · rattrapages {m.CatchUpBatches} · lots abandonnés {m.DroppedBatches} · publication→envoi {m.PublishToSendAverageMs:0.000} / max {m.PublishToSendMaxMs:0.00} ms",
            { } m => $"Physique {m.RequestedHz} Hz · mesure en cours",
            _ => "Sim arrêtée"
        };
        _status.Text = $"{(outdated ? "Diagnostic périmé" : ForceFeedbackRuntime.Describe(last.Status))}   ·   FFB envoyé {hz:0} Hz (cible {Runtime.EffectiveFrequencyHz})   ·   {cadence}   ·   Pas FFB sautés {last.MissedSamples}";
        _statistics.Text = valid > 0
            ? $"Pics  {rawPeak:0.00} brut / {processedPeak:0.00} traité N·m   ·   Saturation  {clipping / (float)valid:P1}"
            : "Pics et saturation en attente d’un couple valide";
        string commandLabel = Runtime.Settings.Mode == FfbMode.Simulated ? "Consigne simulée" : "Consigne envoyée";
        _command.Text = !outdated && last.SentNormalized is { } sent
            ? $"{commandLabel}  {sent * 100f:+0.0;-0.0;0.0} %"
            : $"{commandLabel}  —  (indisponible ou périmée)";
        _measuredTorque.Text = !outdated && last.MeasuredTorqueNm is { } measured
            ? $"Couple mesuré à la base  {measured:+0.00;-0.00;0.00} N·m"
            : "Couple réel à la base indisponible avec cette sortie.";
        _torqueGraph.Present(_points, count, now, last.Attempt, MathF.Max(1f, MathF.Ceiling(MathF.Max(rawPeak, processedPeak))));
        _outputGraph.Present(_points, count, now, last.Attempt, _outputGraph.CommandScale);
    }
}
