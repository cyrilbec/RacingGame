using EngineSound.Sim;

namespace CarWorkshop.Ui;

/// <summary>Partie, bascule A/B, points de retour, notes et raccourcis.</summary>
public sealed class CommandPanel(Session session, Shortcuts shortcuts, Func<string> ask) : Painted
{
    private string _stage = Launcher.Stages.FirstOrDefault() ?? "";
    private string _launch = "";
    private bool _launching, _showKeys, _confirm;

    protected override float Compose(Graphics g)
    {
        float y = 10, wide = Wide - 2 * Margin0;
        y += Write(g, session.Car.Name, Theme.Title, Theme.Ink, Margin0, y, wide) + 2;
        if (session.Hello is { } hello)
        {
            string weight = hello.Weight is { } own ? $" Ton poids de direction personnel ({Report.Show(own, 2)}) remplace celui du fichier ; l'essai le change dans la même proportion." : "";
            y += Write(g, $"En piste à {hello.Stage}.{weight}", Plain, Theme.Live, Margin0, y, wide) + 8;
        }
        else
        {
            y += Write(g, "Aucune partie reliée. Lance le jeu ici, ou depuis son launcher : une partie seul en piste se relie toute seule.", Plain, Theme.Dim, Margin0, y, wide) + 6;
            y += Chips(g, Project.Vehicles().Select(v => (v, v == session.Car.Id, Theme.Blue, (Action)(() => session.Open(new VehicleFile(v))))), Margin0, y);
            y += Chips(g, [.. Launcher.Stages.Select(s => (s, s == _stage, Theme.Blue, (Action)(() => Pick(s)))), (_launching ? "Le jeu se prépare…" : "Lancer le jeu", !_launching, Theme.Live, Launch)], Margin0, y);
            if (_launch.Length > 0) y += Write(g, _launch, Plain, Theme.Red, Margin0, y, wide) + 6;
        }
        string Key(string id) => shortcuts.KeyOf(id) is { Length: > 0 } key ? $"  {key.Replace(Shortcuts.Keyboard, "")}" : "";
        bool on = session.Hello is not null;
        y += Chips(g,
        [
            ($"Réglage {session.SlotName(0)}", session.Slot == 0, Theme.Warm, () => session.Use(0)), ($"Réglage {session.SlotName(1)}", session.Slot == 1, Theme.Live, () => session.Use(1)),
            ("Bascule" + Key("bascule"), false, Theme.Ink, session.Toggle),
            ("Retenir ce point" + Key("marque"), false, Theme.Ink, session.Mark), ("Revenir au point" + Key("retour"), false, Theme.Ink, session.Return),
            ($"Reculer de {Shortcuts.RewindSeconds} s" + Key("recul"), false, Theme.Ink, () => session.Rewind(Shortcuts.RewindSeconds))
        ], Margin0, y);
        y += session.Blind
            ? Chips(g, [("Je préfère 1", true, Theme.Blue, () => session.Prefer(1)), ("Je préfère 2", true, Theme.Blue, () => session.Prefer(2))], Margin0, y)
            : Chips(g,
            [
                ("Prendre une note…" + Key("note"), false, Theme.Ink, () => { if (ask() is { Length: > 0 } text) session.Note(text); }), ("À l'aveugle", false, Theme.Blue, () => { if (on) session.StartBlind(); }),
                ("B devient A", false, Theme.Ink, session.KeepB), ("Remettre B sur A", false, Theme.Ink, session.ResetB),
                (_confirm ? "Confirmer : écrire dans vehicle.json" : "Écrire B dans vehicle.json", _confirm, Theme.Red, Save), ("Raccourcis", _showKeys, Theme.Ink, () => { _showKeys = !_showKeys; Fit(); })
            ], Margin0, y);
        if (_showKeys)
        {
            y += Write(g, "Clique un raccourci, puis appuie sur une touche ou un bouton du volant, partie en cours.", Plain, Theme.Dim, Margin0, y, wide) + 4;
            y += Chips(g, shortcuts.All.Select(s => ($"{s.Name} : {(shortcuts.Learning == s.Id ? "appuie…" : shortcuts.KeyOf(s.Id) is { Length: > 0 } key ? key : "aucun")}", shortcuts.Learning == s.Id, Theme.Live,
                (Action)(() => { shortcuts.Learning = shortcuts.Learning == s.Id ? null : s.Id; Fit(); }))), Margin0, y);
        }
        if (!session.Blind) y += Write(g, $"A : {session.A}\nB : {session.B}", Plain, Theme.Dim, Margin0, y + 2, wide) + 4;
        if (session.Status.Length > 0) y += Write(g, session.Status, Plain, Theme.Ink, Margin0, y + 2, wide) + 4;
        return y + 8;
    }

    private void Pick(string stage)
    {
        _stage = stage;
        Fit();
    }

    /// <summary>Écrire demande deux clics : le fichier du jeu change.</summary>
    private void Save()
    {
        _confirm = !_confirm;
        if (!_confirm) session.SaveB();
        Fit();
    }

    private async void Launch()
    {
        if (_launching) return;
        (_launching, _launch) = (true, "");
        Fit();
        try { _launch = await Launcher.Start(session.Car.Id, _stage); }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or InvalidDataException) { _launch = e.Message; }
        _launching = false;
        Fit();
    }
}
