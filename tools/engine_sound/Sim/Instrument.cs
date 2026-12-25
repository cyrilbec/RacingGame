using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>Ce que les instruments lisent : le véhicule chargé, son état et ce que la vue en déduit.</summary>
public sealed class ViewData
{
    public string Name = "";
    public EngineShape Shape = EngineShape.None;
    public VehicleSpecs Specs;
    public DriverInput Input = new();
    public SimulatorState State;
    public (string Key, string Name, bool On)[] Lamps = [];
    /// <summary>Vue d'écoute, latence et coupures.</summary>
    public string Status = "";
    /// <summary>Angle du vilebrequin montré (ralenti visuel) et facteur de ce ralenti.</summary>
    public double Crank, Slow = 1;
    public readonly float[] Sound = new float[8192];
    /// <summary>Un réglage est repéré, et le spectre de ce qu'il fait entendre.</summary>
    public bool Traced;
    public readonly SpectrumMeter Effect = new();
    public readonly FiringLog Log = new();

    public double[] Angles => Shape.Angles;
    public float[] Ratios => Specs.ForwardGearRatios ?? [];
    public double Redline => Specs.EngineRedlineRpm > 0 ? Specs.EngineRedlineRpm : 8500;
    /// <summary>Haut d'échelle du compte-tours et des graphes.</summary>
    public double TopRpm => Math.Ceiling((Redline + 400) / 1000) * 1000;
    public double RedZone => Redline * .93;

    /// <summary>Vitesse en km/h au régime donné, sur le rapport <paramref name="gear"/> (de 1 au dernier).</summary>
    public double Speed(int gear, double rpm) => rpm * Math.PI / 30 / (Ratios[gear - 1] * Specs.FinalDriveRatio) * Specs.WheelRadiusMeters * 3.6;

    public string Architecture()
    {
        int n = Shape.Angles.Length;
        string layout = !Shape.Banks.Contains(1) ? (n == 1 ? "monocylindre" : $"{n} cylindres en ligne")
            : Shape.BankAngleDeg >= 170 ? $"{n} cylindres à plat" : $"V{n} à {Shape.BankAngleDeg:0}°";
        string air = Shape.Pipes.Induction switch { RacingGame.Audio.PipeInduction.Turbo => "turbo", RacingGame.Audio.PipeInduction.Supercharger => "compresseur", _ => "atmosphérique" };
        return $"{layout} · {air} · {Redline:#,0} tr/min";
    }
}

/// <summary>Instrument d'une colonne : un titre, un fond gardé d'une image à l'autre et un tracé vivant.</summary>
public abstract class Instrument
{
    protected const float Head = 19;
    public RectangleF Area;
    public bool Shown;
    protected RectangleF Inner => new(Area.X, Area.Y + Head, Area.Width, Area.Height - Head);

    protected abstract string Title { get; }
    protected virtual string Note(ViewData d) => "";
    /// <summary>Hauteur sans laquelle l'instrument est masqué, puis hauteur souhaitée.</summary>
    public abstract (float Min, float Best) Height(ViewData d, float width);
    /// <summary>Quand la place manque, les plus petits rangs sont servis d'abord.</summary>
    public virtual int Rank => 0;
    /// <summary>Prend la place qui reste dans sa colonne.</summary>
    public virtual bool Grows => false;

    public void Static(Graphics g, ViewData d)
    {
        Theme.Text(g, Title, Theme.Head, Theme.Dim, Area.X, Area.Y);
        Theme.Text(g, Note(d), Theme.Tiny, Theme.Faint, Area.Right, Area.Y + 1, 1);
        g.DrawLine(Theme.Pen(Theme.Line, 1), Area.X, Area.Y + 15, Area.Right, Area.Y + 15);
        Back(g, d);
    }

    protected virtual void Back(Graphics g, ViewData d) { }
    public abstract void Live(Graphics g, ViewData d);

    /// <summary>
    /// Empile les instruments dans la colonne : ceux dont la hauteur minimale tient sont montrés, par rang, puis la place
    /// restante va à leur hauteur souhaitée et enfin à ceux qui grandissent.
    /// </summary>
    public static void Stack(IReadOnlyList<Instrument> column, RectangleF area, ViewData d)
    {
        const float Gap = 9;
        float left = area.Height + Gap;
        var sizes = new float[column.Count];
        foreach (int i in Enumerable.Range(0, column.Count).OrderBy(i => column[i].Rank))
        {
            float min = column[i].Height(d, area.Width).Min;
            column[i].Shown = area.Width > 0 && min + Gap <= left;
            if (!column[i].Shown) continue;
            sizes[i] = min;
            left -= min + Gap;
        }
        for (int i = 0; i < column.Count; i++)
        {
            if (!column[i].Shown) continue;
            float more = Math.Clamp(column[i].Height(d, area.Width).Best - sizes[i], 0, left);
            sizes[i] += more;
            left -= more;
        }
        int growing = column.Count(c => c.Shown && c.Grows);
        float y = area.Y;
        for (int i = 0; i < column.Count; i++)
        {
            if (!column[i].Shown) continue;
            float height = sizes[i] + (column[i].Grows ? Math.Min(left / growing, sizes[i]) : 0);
            column[i].Area = new RectangleF(area.X, y, area.Width, height);
            y += height + Gap;
        }
    }
}
