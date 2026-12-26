using CarWorkshop;
using CarWorkshop.Ui;

if (args.Length > 0 && args[0] is not "fenetre") return Cli.Run(args);

// « fenetre <voiture> [réglage=valeur ...] [--image fichier.png] » : ouverture sur un essai ; --image dessine la fenêtre et sort.
Exception? failure = null;
Thread window = new(() =>
{
    try
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        List<string> words = [.. args.Skip(1)];
        string? image = null;
        if (words.IndexOf("--image") is int at and >= 0 && at + 1 < words.Count)
        {
            image = words[at + 1];
            words.RemoveRange(at, 2);
        }
        using Game game = image is null ? new Game() : new Game($"RacingGame.Workshop.{Environment.ProcessId}");
        using Session session = new(game, Player.Load(), new VehicleFile(words.Count > 0 ? Project.Find(words[0]) : Project.Vehicles()[0]));
        foreach (var (key, value) in words.Skip(1).Select(Variant.Parse)) session.B.Changes[key] = value;
        using WorkshopForm form = new(session);
        if (image is not null) form.Shown += (_, _) => form.CaptureWhenReady(image);
        Application.Run(form);
    }
    catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { failure = e; }
});
window.SetApartmentState(ApartmentState.STA);
window.Start();
window.Join();
if (failure is null) return 0;
MessageBox.Show(failure is IOException ? $"L'atelier est peut-être déjà ouvert.\n\n{failure.Message}" : failure.Message, "Atelier voiture");
return 1;
