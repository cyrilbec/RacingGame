namespace EngineSound.Sim;

/// <summary>Grand compte-tours en arc autour du moteur, avec le régime, le rapport et la vitesse sous lui.</summary>
public sealed class Dial
{
    private const float Start = 135, Sweep = 270;
    public PointF Centre;
    public float Radius;

    /// <summary>Plus grand cadran qui tient dans la zone, chiffres compris, en laissant <paramref name="side"/> aux pédales dans le coin.</summary>
    public void Fit(RectangleF area, float side)
    {
        float wide = Math.Min(area.Width / 2 - 30, (area.Width / 2 - side - 24) / .75f);
        Radius = Math.Max(60, Math.Min(wide, (area.Height - 52) / 1.86f));
        float used = 1.86f * Radius + 52;
        Centre = new PointF(area.X + area.Width / 2, area.Y + 22 + Radius + Math.Max(0, (area.Height - used) / 2));
    }

    private static float Angle(ViewData d, double rpm) => Start + Sweep * (float)Math.Clamp(rpm / d.TopRpm, 0, 1);

    private PointF At(float degrees, float radius)
    {
        var (s, c) = MathF.SinCos(degrees * MathF.PI / 180);
        return new PointF(Centre.X + c * radius, Centre.Y + s * radius);
    }

    private RectangleF Circle(float radius) => new(Centre.X - radius, Centre.Y - radius, 2 * radius, 2 * radius);

    public void Back(Graphics g, ViewData d)
    {
        float r = Radius;
        g.DrawArc(Theme.Pen(Theme.Line, 3), Circle(r), Start, Sweep);
        g.DrawArc(Theme.Pen(Theme.Grid, 1), Circle(r * .9f), Start, Sweep);
        float red = Angle(d, d.RedZone);
        g.DrawArc(Theme.Pen(Color.FromArgb(150, Theme.Red), 5), Circle(r), red, Start + Sweep - red);
        for (int rpm = 0; rpm <= d.TopRpm; rpm += 200)
        {
            bool major = rpm % 1000 == 0;
            float a = Angle(d, rpm);
            Color color = rpm >= d.RedZone ? Theme.Red : major ? Theme.Dim : Theme.Faint;
            g.DrawLine(Theme.Pen(color, major ? 2 : 1), At(a, r - (major ? 11 : 5)), At(a, r - 2));
            if (!major) continue;
            PointF p = At(a, r + 13);
            Theme.Text(g, $"{rpm / 1000}", Theme.Head, color, p.X, p.Y - 7, .5f);
        }
        Theme.Text(g, "×1000 tr/min", Theme.Tiny, Theme.Faint, Centre.X, Centre.Y - r + 13, .5f);
    }

    public void Live(Graphics g, ViewData d)
    {
        SimulatorState s = d.State;
        float r = Radius, angle = Angle(d, s.Rpm);
        bool red = s.Rpm >= d.RedZone;
        Color color = red ? Theme.Red : Theme.Live;
        if (s.Rpm > 1)
        {
            g.DrawArc(Theme.Pen(Color.FromArgb(48, color), 13), Circle(r), Start, angle - Start);
            g.DrawArc(Theme.Pen(color, 4), Circle(r), Start, angle - Start);
        }
        g.DrawLine(Theme.Pen(Color.FromArgb(70, Theme.Warm), 9), At(angle, r * .87f), At(angle, r * 1.05f));
        g.DrawLine(Theme.Pen(Theme.Warm, 3), At(angle, r * .87f), At(angle, r * 1.05f));
        ShiftLights(g, d);
        Figures(g, d, color);
    }

    private void ShiftLights(Graphics g, ViewData d)
    {
        const int Count = 12;
        float step = Radius * .055f, y = Centre.Y + Radius * .55f;
        double share = (d.State.Rpm - d.Redline * .6) / (d.Redline * .37);
        for (int i = 0; i < Count; i++)
        {
            bool on = d.State.Running && share * Count > i;
            Color color = i < 6 ? Theme.Live : i < 9 ? Theme.Warm : Theme.Red;
            g.FillRectangle(Theme.Brush(on ? color : Theme.Grid), Centre.X + (i - Count / 2f) * step + 1, y, step - 3, Math.Max(3, Radius * .022f));
        }
    }

    private void Figures(Graphics g, ViewData d, Color color)
    {
        SimulatorState s = d.State;
        float r = Radius, y = Centre.Y + r * .59f;
        Theme.Text(g, $"{s.Rpm:0}", Theme.Digits(r * .205f), s.Rpm >= d.RedZone ? color : Theme.Ink, Centre.X, y, .5f);
        float under = y + Math.Max(r * .27f, r * .22f + 5);
        Theme.Text(g, "tr/min", Theme.Small, Theme.Dim, Centre.X, under, .5f);
        Theme.Text(g, s.Gear == 0 ? "N" : $"{s.Gear}", Theme.Digits(r * .28f), s.Gear == 0 ? Theme.Dim : Theme.Ink, Centre.X - r * .52f, y - r * .01f, .5f);
        Theme.Text(g, "rapport", Theme.Small, Theme.Dim, Centre.X - r * .52f, under + r * .04f, .5f);
        Theme.Text(g, $"{s.Speed * 3.6:0}", Theme.Digits(r * .17f), Theme.Ink, Centre.X + r * .52f, y + r * .08f, .5f);
        Theme.Text(g, "km/h", Theme.Small, Theme.Dim, Centre.X + r * .52f, under + r * .04f, .5f);
        string hint = !s.Running ? "Entrée pour relancer" : s.Cut ? "COUPURE" : d.Slow > 1.5 ? $"image ralentie ×{d.Slow:0}" : "";
        Theme.Text(g, hint, Theme.Small, s.Cut && s.Running ? Theme.Warm : Theme.Faint, Centre.X, under + Math.Max(14, r * .11f), .5f);
    }
}
