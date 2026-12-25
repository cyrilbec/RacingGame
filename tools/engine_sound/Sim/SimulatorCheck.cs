namespace EngineSound.Sim;

/// <summary>Contrôle sans périphérique audio : conduite scriptée, images de la fenêtre et mesure du son.</summary>
public sealed partial class SimulatorForm
{
    private const int Block = 960;

    /// <summary>Conduite scriptée sans périphérique audio : écrit le son et des images, et résume.</summary>
    public string SelfCheck(string png, string wav, string? vehicle)
    {
        if (vehicle is not null)
        {
            if (!_vehicle.Items.Contains(vehicle)) return $"{vehicle} : véhicule sans audio.pipeEngine ou inconnu.";
            _vehicle.SelectedItem = vehicle;
        }
        if (_car is not { } car) return _message.Text;
        string stem = Path.ChangeExtension(png, null);
        _sim.Contacts.Waits = true;
        float[] block = new float[Block];
        List<float> sound = [];
        double rpm = 0, speed = 0;
        int gear = 0, events = 0;
        for (int k = 0; k < 2400; k++)
        {
            events += Script(k);
            _sim.Render(block);
            sound.AddRange(block);
            SimulatorState s = _sim.State;
            (rpm, speed, gear) = (Math.Max(rpm, s.Rpm), Math.Max(speed, s.Speed), Math.Max(gear, s.Gear));
            if (k % 3 == 2) Refresh(.03);
            if (k == 1150) Shot(png);
            if (k == 2150) Shot($"{stem}_exterieur.png");
        }
        float[] samples = sound.ToArray();
        Wav.Write(wav, samples);
        string settings = Settings(car, stem);
        Windows(stem);
        return $"{car.Id} : {car.Shape.Angles.Length} cylindres, V à {car.Shape.BankAngleDeg:0}°, ordre {string.Join("-", car.Shape.Order)} ; {events} commandes ; " +
            $"régime max {rpm:0} ; vitesse max {speed * 3.6:0} km/h ; rapport max {gear} ; {Measure(samples)} ; moteur en marche {_sim.State.Running}{settings}";
    }

    /// <summary>
    /// Repère chaque réglage voiture lancée à pleins gaz, dans l'habitacle, et dessine chaque page : rend les clés sans réglage et les réglages muets dans
    /// cette conduite, avec le moment où ils s'entendent.
    /// </summary>
    private string Settings(GameVehicle car, string stem)
    {
        LoadVehicle(car.Id);
        car = _car!;
        float[] block = new float[Block], effect = new float[8192];
        (_sim.Input.Throttle, _sim.Input.Brake, _sim.Listening.Inside) = (true, false, true);
        _sim.Shift(1);
        for (int k = 0; k < 800; k++) _sim.Render(block);
        List<string> silent = [], heard = [];
        for (int page = 0; page < _settings.Pages.Count; page++)
        {
            _settings.Open(page);
            using (Bitmap image = new(_side.Width, _side.Height))
            {
                _side.DrawToBitmap(image, new Rectangle(Point.Empty, _side.Size));
                image.Save($"{stem}_page_{page + 1:00}.png");
            }
            foreach (Setting s in _settings.Pages[page].Settings.Where(s => s.Kind != SettingKind.Bench))
            {
                // Une fenêtre qui perd le focus relâche les pédales.
                _sim.Input.Throttle = true;
                _settings.Trace(s);
                bool shown = s.Name == "Note du pont";
                if (shown)
                {
                    s.Set(car.Tuned, 1.5);
                    Tune();
                }
                for (int k = 0; k < 40; k++)
                {
                    _sim.Render(block);
                    if (shown) Refresh(.01);
                }
                Refresh(.02);
                if (shown)
                {
                    Shot($"{stem}_reperage.png");
                    s.Set(car.Tuned, car.Saved(s));
                }
                double db = 20 * Math.Log10(_view.Data.Effect.Rms + 1e-9);
                if (db < -70) silent.Add($"{s.Name} [{s.When}]");
                else heard.Add($"{s.Name} {db:0} dB vers {_view.Data.Effect.MainHz():0} Hz");
                _settings.Trace(null);
            }
        }
        return $"\nclés sans réglage : {string.Join(", ", SettingPages.Missing(car, [.. _settings.Pages]).DefaultIfEmpty("aucune"))}" +
            $"\naudibles ({heard.Count}) : {string.Join(" ; ", heard)}\nmuets à pleins gaz dans l'habitacle ({silent.Count}) : {string.Join(" ; ", silent)}";
    }

    /// <summary>Crête, niveau moyen, seconde la plus faible, échantillons saturés ou non finis.</summary>
    private static string Measure(float[] samples)
    {
        const int Second = 2 * AudioOut.Rate;
        double Rms(IEnumerable<float> x) => Math.Sqrt(x.Average(v => (double)v * v));
        double quietest = samples.Chunk(Second).Skip(1).Min(c => Rms(c));
        return $"crête {samples.Max(Math.Abs):0.000} ; niveau efficace {Rms(samples):0.000}, seconde la plus faible {quietest:0.000} ; " +
            $"saturés {samples.Count(v => Math.Abs(v) >= 1)} ; non finis {samples.Count(v => !float.IsFinite(v))}";
    }

    /// <summary>
    /// Coups de gaz, rapports en boîte automatique, vibreur, glisse, sols meubles, chocs, pluie, roues bloquées, raclement,
    /// compléments, vue extérieure, un réglage changé, moteur seul et détonation, par leurs touches ; rend le nombre de commandes.
    /// </summary>
    private int Script(int k)
    {
        DriverInput i = _sim.Input;
        RoadEffects road = _sim.Road;
        int events = 0;
        void At(double when, Action action)
        {
            if (k != (int)Math.Round(when * 100)) return;
            action();
            events++;
        }
        void Press(double when, Keys key) => At(when, () => Key(key, true, false));
        void Hold(double from, double to, Keys key)
        {
            Press(from, key);
            At(to, () => Key(key, false, false));
        }
        Press(.2, Keys.Enter);
        Hold(2.5, 2.9, Keys.Z);
        At(4, () => { i.Throttle = true; i.AutoGearbox = true; _sim.Shift(1); });
        Hold(8, 8.6, Keys.V); Hold(9, 9.6, Keys.X);
        At(10, () => road.Left = Ground.Grass); At(10.5, () => road.Left = Ground.Gravel); At(11, () => road.Left = Ground.Sand); At(11.5, () => road.Left = Ground.Road);
        for (int trial = 0; trial < 4; trial++) Press(12 + .3 * trial, Keys.D1 + trial);
        At(13.2, () => (road.Rain, road.Wet) = (1, 1)); At(13.8, () => (road.Rain, road.Wet) = (0, 0));
        Press(14, Keys.J);
        At(15, () => { i.Throttle = false; i.Brake = true; });
        Hold(16.5, 17, Keys.F); Hold(17.2, 17.6, Keys.U);
        // Les mêmes commandes avec les anciens sons.
        Press(17.7, Keys.H); Hold(17.72, 17.8, Keys.X);
        for (int strike = 0; strike < RoadEffects.Impacts.Length; strike++) Press(17.8 + .02 * strike, Keys.D1 + strike);
        Press(17.98, Keys.H);
        At(18, () => { i.Brake = false; i.Throttle = true; });
        Press(19, Keys.C);
        At(20, () => { _car!.Tuned.Pipes.Muffler = Math.Min(1, _car.Tuned.Pipes.Muffler + .3); Tune(); });
        Press(20.5, Keys.N); Press(21, Keys.N);
        Press(22, Keys.C); Press(22.4, Keys.K); Press(22.7, Keys.C); Press(23, Keys.B);
        return events;
    }

    private void Shot(string path)
    {
        using Bitmap image = new(Width, Height);
        DrawToBitmap(image, new Rectangle(Point.Empty, Size));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        image.Save(path);
    }

    /// <summary>La fenêtre entière à sa taille minimale, puis panneau masqué, puis la liste des touches.</summary>
    private void Windows(string stem)
    {
        Size = MinimumSize;
        Shot($"{stem}_fenetre_min.png");
        TogglePanel();
        Shot($"{stem}_fenetre_min_sans_panneau.png");
        _view.ShowKeys = true;
        Shot($"{stem}_fenetre_min_touches.png");
        _view.ShowKeys = false;
        TogglePanel();
    }
}
