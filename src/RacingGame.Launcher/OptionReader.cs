using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>
/// Lecteur générique : reçoit un catalogue et des groupes, construit une ligne par option,
/// affiche <c>GetState</c> et appelle <c>Set</c>. Aucune règle : bornes, visibilité, unités viennent du catalogue.
/// </summary>
public sealed class OptionReader : UserControl
{
    private readonly IOptionCatalog _catalog;
    private readonly List<Row> _rows = [];
    private readonly List<(TextBlock Header, List<Row> Rows)> _sections = [];
    private readonly TextBox? _filter;
    private readonly TextBlock? _overrides;
    private readonly Button? _reset;
    private long _revision = -1;
    private bool _readOnly, _updating;

    /// <summary>Choix « suit la qualité graphique » des réglages de rendu ; toute autre valeur la surcharge.</summary>
    private const string AutoChoice = "auto";

    /// <summary>Texte du filtre par nom ; vide sans filtre.</summary>
    public string Filter
    {
        get => _filter?.Text ?? "";
        set { if (_filter is not null) _filter.Text = value; }
    }

    /// <param name="searchable">Ajoute le filtre par nom et le suivi des réglages qui surchargent la qualité.</param>
    public OptionReader(IOptionCatalog catalog, IReadOnlyList<string> groups, bool searchable = false)
    {
        _catalog = catalog;
        StackPanel root = new() { Spacing = 6, Margin = new Thickness(12) };
        foreach (string group in groups)
        {
            TextBlock header = new() { Text = catalog.GroupLabel(group), FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 2) };
            root.Children.Add(header);
            List<Row> section = [];
            _sections.Add((header, section));
            foreach (OptionDescriptor d in catalog.Descriptors.Where(d => d.Group == group))
            {
                Row row = new(this, d);
                _rows.Add(row);
                section.Add(row);
                root.Children.Add(row.Container);
            }
        }
        ScrollViewer list = new() { Content = root };
        if (!searchable) Content = list;
        else
        {
            _filter = new TextBox { PlaceholderText = "Filtrer par nom d'option" };
            _filter.TextChanged += (_, _) => ApplyFilter();
            _overrides = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            _reset = new Button { Content = "Tout remettre en Auto" };
            _reset.Click += (_, _) => ResetOverrides();
            StackPanel top = new() { Spacing = 6, Margin = new Thickness(12, 12, 12, 0) };
            top.Children.Add(_filter);
            top.Children.Add(new TextBlock
            {
                Text = "« Qualité graphique » règle toutes les options en « Auto ». Une option mise sur une autre valeur (en orange) passe avant la qualité.",
                TextWrapping = TextWrapping.Wrap, Opacity = 0.8,
            });
            StackPanel status = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
            status.Children.Add(_overrides);
            status.Children.Add(_reset);
            top.Children.Add(status);
            DockPanel page = new();
            DockPanel.SetDock(top, Dock.Top);
            page.Children.Add(top);
            page.Children.Add(list);
            Content = page;
        }
        Refresh();
    }

    private void ResetOverrides()
    {
        foreach (Row row in _rows.Where(r => r.Overridden).ToArray()) _catalog.Set(row.Descriptor.Id, OptionValue.Of(AutoChoice));
        Refresh();
    }

    /// <summary>Visibilité des lignes (catalogue et filtre) et des titres de groupe.</summary>
    private void ApplyFilter()
    {
        string query = Filter.Trim();
        foreach ((TextBlock header, List<Row> rows) in _sections)
        {
            bool any = false;
            foreach (Row row in rows)
            {
                row.Container.IsVisible = row.Visible && (query.Length == 0 || CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                    row.Descriptor.Label, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
                any |= row.Container.IsVisible;
            }
            header.IsVisible = any;
        }
    }

    /// <summary>À appeler à chaque image : relit les états si la révision ou la lecture seule a changé.</summary>
    public void Tick()
    {
        if (_catalog.Revision != _revision || _catalog.IsReadOnly != _readOnly) Refresh();
    }

    private void Refresh()
    {
        _revision = _catalog.Revision;
        _readOnly = _catalog.IsReadOnly;
        _updating = true;
        try { foreach (Row row in _rows) row.Refresh(_catalog.GetState(row.Descriptor.Id), _readOnly); }
        finally { _updating = false; }
        ApplyFilter();
        if (_overrides is null) return;
        int count = _rows.Count(r => r.Overridden);
        _overrides.Text = count switch
        {
            0 => "Toutes les options suivent la qualité.",
            1 => "1 option passe avant la qualité.",
            _ => $"{count} options passent avant la qualité.",
        };
        _reset!.IsVisible = count > 0;
        _reset.IsEnabled = !_readOnly;
    }

    private void Commit(OptionDescriptor d, OptionValue value)
    {
        if (_updating) return;
        _catalog.Set(d.Id, value);
        Refresh();
    }

    private static string Mention(OptionApply apply) => apply switch
    {
        OptionApply.NextAttempt => "au prochain essai",
        OptionApply.NextStart => "au prochain départ",
        OptionApply.NextLaunch => "au prochain lancement",
        _ => "",
    };

    private sealed class Row
    {
        public readonly OptionDescriptor Descriptor;
        public readonly StackPanel Panel = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
        /// <summary>La ligne et, dessous, son texte d'aide.</summary>
        public readonly StackPanel Container = new() { Spacing = 2 };
        public bool Visible { get; private set; }
        public bool Overridden { get; private set; }
        private readonly TextBlock _label;
        private readonly OptionReader _owner;
        private readonly ToggleSwitch? _toggle;
        private readonly Slider? _slider;
        private readonly NumericUpDown? _number;
        private readonly ComboBox? _combo;
        private readonly CalendarDatePicker? _date;
        private readonly TimePicker? _time;
        private readonly TextBox? _text;
        private readonly TextBlock _unit = new() { VerticalAlignment = VerticalAlignment.Center };
        private IReadOnlyList<OptionChoice>? _choices;

        public Row(OptionReader owner, OptionDescriptor d)
        {
            _owner = owner;
            Descriptor = d;
            _label = new TextBlock { Text = d.Label, Width = 240, VerticalAlignment = VerticalAlignment.Center };
            Panel.Children.Add(_label);
            switch (d.Kind)
            {
                case OptionKind.Toggle:
                    _toggle = new ToggleSwitch();
                    _toggle.IsCheckedChanged += (_, _) => Commit(OptionValue.Of(_toggle.IsChecked == true));
                    Panel.Children.Add(_toggle);
                    break;
                case OptionKind.Integer:
                case OptionKind.Real:
                    _slider = new Slider { Minimum = d.Min, Maximum = d.Max, Width = 240, VerticalAlignment = VerticalAlignment.Center };
                    _number = new NumericUpDown
                    {
                        Minimum = (decimal)d.Min, Maximum = (decimal)d.Max, Increment = (decimal)d.Step, Width = 130,
                        FormatString = "0." + new string('#', Decimals(d.Step)),
                    };
                    _slider.PropertyChanged += (_, e) =>
                    {
                        if (e.Property == Avalonia.Controls.Primitives.RangeBase.ValueProperty && !_owner._updating) Commit(OptionValue.Of(_slider.Value));
                    };
                    _number.ValueChanged += (_, e) =>
                    {
                        if (e.NewValue is decimal v) Commit(OptionValue.Of((double)v));
                    };
                    Panel.Children.Add(_slider);
                    Panel.Children.Add(_number);
                    // Unité relue à chaque rafraîchissement : le catalogue peut la composer (réglages de garage : origine et écart).
                    _unit.Text = d.Unit;
                    if (d.Unit.Length > 0) Panel.Children.Add(_unit);
                    break;
                case OptionKind.Choice:
                    _combo = new ComboBox { Width = 340 };
                    _combo.SelectionChanged += (_, _) =>
                    {
                        if (_choices is not null && _combo.SelectedIndex >= 0 && _combo.SelectedIndex < _choices.Count)
                            Commit(OptionValue.Of(_choices[_combo.SelectedIndex].Id));
                    };
                    Panel.Children.Add(_combo);
                    Panel.Children.Add(_unit);
                    break;
                case OptionKind.Date:
                    _date = new CalendarDatePicker
                    {
                        SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy",
                        Width = 160,
                    };
                    _date.DisplayDateStart = DateOnly.FromDayNumber((int)d.Min).ToDateTime(TimeOnly.MinValue);
                    _date.DisplayDateEnd = DateOnly.FromDayNumber((int)d.Max).ToDateTime(TimeOnly.MinValue);
                    _date.SelectedDateChanged += (_, _) =>
                    {
                        if (_date.SelectedDate is { } day) Commit(OptionValue.Of(DateOnly.FromDateTime(day).DayNumber));
                    };
                    Panel.Children.Add(_date);
                    Panel.Children.Add(_unit);
                    break;
                case OptionKind.Time:
                    _time = new TimePicker { ClockIdentifier = "24HourClock", MinuteIncrement = Math.Max(1, (int)d.Step), Width = 220 };
                    _time.SelectedTimeChanged += (_, e) =>
                    {
                        if (e.NewTime is { } t) Commit(OptionValue.Of((int)t.TotalMinutes));
                    };
                    Panel.Children.Add(_time);
                    Panel.Children.Add(_unit);
                    break;
                case OptionKind.Text:
                    _text = new TextBox { Width = 420, MaxLength = 100 };
                    // Validé en quittant le champ ou par Entrée ; en lecture seule, rien n'est envoyé.
                    _text.LostFocus += (_, _) => CommitText();
                    _text.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) CommitText(); };
                    Panel.Children.Add(_text);
                    break;
                default:
                    Button button = new() { Content = d.Label };
                    button.Click += (_, _) => Commit(OptionValue.Of(true));
                    Panel.Children.RemoveAt(0);
                    Panel.Children.Add(button);
                    break;
            }
            string mention = Mention(d.Apply);
            if (mention.Length > 0) Panel.Children.Add(new TextBlock { Text = mention, Opacity = 0.6, FontStyle = FontStyle.Italic, VerticalAlignment = VerticalAlignment.Center });
            Container.Children.Add(Panel);
            if (OptionHelp.Tip(d.Id) is { } tip)
            {
                // Sur le conteneur, à fond transparent : l'infobulle reste lisible quand la ligne est grisée.
                Container.Background = Brushes.Transparent;
                ToolTip.SetTip(Container, new TextBlock { Text = tip, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 });
            }
            if (OptionHelp.For(d.Id) is { } help)
                Container.Children.Add(new TextBlock { Text = help, FontSize = 12, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        }

        private void Commit(OptionValue value) => _owner.Commit(Descriptor, value);

        private void CommitText()
        {
            if (_text is { IsReadOnly: false } && !_owner._updating) Commit(OptionValue.Of(_text.Text ?? ""));
        }

        private static int Decimals(double step)
        {
            string text = step.ToString("0.########", CultureInfo.InvariantCulture);
            int dot = text.IndexOf('.');
            return dot < 0 ? 0 : text.Length - dot - 1;
        }

        public void Refresh(OptionState state, bool readOnly)
        {
            Visible = state.Visible;
            Overridden = state.Visible && Descriptor.Kind == OptionKind.Choice && state.Choices.Count > 0
                && state.Choices[0].Id == AutoChoice && state.Value.Choice != AutoChoice;
            if (Overridden) _label.Foreground = Brushes.Orange;
            else _label.ClearValue(TextBlock.ForegroundProperty);
            Panel.IsEnabled = state.Enabled && !readOnly || Descriptor.Kind == OptionKind.Text;
            if (_toggle is not null) _toggle.IsChecked = state.Value.AsBool;
            if (_slider is not null || _number is not null) RefreshRange(state.Value.Number);
            if (_combo is not null) RefreshChoices(state);
            if (_date is not null) _date.SelectedDate = DateOnly.FromDayNumber((int)state.Value.Number).ToDateTime(TimeOnly.MinValue);
            if (_text is not null)
            {
                _text.IsReadOnly = !state.Enabled || readOnly;
                if (!_text.IsFocused || _text.IsReadOnly) _text.Text = state.Value.Choice ?? "";
            }
            if (_time is not null) _time.SelectedTime = TimeSpan.FromMinutes(state.Value.Number);
            if (_date is not null || _time is not null || _combo is not null || _slider is not null)
                _unit.Text = _owner._catalog.Descriptors.FirstOrDefault(x => x.Id == Descriptor.Id)?.Unit ?? Descriptor.Unit;
        }

        /// <summary>Bornes et pas du catalogue (qui peuvent changer avec le véhicule), puis la valeur.</summary>
        private void RefreshRange(double value)
        {
            OptionDescriptor d = _owner._catalog.Descriptors.FirstOrDefault(x => x.Id == Descriptor.Id) ?? Descriptor;
            if (_slider is not null && (_slider.Minimum != d.Min || _slider.Maximum != d.Max))
            {
                if (d.Min > _slider.Maximum) { _slider.Maximum = d.Max; _slider.Minimum = d.Min; }
                else { _slider.Minimum = d.Min; _slider.Maximum = d.Max; }
            }

            if (_number is not null && (_number.Minimum != (decimal)d.Min || _number.Maximum != (decimal)d.Max || _number.Increment != (decimal)d.Step))
            {
                if ((decimal)d.Min > _number.Maximum) { _number.Maximum = (decimal)d.Max; _number.Minimum = (decimal)d.Min; }
                else { _number.Minimum = (decimal)d.Min; _number.Maximum = (decimal)d.Max; }
                _number.Increment = (decimal)d.Step;
                _number.FormatString = "0." + new string('#', Decimals(d.Step));
            }

            if (_slider is not null) _slider.Value = value;
            if (_number is not null) _number.Value = (decimal)value;
        }

        private void RefreshChoices(OptionState state)
        {
            if (!ReferenceEquals(_choices, state.Choices))
            {
                _choices = state.Choices;
                _combo!.ItemsSource = state.Choices.Select(c => c.Label).ToArray();
            }
            int index = -1;
            for (int i = 0; i < state.Choices.Count; i++)
                if (state.Choices[i].Id == state.Value.Choice) { index = i; break; }
            _combo!.SelectedIndex = index;
        }
    }
}
