using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <summary>
/// La séance de réglage : la voiture de la partie, le réglage A (référence), le réglage B (celui qu'on travaille), les relevés et les notes.
/// Appelée par un seul thread, celui de la fenêtre.
/// </summary>
public sealed class Session : IDisposable
{
    /// <summary>Durée gardée pour les courbes et les notes.</summary>
    public const int HistorySeconds = 30;
    private readonly Variant[] _variants = [new(), new()];
    private readonly Random _random = new();
    private FileSystemWatcher? _watcher;
    private volatile bool _touched;
    private DateTime _touchedAt;
    private bool _swapped;

    public Session(Game game, Player player, VehicleFile car) => (Game, Player, Car) = (game, player, car);

    public Game Game { get; }
    public Player Player { get; }
    public VehicleFile Car { get; private set; }
    /// <summary>Partie reliée ; nulle sans partie.</summary>
    public WorkshopMessage? Hello { get; private set; }
    public int Rate => Hello?.Rate is int rate and > 0 ? rate : 1000;
    public Variant A => _variants[0];
    public Variant B => _variants[1];
    /// <summary>Réglage qui roule.</summary>
    public int Slot { get; private set; }
    public Knob Selected { get; set; } = Knob.All[0];
    public List<WorkshopPoint> Points { get; } = [];
    /// <summary>Essai à l'aveugle : les réglages s'appellent 1 et 2 dans un ordre tiré au sort.</summary>
    public bool Blind { get; private set; }
    public string Status { get; private set; } = "";
    public event Action? Changed;
    public event Action<string>? Pressed;

    public string SlotName(int slot) => !Blind ? slot == 0 ? "A" : "B" : (slot == 0) != _swapped ? "1" : "2";

    /// <summary>Lit ce que le jeu et le disque ont apporté ; vrai s'il y a de nouveaux relevés.</summary>
    public bool Update()
    {
        while (Game.Messages.TryDequeue(out WorkshopMessage? message)) Handle(message);
        if (_touched && DateTime.UtcNow - _touchedAt > TimeSpan.FromMilliseconds(150)) ReloadFile();
        bool news = false;
        while (Game.Points.TryDequeue(out WorkshopPoint[]? points))
        {
            Points.AddRange(points);
            news = true;
        }
        int most = HistorySeconds * Rate;
        // Par paquets : retirer à chaque image déplacerait toute la liste.
        if (Points.Count > most + 5 * Rate) Points.RemoveRange(0, Points.Count - most);
        return news;
    }

    private void Handle(WorkshopMessage? message)
    {
        switch (message)
        {
            case null:
                Hello = null;
                Say("Partie fermée. La prochaine se reliera seule.");
                break;
            case { Verb: WorkshopVerb.Hello }:
                bool other = message.Vehicle != Car.Id || message.Manifest is { Length: > 0 } path && !Path.GetFullPath(path).Equals(Path.GetFullPath(Car.FilePath), StringComparison.OrdinalIgnoreCase);
                Hello = message;
                Points.Clear();
                Slot = 0;
                if (other) Open(new VehicleFile(message.Vehicle!, message.Manifest is { Length: > 0 } file ? file : null));
                Watch();
                Send(0);
                Send(1);
                Use(1, quiet: true);
                Say($"{Car.Name} à {message.Stage}, {message.Rate} Hz. Le réglage B roule.");
                break;
            case { Verb: WorkshopVerb.Car }:
                if (message.Text is { Length: > 0 } error) Say($"Réglage {SlotName(message.Slot)} refusé, l'ancien roule encore : {error}");
                break;
            case { Verb: WorkshopVerb.Use }:
                Slot = message.Slot;
                Changed?.Invoke();
                break;
            case { Verb: WorkshopVerb.Notice, Text: { } text }:
                Say(text);
                Tell(text);
                break;
            case { Verb: WorkshopVerb.Press, Text: { } press }:
                Pressed?.Invoke(press);
                break;
        }
    }

    /// <summary>Change de voiture ; les essais, propres à une voiture, repartent du fichier.</summary>
    public void Open(VehicleFile car)
    {
        Car = car;
        (_variants[0], _variants[1], Blind) = (new(), new(), false);
        Watch();
        Changed?.Invoke();
    }

    private void Watch()
    {
        _watcher?.Dispose();
        _watcher = new FileSystemWatcher(Path.GetDirectoryName(Car.FilePath)!, Path.GetFileName(Car.FilePath)) { EnableRaisingEvents = true };
        void Touch(object sender, FileSystemEventArgs e) => (_touchedAt, _touched) = (DateTime.UtcNow, true);
        _watcher.Changed += Touch;
        _watcher.Created += Touch;
        _watcher.Renamed += Touch;
    }

    private void ReloadFile()
    {
        _touched = false;
        try
        {
            if (!Car.Reload()) return;
            Send(0);
            Send(1);
            Say("vehicle.json relu.");
            Tell("vehicle.json relu");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { Say($"vehicle.json illisible, l'ancienne version roule encore : {e.Message}"); }
    }

    private void Send(int slot) => Game.Send(new(WorkshopVerb.Car) { Slot = slot, Manifest = Car.Preview(_variants[slot]), Mix = Knob.Mix(_variants[slot]) });
    /// <summary>Avis affiché dans le jeu.</summary>
    private void Tell(string text) => Game.Send(new(WorkshopVerb.Notice) { Text = text });

    private void Say(string text)
    {
        Status = text;
        Changed?.Invoke();
    }

    public double Value(Knob knob, int slot) => _variants[slot].Changes.TryGetValue(knob.Key, out double value) ? value : knob.Origin(Car, Player) ?? 0;

    /// <summary>Règle B ; une valeur nulle revient à celle du fichier.</summary>
    public void Set(Knob knob, double? value, bool tell = false)
    {
        if (value is { } v && Math.Round(v, knob.Decimals) != Math.Round(knob.Origin(Car, Player) ?? 0, knob.Decimals)) B.Changes[knob.Key] = Math.Round(v, knob.Decimals);
        else B.Changes.Remove(knob.Key);
        Send(1);
        if (tell) Tell($"{SlotName(1)} · {knob.Name} : {Report.Show(Value(knob, 1), knob.Decimals)} {knob.Unit}");
        Changed?.Invoke();
    }

    /// <summary>Un cran sur B : un quarantième de la plage.</summary>
    public void Nudge(int direction)
    {
        if (Selected.Origin(Car, Player) is not { } origin) return;
        (double min, double max) = Selected.Range(origin);
        Set(Selected, Math.Clamp(Value(Selected, 1) + direction * Math.Max((max - min) / 40, Math.Pow(10, -Selected.Decimals)), min, max), tell: true);
    }

    public void Select(int direction)
    {
        Knob[] usable = [.. Knob.All.Where(k => k.Origin(Car, Player) is not null)];
        int at = Array.IndexOf(usable, Selected);
        Selected = usable[(at + direction + usable.Length) % usable.Length];
        Tell($"{Selected.Name} : {Report.Show(Value(Selected, 1), Selected.Decimals)} {Selected.Unit}");
        Changed?.Invoke();
    }

    public void Use(int slot, bool quiet = false)
    {
        Slot = slot;
        Game.Send(new(WorkshopVerb.Use) { Slot = slot, Text = quiet ? null : $"Réglage {SlotName(slot)}" });
        Changed?.Invoke();
    }

    public void Toggle() => Use(1 - Slot);
    public void Mark() => Game.Send(new(WorkshopVerb.Mark));
    public void Return() => Game.Send(new(WorkshopVerb.Return));
    public void Rewind(float seconds) => Game.Send(new(WorkshopVerb.Rewind) { Seconds = seconds });

    /// <summary>B devient la référence ; il continue de rouler.</summary>
    public void KeepB()
    {
        _variants[0] = B.Copy();
        Send(0);
        Say("B est la nouvelle référence A.");
    }

    public void ResetB()
    {
        _variants[1] = A.Copy();
        Send(1);
        Say("B est revenu à A.");
    }

    /// <summary>Écrit B dans vehicle.json ; seuls les nombres réglés changent.</summary>
    public void SaveB()
    {
        try
        {
            int count = Car.Save(B);
            // Le fichier porte maintenant ces valeurs : l'essai n'a plus qu'à garder les réglages du joueur.
            foreach (Variant variant in _variants)
                foreach (string key in variant.Changes.Keys.Where(k => !k.StartsWith(Knob.PlayerPrefix, StringComparison.Ordinal) && Car.Read(k) == variant.Changes[k]).ToArray()) variant.Changes.Remove(key);
            Send(0);
            Send(1);
            Say(count == 0 ? "Rien à écrire : B ne change aucune valeur du véhicule." : $"{count} valeur(s) écrite(s) dans {Path.GetFileName(Path.GetDirectoryName(Car.FilePath))}/vehicle.json.");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { Say($"Rien n'a été écrit : {e.Message}"); }
    }

    public void StartBlind()
    {
        (Blind, _swapped) = (true, _random.Next(2) == 1);
        Use(_swapped ? 1 : 0);
        Say("À l'aveugle : 1 et 2 cachent A et B. Compare, puis dis lequel tu préfères.");
    }

    /// <summary>Fin de l'essai à l'aveugle : dévoile et note le choix.</summary>
    public void Prefer(int number)
    {
        int slot = (number == 1) != _swapped ? 0 : 1;
        Blind = false;
        Note($"À l'aveugle, préfère {(slot == 0 ? "A" : "B")}.");
        Say($"Tu préfères {(slot == 0 ? "A" : "B")} : {_variants[slot]}.");
        Tell($"C'était {(slot == 0 ? "A" : "B")}");
    }

    /// <summary>Garde les dernières secondes de conduite, les deux réglages et une remarque.</summary>
    public string Note(string text)
    {
        string folder = Notes.Save(this, text);
        Say($"Noté : {Path.GetFileName(folder)}");
        Tell("Noté");
        return folder;
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        Game.Dispose();
    }
}
