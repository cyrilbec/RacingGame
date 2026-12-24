using System.Diagnostics;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Contrôle sans périphérique audio : conduite scriptée, architectures jouées, images de la vue et durée de son dessin.</summary>
public sealed partial class SimulatorForm
{
    private const int Block = 960;

    private sealed record Totals
    {
        public double Rpm, Speed, Peak;
        public int Gear, Events;
    }

    /// <summary>Conduite scriptée sans périphérique audio : écrit le son et des images, et résume.</summary>
    public string SelfCheck(string png, string wav, string? vehicle)
    {
        if (vehicle is not null) _vehicle.SelectedItem = vehicle;
        float[] block = new float[Block];
        List<float> sound = [];
        Totals totals = new();
        for (int k = 0; k < 2400; k++)
        {
            Script(k, totals);
            _sim.Render(block);
            sound.AddRange(block);
            SimulatorState s = _sim.State;
            (totals.Rpm, totals.Speed, totals.Gear, totals.Peak) = (Math.Max(totals.Rpm, s.Rpm), Math.Max(totals.Speed, s.Speed), Math.Max(totals.Gear, s.Gear), Math.Max(totals.Peak, s.Peak));
            if (k % 3 == 2) Refresh(.03);
            if (k == 1150) Shot(png);
        }
        float[] samples = sound.ToArray();
        Wav.Write(wav, samples, 2);
        string drive = $"{totals.Events} commandes ; régime max {totals.Rpm:0} ; vitesse max {totals.Speed * 3.6:0} km/h ; rapport max {totals.Gear} ; crête {totals.Peak:0.00} ; échantillons finis {samples.All(float.IsFinite)} ; moteur en marche {_sim.State.Running}";
        if (_pipe is not null) return $"{_id} : {drive}";
        string summary = $"{_id} : {Shapes()} architectures jouées sur {Architecture.Counts.Length * 36} ; {_preset.Spec.BankOfCylinder.Length} cylindres à la fin ; {drive}";
        return summary + Environment.NewLine + Gallery(Path.ChangeExtension(png, null));
    }

    private void Script(int k, Totals totals)
    {
        if (_pipe is not null) { PipeScript(k, totals); return; }
        DriverInput i = _sim.Input;
        void At(double when, Action action)
        {
            if (k == (int)Math.Round(when * 100)) { action(); totals.Events++; }
        }
        At(.2, _sim.ToggleEngine);
        At(2.5, () => i.Throttle = true); At(2.9, () => i.Throttle = false);
        At(3.6, () => i.Throttle = true); At(4.0, () => i.Throttle = false);
        At(5.0, () => { i.Launch = true; i.Throttle = true; _sim.Shift(1); });
        At(6.5, () => { i.Launch = false; i.AutoGearbox = true; _sim.Listening.View = View.Around; });
        At(10, () => _sim.Listening.RightWall = 4); At(12, () => { _sim.Listening.RightWall = 0; _sim.Road.Slide = 6; }); At(13, () => _sim.Road.Slide = 0);
        At(14, () => i.RealClutch = false); At(15, () => i.RealClutch = true);
        At(16, () => { i.Throttle = false; i.Brake = true; _sim.Listening.View = View.Cockpit; });
        At(19.5, () => { i.Brake = false; i.Throttle = true; _sim.Listening.View = View.Flyby; });
        At(20.5, () => { _shape = (8, CylinderLayout.Vee, 90, Crank.Crossplane); Reshape(); });
        At(21.5, () => _sim.Listening.View = View.Oval);
        Road(At);
    }

    /// <summary>Voiture de référence : coups de gaz, tous les rapports, rétrogradages, puis les vues et le tunnel par leurs touches.</summary>
    private void PipeScript(int k, Totals totals)
    {
        DriverInput i = _sim.Input;
        void At(double when, Action action)
        {
            if (k == (int)Math.Round(when * 100)) { action(); totals.Events++; }
        }
        At(.2, _sim.ToggleEngine);
        At(2.5, () => i.Throttle = true); At(2.9, () => i.Throttle = false);
        At(4, () => { i.Throttle = true; i.AutoGearbox = true; _sim.Shift(1); });
        At(15, () => { i.Throttle = false; i.Brake = true; });
        At(18, () => { i.Brake = false; i.Throttle = true; });
        At(19, () => Key(Keys.C, true, false)); At(20.5, () => Key(Keys.C, true, false)); At(22, () => { Key(Keys.C, true, false); Key(Keys.T, true, false); });
        At(23, () => Key(Keys.B, true, false));
        Road(At);
    }

    /// <summary>Vibreur, glisse, roues bloquées, raclement, sols meubles, pluie et tous les chocs, par leurs touches ; compléments du moteur en fin de parcours.</summary>
    private void Road(Action<double, Action> at)
    {
        RoadEffects road = _sim.Road;
        void Hold(double from, double to, Keys key)
        {
            at(from, () => Key(key, true, false));
            at(to, () => Key(key, false, false));
        }
        Hold(8, 8.6, Keys.V); Hold(9, 9.6, Keys.X); Hold(16.5, 17, Keys.F); Hold(17.2, 17.6, Keys.U);
        at(10, () => road.Left = Ground.Grass); at(10.5, () => road.Left = Ground.Gravel); at(11, () => road.Left = Ground.Sand); at(11.5, () => road.Left = Ground.Road);
        at(13.2, () => (road.Rain, road.Wet) = (1, 1)); at(13.8, () => (road.Rain, road.Wet) = (0, 0));
        for (int i = 0; i < RoadEffects.Impacts.Length; i++)
        {
            Keys key = Keys.D1 + i;
            at(12 + .2 * i, () => Key(key, true, false));
        }
        at(14, () => Key(Keys.J, true, false));
    }

    private void Shot(string path)
    {
        using Bitmap image = new(Width, Height);
        DrawToBitmap(image, new Rectangle(Point.Empty, Size));
        image.Save(path);
    }

    private int Shapes()
    {
        int shapes = 0;
        foreach (int n in Architecture.Counts)
            foreach (CylinderLayout layout in Enum.GetValues<CylinderLayout>())
                foreach (Crank crank in Enum.GetValues<Crank>())
                    foreach (double angle in new[] { 45.0, 60, 72, 90 })
                    {
                        EngineSynthCore core = new(Architecture.Apply(_preset.Spec, n, layout, angle, crank), LoopSet.Rate, 1000, 8000);
                        double sum = 0;
                        for (int k = 0; k < 2400; k++) sum += Math.Abs(core.Step(5000, 1, false, out _));
                        if (double.IsFinite(sum) && sum > 1) shapes++;
                    }
        return shapes;
    }

    /// <summary>Fait tourner le moteur <paramref name="blocks"/> fois 10 ms, l'image avançant toutes les 20 ms.</summary>
    private void Run(int blocks)
    {
        float[] block = new float[Block];
        for (int k = 0; k < blocks; k++)
        {
            _sim.Render(block);
            if (k % 2 == 1) Refresh(.02);
        }
    }

    /// <summary>Images de la vue pour plusieurs architectures et tailles, avec la durée d'un dessin à 1400×800.</summary>
    private string Gallery(string stem)
    {
        (string Name, int Cylinders, CylinderLayout Layout, double Angle, Crank Crank, InductionKind? Air)[] cases =
        [
            ("vehicule", 0, CylinderLayout.Vee, 90, Crank.Even, null), ("l4", 4, CylinderLayout.Inline, 90, Crank.Even, InductionKind.None),
            ("v12", 12, CylinderLayout.Vee, 60, Crank.Even, InductionKind.None), ("plat6", 6, CylinderLayout.Flat, 180, Crank.Even, InductionKind.None),
            ("v6turbo120", 6, CylinderLayout.Vee, 120, Crank.Even, InductionKind.Turbo), ("v8compresseur45", 8, CylinderLayout.Vee, 45, Crank.Crossplane, InductionKind.Supercharger),
            ("mono", 1, CylinderLayout.Inline, 90, Crank.Even, InductionKind.None), ("v16", 16, CylinderLayout.Vee, 90, Crank.Even, InductionKind.Turbo)
        ];
        _shape = (0, CylinderLayout.Vee, 90, Crank.Even);
        Reshape();
        EnginePreset file = _preset;
        _sim.Input.AutoGearbox = true;
        _sim.Listening.View = View.Around;
        List<string> times = [];
        foreach (var (name, cylinders, layout, angle, crank, air) in cases)
        {
            EngineSynthSpec spec = cylinders == 0 ? file.Spec : Architecture.Apply(file.Spec, cylinders, layout, angle, crank);
            if (air is { } kind) spec.Induction = kind;
            _preset = new EnginePreset { Name = file.Name, Spec = spec, Car = file.Car, IdleRpm = file.IdleRpm, RedlineRpm = file.RedlineRpm };
            _sim.Load(_preset, _data, keepCar: true);
            _view.SetEngine(spec, _data, file.Name);
            _sim.Input.Throttle = true;
            Run(150);
            times.Add($"{name} {Images($"{stem}_{name}")}");
        }
        Turned(stem);
        Windows(stem);
        return "dessin à 1400×800, moyenne/maximum en ms (hors première image) : " + string.Join(" ; ", times);
    }

    private string Images(string stem)
    {
        using Bitmap large = new(1400, 800, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        _view.Render(large);
        double total = 0, worst = 0;
        const int Frames = 30;
        for (int k = 0; k < Frames; k++)
        {
            Run(2);
            Stopwatch watch = Stopwatch.StartNew();
            _view.Render(large);
            double ms = watch.Elapsed.TotalMilliseconds;
            (total, worst) = (total + ms, Math.Max(worst, ms));
        }
        large.Save($"{stem}_1400.png");
        using Bitmap small = new(760, 560, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        _view.Render(small);
        small.Save($"{stem}_760.png");
        return $"{total / Frames:0.0}/{worst:0.0}";
    }

    /// <summary>Le dernier moteur à plat vu de côté, de l'arrière et de dessus, pour juger l'ordre des profondeurs.</summary>
    private void Turned(string stem)
    {
        EnginePreset preset = _project.Preset(_id);
        _sim.Load(preset, _data, keepCar: true);
        _view.SetEngine(preset.Spec, _data, preset.Name);
        Run(100);
        using Bitmap image = new(1100, 700, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        foreach (var (name, yaw, pitch) in new[] { ("cote", 1.9, 0.0), ("arriere", 3.4, 0.0), ("dessus", .4, 1.1), ("dessous", 0.0, -1.3) })
        {
            _view.Recentre();
            _view.Turn(yaw, pitch);
            _view.Render(image);
            image.Save($"{stem}_tourne_{name}.png");
        }
        _view.Recentre();
    }

    /// <summary>La fenêtre entière à sa taille minimale, puis panneau masqué.</summary>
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
