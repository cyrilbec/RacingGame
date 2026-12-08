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
    private long _revision = -1;
    private bool _readOnly, _updating;

    public OptionReader(IOptionCatalog catalog, IReadOnlyList<string> groups)
    {
        _catalog = catalog;
        StackPanel root = new() { Spacing = 6, Margin = new Thickness(12) };
        foreach (string group in groups)
        {
            root.Children.Add(new TextBlock { Text = catalog.GroupLabel(group), FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 2) });
            foreach (OptionDescriptor d in catalog.Descriptors.Where(d => d.Group == group))
            {
                Row row = new(this, d);
                _rows.Add(row);
                root.Children.Add(row.Panel);
            }
        }
        Content = new ScrollViewer { Content = root };
        Refresh();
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
        private readonly OptionReader _owner;
        private readonly ToggleSwitch? _toggle;
        private readonly Slider? _slider;
        private readonly NumericUpDown? _number;
        private readonly ComboBox? _combo;
        private readonly CalendarDatePicker? _date;
        private readonly TimePicker? _time;
        private readonly TextBlock _unit = new() { VerticalAlignment = VerticalAlignment.Center };
        private IReadOnlyList<OptionChoice>? _choices;

        public Row(OptionReader owner, OptionDescriptor d)
        {
            _owner = owner;
            Descriptor = d;
            Panel.Children.Add(new TextBlock { Text = d.Label, Width = 240, VerticalAlignment = VerticalAlignment.Center });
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
                    if (d.Unit.Length > 0) Panel.Children.Add(new TextBlock { Text = d.Unit, VerticalAlignment = VerticalAlignment.Center });
                    break;
                case OptionKind.Choice:
                    _combo = new ComboBox { Width = 260 };
                    _combo.SelectionChanged += (_, _) =>
                    {
                        if (_choices is not null && _combo.SelectedIndex >= 0 && _combo.SelectedIndex < _choices.Count)
                            Commit(OptionValue.Of(_choices[_combo.SelectedIndex].Id));
                    };
                    Panel.Children.Add(_combo);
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
                default:
                    Button button = new() { Content = d.Label };
                    button.Click += (_, _) => Commit(OptionValue.Of(true));
                    Panel.Children.RemoveAt(0);
                    Panel.Children.Add(button);
                    break;
            }
            string mention = Mention(d.Apply);
            if (mention.Length > 0) Panel.Children.Add(new TextBlock { Text = mention, Opacity = 0.6, FontStyle = FontStyle.Italic, VerticalAlignment = VerticalAlignment.Center });
        }

        private void Commit(OptionValue value) => _owner.Commit(Descriptor, value);

        private static int Decimals(double step)
        {
            string text = step.ToString("0.########", CultureInfo.InvariantCulture);
            int dot = text.IndexOf('.');
            return dot < 0 ? 0 : text.Length - dot - 1;
        }

        public void Refresh(OptionState state, bool readOnly)
        {
            Panel.IsVisible = state.Visible;
            Panel.IsEnabled = state.Enabled && !readOnly;
            if (_toggle is not null) _toggle.IsChecked = state.Value.AsBool;
            if (_slider is not null) _slider.Value = state.Value.Number;
            if (_number is not null) _number.Value = (decimal)state.Value.Number;
            if (_combo is not null) RefreshChoices(state);
            if (_date is not null) _date.SelectedDate = DateOnly.FromDayNumber((int)state.Value.Number).ToDateTime(TimeOnly.MinValue);
            if (_time is not null) _time.SelectedTime = TimeSpan.FromMinutes(state.Value.Number);
            if (_date is not null || _time is not null)
                _unit.Text = _owner._catalog.Descriptors.FirstOrDefault(x => x.Id == Descriptor.Id)?.Unit ?? Descriptor.Unit;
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
