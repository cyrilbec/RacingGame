using EngineSound.Sim;

namespace CarWorkshop.Ui;

/// <summary>Mesures normalisées de A et de B, refaites après chaque changement. Survoler une ligne dit ce qu'elle veut dire au volant.</summary>
public sealed class BenchPanel(Session session) : Painted
{
    private const float Row = 18;
    private readonly List<(RectangleF Area, string Hint)> _rows = [];
    private readonly ToolTip _tip = new() { InitialDelay = 200, ReshowDelay = 50 };
    private string _hint = "";
    private bool _drawing;

    public Result[] A = [], B = [];
    public bool Busy;

    protected override float Compose(Graphics g)
    {
        _rows.Clear();
        float y = 8;
        y += Write(g, Busy ? "Mesures en cours…" : "Mesures : même essai, volant commandé par script, hors piste", Strong, Theme.Ink, Margin0, y, Wide - 20) + 8;
        if (session.Blind || A.Length == 0 || B.Length != A.Length) return y + (session.Blind ? Write(g, "Cachées pendant l'essai à l'aveugle.", Plain, Theme.Dim, Margin0, y, Wide - 20) + 8 : 0);
        // Deux colonnes d'essais, remplies l'une après l'autre.
        float column = (Wide - 30) / 2, top = y, lowest = y;
        int half = (A.Sum(r => r.Metrics.Length + 2) + 1) / 2, used = 0;
        float x = Margin0;
        for (int t = 0; t < A.Length; t++)
        {
            if (used > 0 && x == Margin0 && used + A[t].Metrics.Length / 2 > half) (x, y) = (x + column + 10, top);
            Put(g, A[t].Name, Plain, Theme.Blue, x, y, 0);
            Put(g, "A", Theme.Small, Theme.Warm, x + column * .56f, y + 2, 1);
            Put(g, "B", Theme.Small, Theme.Live, x + column * .68f, y + 2, 1);
            _rows.Add((new(x, y, column, Row), Bench.All.First(b => b.Key == A[t].Trial).What));
            y += Row;
            for (int m = 0; m < A[t].Metrics.Length; m++)
            {
                Metric a = A[t].Metrics[m], b = B[t].Metrics[m];
                string gap = Report.Gap(a.Value, b.Value, a.Decimals);
                Put(g, a.Name, Theme.Small, gap.Length > 0 ? Theme.Ink : Theme.Dim, x + 6, y, 0);
                Put(g, Report.Show(a.Value, a.Decimals), Theme.Small, Theme.Dim, x + column * .56f, y, 1);
                Put(g, Report.Show(b.Value, b.Decimals), Theme.Small, gap.Length > 0 ? Theme.Live : Theme.Dim, x + column * .68f, y, 1);
                Put(g, a.Unit, Theme.Small, Theme.Faint, x + column * .69f, y, 0);
                Put(g, gap, Theme.Small, Theme.Ink, x + column, y, 1);
                _rows.Add((new(x, y, column, Row), a.Hint));
                y += Row;
            }
            y += 8;
            used += A[t].Metrics.Length + 2;
            lowest = Math.Max(lowest, y);
        }
        return lowest + 8;
    }

    private void Put(Graphics g, string text, Font font, Color color, float x, float y, float align)
    {
        if (_drawing) Theme.Text(g, text, font, color, x, y, align);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        _drawing = true;
        try { base.OnPaint(e); }
        finally { _drawing = false; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string hint = _rows.Find(r => r.Area.Contains(Logical(e.Location))).Hint ?? "";
        if (hint == _hint) return;
        _hint = hint;
        _tip.SetToolTip(this, hint);
    }
}
