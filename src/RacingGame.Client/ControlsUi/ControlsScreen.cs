using Godot;
using RacingGame.Client.Controls;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

/// <summary>Shared modal editor for the main menu and the current stage.</summary>
internal sealed partial class ControlsScreen : CanvasLayer
{
    private static readonly Color Surface = new(0.075f, 0.101f, 0.113f);
    private static readonly Color Panel = new(0.045f, 0.067f, 0.079f);
    private static readonly Color Border = new(0.17f, 0.24f, 0.26f);
    private static readonly Color Muted = new(0.67f, 0.75f, 0.77f);
    private static readonly Color Accent = new(0.69f, 0.89f, 0.77f);
    private static readonly Color Warning = new(1f, 0.76f, 0.59f);
    private static readonly ControlProfile Defaults = ControlDefaults.Keyboard("Clavier", DefaultKeyboardKeys.Keys);
    private const int BindingsTab = 0;
    private const int DevicesTab = 1;
    private const int FeedbackTab = 2;
    private const int PreviewTab = 3;

    private ControlsHost _host = null!;
    private ControlProfile _draft = null!;
    private int? _forwardGearCount;
    private Control _root = null!;
    private VBoxContainer _content = null!;
    private TabContainer _tabs = null!;
    private OptionButton _profiles = null!;
    private LineEdit _profileName = null!;
    private Label _status = null!;
    private Button _apply = null!;
    private CheckBox _inputHudEnabled = null!;
    private SpinBox _wheelRotationRange = null!;
    private SpinBox _interiorFov = null!;
    private SpinBox _viewMotion = null!;
    private readonly SpinBox[] _mirrorBoxes = new SpinBox[6];
    private readonly CheckBox[] _mirrorCustom = new CheckBox[3];
    private readonly HBoxContainer[] _mirrorRows = new HBoxContainer[3];
    private Control? _priorFocus;
    private Window? _window;
    private bool _editing;
    private bool _closing;
    private bool _updating;
    private double _refresh;
    private readonly Dictionary<Guid, ControlProfile> _drafts = [];
    private Guid[] _profileIds = [];
    private string _deviceSignature = "";

    internal static void Open(Node parent, ControlsHost host, int? forwardGearCount = null)
    {
        if (parent.GetNodeOrNull<ControlsScreen>("ControlsScreen") is { } open)
        {
            if (!open.IsQueuedForDeletion()) return;
            parent.RemoveChild(open);
        }
        ControlsScreen screen = new()
        {
            Name = "ControlsScreen",
            _host = host,
            _forwardGearCount = forwardGearCount,
            _draft = host.ActiveProfile.Clone(),
            _priorFocus = parent.GetViewport().GuiGetFocusOwner()
        };
        parent.AddChild(screen);
    }

    public override void _Ready()
    {
        Layer = 40;
        ProcessMode = ProcessModeEnum.Always;
        _host.BeginEditing();
        _editing = true;
        _window = GetWindow();
        _window.FocusExited += OnFocusLost;

        _root = new Control { Name = "Commandes" };
        AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        ColorRect scrim = new() { Color = new(0.015f, 0.025f, 0.03f, 0.95f) };
        _root.AddChild(scrim);
        scrim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        MarginContainer frame = new();
        SetMargins(frame, 24, 20);
        _root.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        PanelContainer card = new();
        card.AddThemeStyleboxOverride("panel", Box(Surface, 18));
        frame.AddChild(card);
        _content = Column(card, 12);

        HBoxContainer heading = Row(_content, 10);
        Label title = Text(heading, "Options / Commandes", 27);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ActionButton(heading, "Configurer mes commandes", StartWizard);

        BuildProfiles();
        _tabs = new TabContainer
        {
            Name = "ControlsTabs",
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            ClipTabs = true
        };
        _content.AddChild(_tabs);
        BuildBindings(BuildTab("Affectations"));
        BuildDevices(BuildTab("Périphériques"));
        BuildFeedback(BuildTab("Retour de force"));
        BuildPreview(BuildTab("Aperçu"));
        _tabs.TabChanged += tab =>
        {
            _host.StopFeedbackTest();
            if (tab != FeedbackTab) _wizardFeedbackContinue.Hide();
            if (tab == PreviewTab) ResetPreview();
        };

        HBoxContainer footer = Row(_content, 10);
        _status = Text(footer, "", 14, Warning, wrap: true);
        _status.Name = "ControlsStatus";
        _status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ActionButton(footer, "Annuler", Close).Name = "CancelControls";
        _apply = ActionButton(footer, "Appliquer", Apply, primary: true);
        _apply.Name = "ApplyControls";

        RefreshDraft();
        SetStatus(_host.ProfileNotice);
        _profiles.GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (_closing || !_editing) return;
        if (_capture is not null) ProcessCapture(delta);

        _refresh += delta;
        if (_refresh < 0.05) return;
        _refresh = 0;
        string devices = string.Join("|", _host.Devices.Select(device =>
            $"{device.Identity.Backend}/{device.Identity.InstanceId}/{device.Inputs.Count}/{device.Actuators.Count}"));
        if (!StringComparer.Ordinal.Equals(_deviceSignature, devices))
        {
            _deviceSignature = devices;
            RefreshDevices();
            RefreshFeedbackDevices();
        }
        ResolvedControls resolved = BindingResolver.Resolve(_draft, _host.Samples);
        RefreshBindingValues(resolved);
        RefreshDeviceValues();
        RefreshFeedbackStatus();
        UpdatePreview(resolved);
    }

    public override void _Input(InputEvent @event)
    {
        if (_closing || !_editing) return;
        // Godot maps controller axes to its built-in UI navigation actions. A
        // pedal axis can therefore move focus even though controls are read
        // separately by ControlsHost. Keep axis motion out of this modal UI.
        if (@event is InputEventJoypadMotion)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event is not InputEventKey key) return;
        if (key is { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            if (_capture is null && GetViewport().GuiGetFocusOwner() is OptionButton option && option.GetPopup().Visible)
                return;
            GetViewport().SetInputAsHandled();
            if (_capture is not null) FinishCapture();
            else if (_wizard.Count != 0 || _wizardFeedbackContinue.Visible) StopWizard();
            else Close();
            return;
        }
        if (_capture is { Listening: true })
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_capture is not null && key is { Pressed: true, PhysicalKeycode: Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down })
        {
            bool backwards = key.ShiftPressed || key.PhysicalKeycode is Key.Left or Key.Up;
            MoveCaptureFocus(backwards);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _ExitTree()
    {
        if (_window is not null) _window.FocusExited -= OnFocusLost;
        EndEditing();
    }

    private void Close()
    {
        if (_closing) return;
        _closing = true;
        _root.Hide();
        EndEditing();
        if (GodotObject.IsInstanceValid(_priorFocus) && _priorFocus!.IsVisibleInTree())
            _priorFocus.GrabFocus();
        QueueFree();
    }

    private void EndEditing()
    {
        if (!_editing || !GodotObject.IsInstanceValid(_host)) return;
        _editing = false;
        _host.StopFeedbackTest();
        _host.EndEditing();
    }

    private void OnFocusLost()
    {
        _host.StopFeedbackTest();
        if (_capture is null) return;
        FinishCapture();
        SetStatus("Capture interrompue après la perte de focus. Recommencez l’étape.");
    }

    private void BuildProfiles()
    {
        _inputHudEnabled = new CheckBox { Name = "InputHudEnabled", Text = "Afficher les commandes dans le HUD" };
        _inputHudEnabled.Toggled += enabled =>
        {
            if (_updating) return;
            _draft.InputHudEnabled = enabled;
            ShowValidation();
        };
        _content.AddChild(_inputHudEnabled);
        HBoxContainer rotation = Row(_content, 10);
        Text(rotation, "Rotation totale de la base (butée à butée, degrés)", 15, Muted);
        _wheelRotationRange = new SpinBox { Name = "WheelRotationRange", MinValue = 180, MaxValue = 2880, Step = 10, Value = 900, CustomMinimumSize = new(130, 0) };
        _wheelRotationRange.ValueChanged += value => { if (!_updating) { _draft.WheelRotationRangeDegrees = (float)value; ShowValidation(); } };
        rotation.AddChild(_wheelRotationRange);
        Label rotationHint = Text(rotation, "Réglez la même valeur dans le pilote constructeur ; le jeu ne pilote pas la base.", 13, Muted, wrap: true);
        rotationHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        HBoxContainer fov = Row(_content, 10);
        Text(fov, "Champ de vision vertical — vue intérieure (°, échelle LMU, véhicule courant)", 15, Muted);
        _interiorFov = new SpinBox
        {
            Name = "InteriorFov", MinValue = VehicleUserSettings.MinInteriorFovDegrees, MaxValue = VehicleUserSettings.MaxInteriorFovDegrees,
            Step = 1, Value = VehicleUserSettings.DefaultInteriorFovDegrees, CustomMinimumSize = new(130, 0)
        };
        _interiorFov.ValueChanged += value => { if (!_updating) _host.Cockpit.SetInteriorFov((float)value); };
        fov.AddChild(_interiorFov);
        Button resetFov = new() { Name = "ResetFov", Text = "Réinitialiser le FOV (véhicule courant)" };
        resetFov.Pressed += () => { _host.Cockpit.ResetFov(); RefreshVehicleSettings(); };
        fov.AddChild(resetFov);
        Button resetSeat = new() { Name = "ResetSeat", Text = "Réinitialiser le siège (véhicule courant)" };
        resetSeat.Pressed += () =>
        {
            _host.Cockpit.ResetSeat();
        };
        fov.AddChild(resetSeat);
        HBoxContainer motion = Row(_content, 10);
        Text(motion, "Mouvements de la vue cockpit et des harnais (%, 0 = fixe, véhicule courant)", 15, Muted);
        _viewMotion = new SpinBox
        {
            Name = "ViewMotion", MinValue = 0, MaxValue = VehicleUserSettings.MaxViewMotionPercent,
            Step = 5, Value = VehicleUserSettings.DefaultViewMotionPercent, CustomMinimumSize = new(130, 0)
        };
        _viewMotion.ValueChanged += value => { if (!_updating) _host.Cockpit.SetViewMotion((float)value); };
        motion.AddChild(_viewMotion);
        HBoxContainer mirrors = Row(_content, 10);
        Text(mirrors, "Rétroviseurs (véhicule courant) : « Par défaut » vise vers l'arrière depuis la vue du pilote ; « Réglé » ajoute un décalage en ° de vitre (+ = vers la droite / vers le haut)", 15, Muted);
        Button resetMirrors = new() { Name = "ResetMirrors", Text = "Réinitialiser les rétroviseurs" };
        resetMirrors.Pressed += () => { _host.Cockpit.ResetMirrors(); RefreshVehicleSettings(); };
        mirrors.AddChild(resetMirrors);
        string[] mirrorNames = ["Gauche", "Droit", "Central"];
        for (int m = 0; m < mirrorNames.Length; m++)
        {
            MirrorId id = (MirrorId)m;
            HBoxContainer row = Row(_content, 10);
            _mirrorRows[m] = row;
            Text(row, "Rétroviseur " + mirrorNames[m].ToLowerInvariant(), 15, Muted);
            CheckBox custom = new() { Name = "Mirror" + mirrorNames[m] + "Custom", Text = "Réglé (décoché : Par défaut)" };
            custom.Toggled += on => { if (!_updating) { _host.Cockpit.SetMirrorCustom(id, on); RefreshVehicleSettings(); } };
            _mirrorCustom[m] = custom;
            row.AddChild(custom);
            foreach ((int box, string axis) in new[] { (m * 2, "lacet"), (m * 2 + 1, "hauteur") })
            {
                Text(row, axis, 13, Muted);
                _mirrorBoxes[box] = new SpinBox
                {
                    Name = "Mirror" + mirrorNames[m] + (box % 2 == 0 ? "Lacet" : "Hauteur"), MinValue = -MirrorAdjustment.MaxDegrees,
                    MaxValue = MirrorAdjustment.MaxDegrees, Step = 0.5, CustomMinimumSize = new(100, 0)
                };
                _mirrorBoxes[box].ValueChanged += _ => { if (!_updating) ApplyMirrorBoxes(); };
                row.AddChild(_mirrorBoxes[box]);
            }
        }
        HBoxContainer profiles = Row(_content, 8);
        Text(profiles, "Profil", 15, Muted);
        _profiles = new OptionButton { Name = "ControlsProfiles", CustomMinimumSize = new(152, 0) };
        profiles.AddChild(_profiles);
        _profiles.ItemSelected += SelectProfile;
        _profileName = new LineEdit
        {
            Name = "ControlsProfileName",
            PlaceholderText = "Nom du profil",
            MaxLength = 80,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _profileName.TextChanged += name =>
        {
            if (_updating) return;
            _draft.Name = name;
            ShowValidation();
        };
        profiles.AddChild(_profileName);
        ActionButton(profiles, "Nouveau", NewHardwareProfile);
        ActionButton(profiles, "Dupliquer", DuplicateProfile);
        ActionButton(profiles, "Restaurer", RestoreProfile);
    }

    private void RefreshProfiles()
    {
        ControlProfile[] profiles = _host.Library.Profiles
            .Select(profile => _drafts.GetValueOrDefault(profile.Id, profile))
            .Concat(_drafts.Values.Where(draft => !_host.Library.Profiles.Any(profile => profile.Id == draft.Id)))
            .ToArray();
        _profileIds = profiles.Select(profile => profile.Id).ToArray();
        _profiles.Clear();
        foreach (ControlProfile profile in profiles)
        {
            bool active = profile.Id == _host.ActiveProfile.Id;
            _profiles.AddItem(string.IsNullOrWhiteSpace(profile.Name)
                ? "Profil sans nom" : active ? $"{profile.Name} · actif" : profile.Name);
        }
        _profiles.Select(Array.IndexOf(_profileIds, _draft.Id));
        _profileName.Text = _draft.Name;
        _inputHudEnabled.ButtonPressed = _draft.InputHudEnabled;
        _wheelRotationRange.Value = _draft.WheelRotationRangeDegrees;
        RefreshVehicleSettings();
    }

    /// <summary>Vehicle settings live in the host, not in the draft: read them each time the screen refreshes.</summary>
    private void RefreshVehicleSettings()
    {
        bool updating = _updating;
        _updating = true;
        _interiorFov.Value = _host.Cockpit.Current.InteriorFovDegrees;
        _viewMotion.Value = _host.Cockpit.Current.ViewMotionPercent;
        VehicleUserSettings settings = _host.Cockpit.Current;
        MirrorAdjustment[] turns = [settings.MirrorLeft, settings.MirrorRight, settings.MirrorCenter];
        bool[] custom = [settings.MirrorLeftCustom == true, settings.MirrorRightCustom == true, settings.MirrorCenterCustom == true];
        for (int m = 0; m < 3; m++)
        {
            (_mirrorBoxes[m * 2].Value, _mirrorBoxes[m * 2 + 1].Value) = (turns[m].YawDegrees, turns[m].PitchDegrees);
            _mirrorCustom[m].ButtonPressed = custom[m];
            _mirrorBoxes[m * 2].Editable = _mirrorBoxes[m * 2 + 1].Editable = custom[m];
            _mirrorRows[m].Visible = m < 2 || _host.Cockpit.CenterMirrorAdjustable;
        }
        _updating = updating;
    }

    private void ApplyMirrorBoxes()
    {
        VehicleUserSettings before = _host.Cockpit.Current;
        MirrorAdjustment[] stored = [before.MirrorLeft, before.MirrorRight, before.MirrorCenter];
        for (int m = 0; m < 3; m++)
        {
            MirrorAdjustment turn = new((float)_mirrorBoxes[m * 2].Value, (float)_mirrorBoxes[m * 2 + 1].Value);
            if (turn != stored[m]) _host.Cockpit.SetMirror((MirrorId)m, turn.YawDegrees, turn.PitchDegrees);
        }
    }

    private void SelectProfile(long index)
    {
        if (_updating || index < 0 || index >= _profileIds.Length) return;
        Guid id = _profileIds[index];
        if (_draft.Id == id) return;
        RememberDraft();
        _draft = _drafts.TryGetValue(id, out ControlProfile? remembered)
            ? remembered : _host.Library.Profiles.First(profile => profile.Id == id).Clone();
        RefreshDraft();
    }

    private void NewHardwareProfile()
    {
        RememberDraft();
        _draft = ControlDefaults.Hardware(UniqueName("Nouveau profil matériel"));
        RefreshDraft();
        _profileName.GrabFocus();
        _profileName.SelectAll();
    }

    private void DuplicateProfile()
    {
        RememberDraft();
        _draft = _draft.Duplicate(UniqueName($"{_draft.Name} · copie"));
        RefreshDraft();
        _profileName.GrabFocus();
        _profileName.SelectAll();
    }

    private string UniqueName(string preferred)
    {
        HashSet<string> names = _host.Library.Profiles.Select(profile => profile.Name)
            .Concat(_drafts.Values.Select(profile => profile.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string name = preferred;
        for (int number = 2; names.Contains(name); number++)
            name = $"{preferred} {number}";
        return name;
    }

    private void RestoreProfile()
    {
        ControlProfile defaults = DefaultsForDraft();
        _draft.Transmission = defaults.Transmission;
        _draft.Clutch = defaults.Clutch;
        _draft.LegacyKeyboardReverse = defaults.LegacyKeyboardReverse;
        _draft.InputHudEnabled = defaults.InputHudEnabled;
        _draft.WheelRotationRangeDegrees = defaults.WheelRotationRangeDegrees;
        _draft.Ffb = defaults.Ffb;
        _draft.Bindings.Clear();
        foreach (ActionBindings binding in defaults.Bindings) _draft.SetBindings(binding);
        RefreshDraft();
        if (_apply.Disabled) return;
        SetStatus("Valeurs par défaut chargées dans le brouillon.");
    }

    private ControlProfile DefaultsForDraft() => _draft.LegacyKeyboardReverse ? Defaults : ControlDefaults.Hardware(_draft.Name);

    private void RememberDraft() => _drafts[_draft.Id] = _draft;

    private void RefreshDraft()
    {
        StopWizard();
        _host.StopFeedbackTest();
        RememberDraft();
        _updating = true;
        RefreshProfiles();
        RefreshBindings();
        RefreshDevices();
        RefreshFeedbackFields();
        _updating = false;
        ResetPreview();
        ShowValidation();
    }

    private void Apply()
    {
        if (!ShowValidation()) return;
        _host.StopFeedbackTest();
        string? error = _host.Apply(_draft);
        if (error is not null)
        {
            SetStatus(error);
            return;
        }
        _draft = _host.ActiveProfile.Clone();
        RefreshDraft();
        SetStatus($"Profil « {_draft.Name} » appliqué et enregistré.");
    }

    private bool ShowValidation()
    {
        if (_updating) return true;
        IReadOnlyList<ProfileIssue> issues = ProfileValidation.Validate(_draft, _host.Devices);
        string? error = issues.FirstOrDefault()?.Message;
        if (error is null && _host.Library.Profiles.Any(profile => profile.Id != _draft.Id &&
            StringComparer.OrdinalIgnoreCase.Equals(profile.Name.Trim(), _draft.Name.Trim())))
            error = "Un profil porte déjà ce nom.";
        _apply.Disabled = error is not null;
        SetStatus(error);
        return error is null;
    }

    private void SetStatus(string? status) => _status.Text = status ?? "";

    private VBoxContainer BuildTab(string name)
    {
        MarginContainer tab = new() { Name = name };
        SetMargins(tab, 12, 12);
        _tabs.AddChild(tab);
        return Column(tab, 10);
    }

    private static VBoxContainer Column(Node parent, int separation = 8)
    {
        VBoxContainer column = new();
        column.AddThemeConstantOverride("separation", separation);
        parent.AddChild(column);
        return column;
    }

    private static HBoxContainer Row(Node parent, int separation = 8)
    {
        HBoxContainer row = new();
        row.AddThemeConstantOverride("separation", separation);
        parent.AddChild(row);
        return row;
    }

    private static VBoxContainer ScrollingColumn(Node parent, int separation = 8)
    {
        ScrollContainer scroll = new()
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FollowFocus = true
        };
        parent.AddChild(scroll);
        VBoxContainer column = Column(scroll, separation);
        column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return column;
    }

    private static Label Text(Node parent, string value, int size = 15, Color? color = null, bool wrap = false)
    {
        Label label = new()
        {
            Text = value,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off
        };
        label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } tint) label.AddThemeColorOverride("font_color", tint);
        parent.AddChild(label);
        return label;
    }

    private static Button ActionButton(Node parent, string title, Action action, bool primary = false)
    {
        Button button = new() { Text = title, CustomMinimumSize = new(0, 32) };
        if (primary)
        {
            button.AddThemeStyleboxOverride("normal", Box(Accent, 10));
            button.AddThemeColorOverride("font_color", Panel);
        }
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private static StyleBoxFlat Box(Color color, int padding)
    {
        StyleBoxFlat style = new()
        {
            BgColor = color,
            BorderColor = Border,
            ContentMarginLeft = padding,
            ContentMarginRight = padding,
            ContentMarginTop = padding * 0.55f,
            ContentMarginBottom = padding * 0.55f
        };
        style.SetCornerRadiusAll(8);
        style.SetBorderWidthAll(1);
        return style;
    }

    private static void SetMargins(MarginContainer margin, int horizontal, int vertical)
    {
        margin.AddThemeConstantOverride("margin_left", horizontal);
        margin.AddThemeConstantOverride("margin_right", horizontal);
        margin.AddThemeConstantOverride("margin_top", vertical);
        margin.AddThemeConstantOverride("margin_bottom", vertical);
    }

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
