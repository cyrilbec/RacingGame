using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// La vue du simulateur : moteur en volume au milieu d'un compte-tours en arc, instruments autour. Elle se met en page selon
/// la place, masque les instruments secondaires quand elle manque, et se peint dans une image en unités logiques.
/// </summary>
public sealed class EngineView : Control
{
    private const double DefaultYaw = -.42, DefaultPitch = .36;
    private const float Margin12 = 12;

    private const double RollDegrees = 3;
    private readonly Random _shiver = new(2);
    private readonly EngineModel _model = new();
    private readonly Canvas3D _canvas = new() { Yaw = DefaultYaw, Pitch = DefaultPitch };
    private readonly Dial _dial = new();
    private readonly WaveStrip _wave = new();
    private readonly Instrument[] _left = [new FiringTimeline(), new FiringOrderPanel(), new CrankPanel(), new StatePanel()];
    private readonly Instrument[] _right = [new SpectrumPanel(), new RatioGraph(), new ModelPanel()];
    private Bitmap? _frame, _layer;
    private object? _layerKey;
    private RectangleF _centre, _pedals, _waveArea, _lamps, _help;
    private (PointF Offset, double Scale)? _fit;
    private PointF _from;
    private bool _rotating, _dosing, _compact;

    public ViewData Data { get; } = new();
    /// <summary>Affiche toutes les touches par-dessus la vue.</summary>
    public bool ShowKeys;

    public EngineView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        BackColor = Theme.Back;
    }

    private float Scaling => DeviceDpi / 96f;

    public void SetEngine(EngineSynthSpec spec, DrivetrainData data, string name)
    {
        _model.Load(spec, data.RedlineRpm);
        (Data.Spec, Data.Data, Data.Name, Data.Angles) = (spec, data, name, _model.FiringAngles);
        Data.Log.Clear();
        _fit = null;
        Invalidate();
    }

    public void SetRedline(double value) => _model.SetRedline(value);

    /// <summary>Avance l'animation et la chronologie de <paramref name="seconds"/> secondes.</summary>
    public void Advance(SimulatorState state, double seconds)
    {
        Data.State = state;
        _model.Advance(state, seconds);
        (Data.Crank, Data.Slow) = (_model.CrankDegrees, _model.Slow);
        Data.Log.Advance(state, Data.Angles, seconds);
        Invalidate();
    }

    private void Arrange(Graphics g, SizeF size)
    {
        float width = size.Width, height = size.Height, inner = width - 2 * Margin12;
        _compact = width < 1000 || height < 660;
        float title = Chrome.TitleWidth(g, Data), beside = width - Margin12 - (Margin12 + title + 24);
        _lamps = beside >= 330 ? new RectangleF(Margin12 + title + 24, 10, beside, 0) : new RectangleF(Margin12, 56, inner, 0);
        float top = Math.Max(54, _lamps.Y + Chrome.LampsHeight(g, Data, _lamps.Width, _compact)) + 6;

        float help = Chrome.HelpHeight(g, inner, _compact);
        _help = new RectangleF(Margin12, height - help - 8, inner, help);
        float wave = height >= 700 ? 72 : height >= 540 ? 48 : 0;
        _waveArea = new RectangleF(Margin12, _help.Y - wave - 8, inner, wave);

        float body = _waveArea.Y - 6 - top;
        var (left, right) = Columns(inner, body);
        float from = Margin12 + (left > 0 ? left + 8 : 0), to = width - Margin12 - (right > 0 ? right + 8 : 0);
        _centre = new RectangleF(from, top, Math.Max(100, to - from), Math.Max(100, body));
        _dial.Fit(_centre, Pedals.Width(Data));
        float pedals = Math.Clamp(_dial.Radius * .45f, 60, 120);
        _pedals = new RectangleF(_centre.Right - Pedals.Width(Data), _centre.Bottom - pedals, Pedals.Width(Data), pedals);
        Instrument.Stack(_left, new RectangleF(Margin12, top, left, body), Data);
        Instrument.Stack(_right, new RectangleF(width - Margin12 - right, top, right, body), Data);
    }

    /// <summary>Les colonnes prennent la largeur que le cadran, limité par la hauteur, laisse libre.</summary>
    private static (float Left, float Right) Columns(float width, float height)
    {
        float wanted = Math.Max(380, 2 * (height - 52) / 1.86f + 130), spare = width - wanted;
        if (spare >= 356) return (Math.Min(264, spare / 2 - 8), Math.Min(264, spare / 2 - 8));
        return spare >= 156 ? (Math.Min(230, spare - 8), 0) : (0, 0);
    }

    /// <summary>Échelle qui fait tenir le moteur, vu sous l'angle d'origine, dans le cadran sans couvrir les chiffres.</summary>
    private (PointF Offset, double Scale) Fit()
    {
        var (yaw, pitch, zoom) = (_canvas.Yaw, _canvas.Pitch, _canvas.Zoom);
        (_canvas.Yaw, _canvas.Pitch, _canvas.Zoom, _canvas.Bounds) = (DefaultYaw, DefaultPitch, 1, []);
        _canvas.Begin(PointF.Empty, 1);
        _model.Draw(_canvas, Theme.Head);
        List<PointF> points = _canvas.Bounds!;
        (_canvas.Yaw, _canvas.Pitch, _canvas.Zoom, _canvas.Bounds) = (yaw, pitch, zoom, null);
        if (points.Count == 0) return (PointF.Empty, 1);
        float left = points.Min(p => p.X), right = points.Max(p => p.X), top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
        PointF middle = new((left + right) / 2, (top + bottom) / 2);
        double radial = points.Max(p => Math.Sqrt((p.X - middle.X) * (p.X - middle.X) + (p.Y - middle.Y) * (p.Y - middle.Y)));
        double r = _dial.Radius, scale = Math.Min(Math.Min(1.8 * r / Math.Max(1e-6, right - left), 1.32 * r / Math.Max(1e-6, bottom - top)), .96 * r / Math.Max(1e-6, radial));
        return (middle, scale);
    }

    private void Engine(Graphics g)
    {
        if (Data.Angles.Length == 0) return;
        var (offset, scale) = _fit ??= Fit();
        double k = scale * _canvas.Zoom;
        PointF at = new(_dial.Centre.X - (float)(offset.X * k), _dial.Centre.Y - _dial.Radius * .12f - (float)(offset.Y * k));
        _canvas.Begin(at, scale);
        _model.Draw(_canvas, Theme.Head);
        GraphicsState state = g.Save();
        g.SetClip(_centre);
        // Le moteur bascule sur ses supports avec le couple et vibre avec les explosions ; allumage coupé, il tressaute.
        SimulatorState s = Data.State;
        double shiver = s.Running ? s.Rpm / Math.Max(1, Data.Redline) * (.4 + s.Load) * 1.3 + (s.Cut ? 3 : 0) : 0;
        float x = _dial.Centre.X, y = _dial.Centre.Y;
        g.TranslateTransform(x + (float)((_shiver.NextDouble() - .5) * shiver), y + (float)((_shiver.NextDouble() - .5) * shiver));
        g.RotateTransform((float)(Math.Clamp(s.Torque, -1.5, 2) * RollDegrees));
        g.TranslateTransform(-x, -y);
        _canvas.Paint(g);
        g.Restore(state);
    }

    private IEnumerable<Instrument> Shown => _left.Concat(_right).Where(i => i.Shown);

    /// <summary>Fond fixe : refait quand la taille, le moteur ou la voiture changent.</summary>
    private void Layer(Size device)
    {
        var car = Data.Data;
        object key = (device, Data.Name, Data.Spec, Data.Angles, Data.Spec.Induction, Data.Redline, car?.FinalDrive, car?.Ratios.Length);
        if (_layer is not null && key.Equals(_layerKey)) return;
        _layerKey = key;
        _fit = null;
        if (_layer?.Size != device)
        {
            _layer?.Dispose();
            _layer = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb);
        }
        using Graphics g = Graphics.FromImage(_layer);
        g.Clear(Theme.Back);
        g.ScaleTransform(Scaling, Scaling);
        Theme.Prepare(g);
        SizeF size = new(device.Width / Scaling, device.Height / Scaling);
        Arrange(g, size);
        for (float y = 20; y < size.Height; y += 56)
            for (float x = 20; x < size.Width; x += 56)
                g.FillRectangle(Theme.Brush(Theme.Grid), x, y, 2, 2);
        Chrome.Title(g, Data, Margin12, 8);
        Chrome.Keys(g, _help, _compact);
        if (_waveArea.Height > 0) WaveStrip.Back(g, _waveArea);
        _dial.Back(g, Data);
        foreach (Instrument instrument in Shown) instrument.Static(g, Data);
    }

    private void DrawScene(Graphics g, Size device)
    {
        Layer(device);
        g.ResetTransform();
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImageUnscaled(_layer!, 0, 0);
        g.CompositingMode = CompositingMode.SourceOver;
        g.ScaleTransform(Scaling, Scaling);
        Theme.Prepare(g);
        Engine(g);
        _dial.Live(g, Data);
        Pedals.Draw(g, _pedals, Data);
        foreach (Instrument instrument in Shown) instrument.Live(g, Data);
        if (_waveArea.Height > 0) _wave.Live(g, _waveArea, Data);
        Chrome.Lamps(g, Data, _lamps, _compact);
        if (ShowKeys) Chrome.Overlay(g, new SizeF(device.Width / Scaling, device.Height / Scaling));
    }

    /// <summary>Peint la vue à la taille demandée dans <paramref name="target"/> : sert au contrôle et à la mesure.</summary>
    public void Render(Bitmap target)
    {
        using Graphics g = Graphics.FromImage(target);
        DrawScene(g, target.Size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Size size = ClientSize;
        if (size.Width < 200 || size.Height < 200)
        {
            e.Graphics.Clear(Theme.Back);
            return;
        }
        if (_frame?.Size != size)
        {
            _frame?.Dispose();
            _frame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        }
        Render(_frame);
        e.Graphics.DrawImageUnscaled(_frame, 0, 0);
    }

    private PointF Logical(Point p) => new(p.X / Scaling, p.Y / Scaling);

    private void Dose(float y)
    {
        RectangleF bar = Pedals.Throttle(_pedals);
        Data.Input.Pedal = Math.Clamp((bar.Bottom - y) / bar.Height, 0, 1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        PointF p = Logical(e.Location);
        RectangleF grab = Pedals.Throttle(_pedals);
        grab.Inflate(6, 4);
        if (grab.Contains(p)) { _dosing = true; Dose(p.Y); }
        else if (_centre.Contains(p)) (_rotating, _from) = (true, p);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        PointF p = Logical(e.Location);
        if (_dosing) Dose(p.Y);
        if (!_rotating) return;
        Turn((p.X - _from.X) * .009, (p.Y - _from.Y) * .007);
        _from = p;
    }

    /// <summary>Tourne le moteur montré, en radians.</summary>
    public void Turn(double yaw, double pitch)
    {
        _canvas.Yaw += yaw;
        _canvas.Pitch = Math.Clamp(_canvas.Pitch + pitch, -1.2, 1.45);
        Invalidate();
    }

    /// <summary>Revient à la vue d'origine.</summary>
    public void Recentre()
    {
        (_canvas.Yaw, _canvas.Pitch, _canvas.Zoom) = (DefaultYaw, DefaultPitch, 1);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dosing) Data.Input.Pedal = 0;
        _dosing = _rotating = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_centre.Contains(Logical(e.Location))) return;
        _canvas.Zoom = Math.Clamp(_canvas.Zoom * Math.Pow(1.12, e.Delta / 120.0), .5, 2.8);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_centre.Contains(Logical(e.Location))) Recentre();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frame?.Dispose();
            _layer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
