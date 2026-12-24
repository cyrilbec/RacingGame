using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Valeurs instantanées ; sur deux colonnes quand la hauteur manque.</summary>
public sealed class StatePanel : Instrument
{
    private const float Line = 14;
    protected override string Title => "État";
    public override int Rank => 1;

    private static List<(string Name, string Value, Color Color)> Rows(ViewData d)
    {
        SimulatorState s = d.State;
        List<(string, string, Color)> rows =
        [
            ("gaz", $"{s.Throttle * 100:0} %", Theme.Ink), ("frein", $"{s.Brake * 100:0} %", Theme.Ink),
            Clutch(d), ("charge", $"{s.Load * 100:0} %", Theme.Ink),
            ("turbo", d.Spec.Induction == InductionKind.None ? "—" : $"{s.Boost:0.00} bar", Theme.Ink),
            ("coupure", s.Cut && s.Running ? "oui" : "non", s.Cut && s.Running ? Theme.Warm : Theme.Ink),
            ("patinage", s.Traction ? "retenu" : "non", s.Traction ? Theme.Warm : Theme.Ink),
            ("clapet", $"{s.Valve * 100:0} %", Theme.Ink),
            ("moteur", s.Running ? "tourne" : "arrêté", s.Running ? Theme.Live : Theme.Dim),
            ("crête", $"{s.Peak:0.00}", s.Peak > .95 ? Theme.Red : Theme.Ink),
            ("détonations", $"{s.Pops}", Theme.Ink), ("vue", d.Slow > 1.5 ? $"1/{d.Slow:0}" : "1/1", Theme.Dim)
        ];
        return rows;
    }

    /// <summary>Embrayage simulé, rapport engagé : ouvert, collé, ou écart de vitesse au disque ; sinon la pédale.</summary>
    private static (string, string, Color) Clutch(ViewData d)
    {
        SimulatorState s = d.State;
        if (!d.Input.RealClutch || s.Gear == 0) return ("embrayage", $"{s.Clutch * 100:0} %", Theme.Ink);
        if (s.ClutchStuck) return ("embrayage", "collé", Theme.Ink);
        return s.Clutch > .97 ? ("embrayage", "ouvert", Theme.Blue) : ("embrayage", $"glisse {Math.Abs(s.ClutchSlip):0}", Theme.Warm);
    }

    public override (float Min, float Best) Height(ViewData d, float width) => (Head + 6 * Line, Head + 12 * Line);

    public override void Live(Graphics g, ViewData d)
    {
        var rows = Rows(d);
        int columns = Inner.Height >= rows.Count * Line - 1 ? 1 : 2, per = rows.Count / columns;
        float width = Area.Width / columns;
        for (int i = 0; i < rows.Count; i++)
        {
            float x = Area.X + i / per * (width + 4), y = Inner.Y + i % per * Line;
            Theme.Text(g, columns == 1 ? rows[i].Name : rows[i].Name switch { "détonations" => "déton.", "embrayage" => "embr.", var name => name }, Theme.Small, Theme.Dim, x, y);
            Theme.Text(g, rows[i].Value, Theme.Mono, rows[i].Color, x + (columns == 2 ? width - 6 : Math.Min(width, 180)), y + 1, 1);
        }
    }
}

/// <summary>Fiche du moteur et de la voiture.</summary>
public sealed class ModelPanel : Instrument
{
    private const float Line = 14;
    protected override string Title => "Moteur et voiture";

    public override (float Min, float Best) Height(ViewData d, float width) => (Head + 5 * Line, Head + 5 * Line);

    public override void Live(Graphics g, ViewData d)
    {
        if (d.Data is not { } car) return;
        EngineSynthSpec s = d.Spec;
        (string, string)[] rows =
        [
            ("régimes", $"{car.IdleRpm:0} à {car.RedlineRpm:0} tr/min"),
            ("couple", $"{car.PeakTorqueNm * car.TorqueScale:0} Nm · {car.Inertia:0.00} kg·m²"),
            ("tuyaux", $"{s.HeaderMeters:0.0#} + {s.CollectorMeters:0.0#} + {s.TailpipeMeters:0.0#} m"),
            ("boîte", $"{car.Ratios.Length} rapports · pont {car.FinalDrive:0.00}"),
            ("masse", $"{car.MassKg:0} kg")
        ];
        for (int i = 0; i < rows.Length; i++)
        {
            Theme.Text(g, rows[i].Item1, Theme.Small, Theme.Dim, Area.X, Inner.Y + i * Line);
            Theme.Text(g, rows[i].Item2, Theme.Mono, Theme.Ink, Area.Right, Inner.Y + i * Line + 1, 1);
        }
    }
}

/// <summary>Barres de l'embrayage, du frein, des gaz et de la pression ; les gaz se dosent en glissant la souris.</summary>
public static class Pedals
{
    public const float Step = 24, Bar = 14;

    public static float Width(ViewData d) => d.Spec.Induction == InductionKind.None ? 3 * Step : 4 * Step;

    /// <summary>Jauge « gaz » dans la zone des pédales.</summary>
    public static RectangleF Throttle(RectangleF area) => new(area.X + 2 * Step + 5, area.Y, Bar, area.Height - 15);

    public static void Draw(Graphics g, RectangleF area, ViewData d)
    {
        SimulatorState s = d.State;
        double full = Math.Max(.05, d.Spec.BoostBar);
        (string, double, Color)[] bars = [("emb.", s.Clutch, Theme.Blue), ("frein", s.Brake, Theme.Red), ("gaz", s.Throttle, Theme.Live), ("bar", s.Boost / full, Theme.Warm)];
        int count = (int)(Width(d) / Step);
        for (int i = 0; i < count; i++)
        {
            RectangleF bar = new(area.X + i * Step + 5, area.Y, Bar, area.Height - 15);
            g.FillRectangle(Theme.Brush(Theme.Grid), bar);
            float filled = bar.Height * (float)Math.Clamp(bars[i].Item2, 0, 1);
            g.FillRectangle(Theme.Brush(bars[i].Item3), bar.X, bar.Bottom - filled, bar.Width, filled);
            g.DrawRectangle(Theme.Pen(i == 2 ? Theme.Faint : Theme.Line, 1), bar.X, bar.Y, bar.Width, bar.Height);
            Theme.Text(g, bars[i].Item1, Theme.Tiny, i == 2 ? Theme.Ink : Theme.Dim, bar.X + Bar / 2, bar.Bottom + 2, .5f);
        }
    }
}
