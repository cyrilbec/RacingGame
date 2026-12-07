using Avalonia;
using Avalonia.Controls;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Volet « Profils » : liste, nouveau, dupliquer, renommer, restaurer. Les refus passent par <c>Messages</c>.</summary>
internal sealed class ControlsProfiles : UserControl
{
    private readonly IHostControls _controls;
    private readonly Action<HostControlsResult> _report;
    private readonly ListBox _list = new() { MaxHeight = 240 };
    private readonly TextBox _name = new() { Width = 260, PlaceholderText = "Nom du profil" };
    private IReadOnlyList<HostProfileInfo> _profiles = [];
    private long _revision = -1;
    private bool _updating;

    public ControlsProfiles(IHostControls controls, Action<HostControlsResult> report)
    {
        _controls = controls;
        _report = report;
        _list.SelectionChanged += (_, _) =>
        {
            int i = _list.SelectedIndex;
            if (!_updating && i >= 0 && i < _profiles.Count) _report(_controls.SelectProfile(_profiles[i].Id));
        };
        StackPanel root = new() { Spacing = 8, Margin = new Thickness(12) };
        root.Children.Add(ControlsUi.Title("Profils"));
        root.Children.Add(_list);
        root.Children.Add(_name);
        root.Children.Add(ControlsUi.Row(
            ControlsUi.Btn("Nouveau", () => _report(_controls.NewProfile(_name.Text ?? ""))),
            ControlsUi.Btn("Dupliquer", () => _report(_controls.DuplicateProfile(_name.Text ?? ""))),
            ControlsUi.Btn("Renommer", () => _report(_controls.RenameProfile(_name.Text ?? ""))),
            ControlsUi.Btn("Restaurer", () => _report(_controls.RestoreProfile()))));
        Content = new ScrollViewer { Content = root };
    }

    public void Tick()
    {
        if (_controls.Revision == _revision) return;
        _revision = _controls.Revision;
        _updating = true;
        _profiles = _controls.Profiles;
        _list.ItemsSource = _profiles.Select(p => p.Name).ToArray();
        _list.SelectedIndex = _profiles.ToList().FindIndex(p => p.Id == _controls.ActiveProfileId);
        _updating = false;
    }
}
