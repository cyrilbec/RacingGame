using System.Diagnostics;
using Godot;
using RacingGame.ForceFeedback;

namespace RacingGame.Client.Gameplay;

internal partial class ForceFeedbackGraph : Control
{
    public const double WindowSeconds = 2.5;
    private static readonly Color RawColor = new(0.43f, 0.75f, 1f);
    private static readonly Color ProcessedColor = new(0.45f, 0.94f, 0.71f);
    private static readonly Color CommandColor = new(0.79f, 0.72f, 1f);
    private static readonly Color LateralColor = new(0.98f, 0.85f, 0.35f);
    private static readonly Color VerticalColor = new(0.55f, 0.85f, 0.4f);
    private static readonly Color LongitudinalColor = new(0.95f, 0.5f, 0.75f);
    private static readonly Color ClippingColor = new(1f, 0.58f, 0.29f);
    private ForceFeedbackTelemetry[] _points = [];
    private int _count;
    private long _now;
    private long _attempt;
    private float _scale = 1f;
    private Vector2? _previousLateral, _previousVertical, _previousLongitudinal;

    public bool IsCommand { get; init; }
    /// <summary>Draws the three physical components (lateral, vertical, longitudinal) under the raw and processed torque.</summary>
    public bool ShowComponents { get; init; }
    public float CommandScale { get; set; }

    public void Present(ForceFeedbackTelemetry[] points, int count, long now, long attempt, float scale)
    {
        _points = points;
        _count = count;
        _now = now;
        _attempt = attempt;
        _scale = scale;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.023f, 0.037f, 0.055f));
        Rect2 plot = new(48, 9, MathF.Max(1, Size.X - 55), MathF.Max(1, Size.Y - 29));
        Color grid = new(0.2f, 0.28f, 0.36f);
        Color text = new(0.72f, 0.78f, 0.83f);
        float center = plot.GetCenter().Y;
        DrawLine(new(plot.Position.X, center), new(plot.End.X, center), grid, 1.4f);
        DrawLine(plot.Position, new(plot.Position.X, plot.End.Y), grid);
        DrawLine(new(plot.Position.X, plot.End.Y), plot.End, grid);
        string unit = IsCommand ? "%" : "";
        AxisText($"{_scale:+0.##}{unit}", 5, plot.Position.Y + 9, text);
        AxisText("0", 5, center + 4, text);
        AxisText($"{-_scale:0.##}{unit}", 5, plot.End.Y, text);
        AxisText("−2,5 s", plot.Position.X, Size.Y - 3, text);
        AxisText("0 s", plot.End.X - 22, Size.Y - 3, text);

        Vector2? previousFirst = null;
        Vector2? previousSecond = null;
        _previousLateral = _previousVertical = _previousLongitudinal = null;
        for (int i = 0; i < _count; i++)
        {
            ForceFeedbackTelemetry point = _points[i];
            double age = (_now - point.Timestamp) / (double)Stopwatch.Frequency;
            if (point.Attempt != _attempt || age > WindowSeconds || age < 0d) continue;
            float x = plot.End.X - (float)(age / WindowSeconds) * plot.Size.X;
            if (IsCommand)
                previousFirst = DrawValue(point.SentNormalized * 100f, previousFirst, x, plot, CommandColor);
            else
            {
                if (ShowComponents)
                {
                    _previousLateral = DrawValue(point.LateralNm, _previousLateral, x, plot, LateralColor);
                    _previousVertical = DrawValue(point.VerticalNm, _previousVertical, x, plot, VerticalColor);
                    _previousLongitudinal = DrawValue(point.LongitudinalNm, _previousLongitudinal, x, plot, LongitudinalColor);
                }
                previousFirst = DrawValue(point.RawTorqueNm, previousFirst, x, plot, RawColor);
                previousSecond = DrawValue(point.ProcessedTorqueNm, previousSecond, x, plot,
                    point.Saturated ? ClippingColor : ProcessedColor);
            }
        }
    }

    private Vector2? DrawValue(float? value, Vector2? previous, float x, Rect2 plot, Color color)
    {
        if (!value.HasValue) return null;
        float y = plot.GetCenter().Y - Math.Clamp(value.Value / _scale, -1f, 1f) * plot.Size.Y * 0.5f;
        Vector2 point = new(x, y);
        if (previous.HasValue)
            DrawLine(previous.Value, point, color, 1.35f, true);
        else
            DrawCircle(point, 1.5f, color);
        return point;
    }

    private void AxisText(string label, float x, float y, Color color) =>
        DrawString(ThemeDB.FallbackFont, new(x, y), label, fontSize: 11, modulate: color);
}
