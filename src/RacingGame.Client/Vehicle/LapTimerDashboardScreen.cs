using Godot;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// The stand-alone stage timer unit (Racelogic style box on the dash): the live stage time in large digits, the
/// split to the best run below it, all in white; the state is shown by the LED_RACELOGIC light.
/// Selected by <c>lapTimerDisplay.layout: "lapTimer"</c>. Everything is drawn in the unit's italic seven-segment LCD
/// digits (polygons, no font file), with the unlit segments faintly visible like on the real display.
/// </summary>
internal sealed partial class LapTimerDashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    : DashboardScreen(pages, firstPage, limits)
{
    private const float Slant = 0.12f;          // italic: horizontal shift per unit of height
    private const float CellWidth = 0.5f;       // segment cell width, × digit height
    private const float Advance = 0.64f;        // digit pitch, × digit height
    private const float NarrowAdvance = 0.26f;  // ':' and '.' pitch, × digit height
    private const float Thickness = 0.11f;      // segment thickness, × digit height
    private const float GhostAlpha = 0.08f;     // unlit segments

    protected override void DrawLayout(Rect2 bounds)
    {
        var stage = _data.Stage;
        double shown = stage.IsRunning || stage.IsFinished ? stage.ElapsedSeconds : 0d;
        float width = bounds.Size.X, height = bounds.Size.Y;
        SegmentText(FormatTime(shown), width / 2f, height * 0.07f, height * 0.56f, width * 0.94f, White);
        if (stage.DeltaSeconds is { } delta)
            SegmentText($"{delta:+0.00;-0.00;0.00}", width / 2f, height * 0.71f, height * 0.22f, width * 0.94f, White);
        else if (!stage.IsRunning)
            SegmentText(stage.IsFinished ? "FIn" : "PrEt", width / 2f, height * 0.71f, height * 0.22f, width * 0.94f, White);
    }

    /// <summary>Draws centred seven-segment text whose digits are <paramref name="height"/> tall, shrunk to fit <paramref name="maxWidth"/>.</summary>
    private void SegmentText(string text, float centerX, float top, float height, float maxWidth, Color color)
    {
        float measured = 0f;
        foreach (char c in text) measured += IsNarrow(c) ? NarrowAdvance : Advance;
        measured = (measured - (Advance - CellWidth)) * height + height * Slant;
        if (measured > maxWidth)
        {
            top += height * (1f - maxWidth / measured) / 2f;
            height *= maxWidth / measured;
            measured = maxWidth;
        }
        float x = centerX - measured / 2f;
        Color ghost = new(color, GhostAlpha);
        foreach (char c in text)
        {
            if (IsNarrow(c))
            {
                float dot = height * Thickness, dotX = x + (height * NarrowAdvance - dot) / 2f - height * 0.04f;
                if (c == ':')
                {
                    Dot(dotX, top, height, height * 0.3f, dot, color);
                    Dot(dotX, top, height, height * 0.7f, dot, color);
                }
                else Dot(dotX, top, height, height - dot / 2f, dot, color);
                x += height * NarrowAdvance;
                continue;
            }
            int mask = Mask(c);
            for (int segment = 0; segment < 7; segment++)
                DrawColoredPolygon(Segment(segment, x, top, height), (mask & (1 << segment)) != 0 ? color : ghost);
            if (c == '+')
                DrawColoredPolygon(SegmentBar(x, top, height, height * CellWidth / 2f, height * 0.22f, height * 0.78f,
                    vertical: true), color);
            x += height * Advance;
        }
    }

    private static bool IsNarrow(char c) => c is ':' or '.';

    // Segment bits: a (top) = 1, b (top right) = 2, c (bottom right) = 4, d (bottom) = 8, e (bottom left) = 16,
    // f (top left) = 32, g (middle) = 64.
    private static int Mask(char c) => c switch
    {
        '0' => 63, '1' => 6, '2' => 91, '3' => 79, '4' => 102, '5' => 109, '6' => 125, '7' => 7, '8' => 127, '9' => 111,
        '-' or '+' => 64, 'P' => 115, 'r' => 80, 'E' => 121, 't' => 120, 'F' => 113, 'I' => 6, 'n' => 84,
        _ => 0
    };

    private static Vector2[] Segment(int segment, float x, float top, float height)
    {
        float w = height * CellWidth, t = height * Thickness, gap = t * 0.15f, mid = height / 2f;
        return segment switch
        {
            0 => SegmentBar(x, top, height, t / 2f, t / 2f + gap, w - t / 2f - gap, vertical: false),
            1 => SegmentBar(x, top, height, w - t / 2f, t / 2f + gap, mid - gap, vertical: true),
            2 => SegmentBar(x, top, height, w - t / 2f, mid + gap, height - t / 2f - gap, vertical: true),
            3 => SegmentBar(x, top, height, height - t / 2f, t / 2f + gap, w - t / 2f - gap, vertical: false),
            4 => SegmentBar(x, top, height, t / 2f, mid + gap, height - t / 2f - gap, vertical: true),
            5 => SegmentBar(x, top, height, t / 2f, t / 2f + gap, mid - gap, vertical: true),
            _ => SegmentBar(x, top, height, mid, t / 2f + gap, w - t / 2f - gap, vertical: false),
        };
    }

    /// <summary>Hexagonal segment centred on <paramref name="axis"/> (a row for a horizontal bar, a column for a vertical one),
    /// spanning <paramref name="from"/>–<paramref name="to"/> in cell coordinates, sheared for the italic slant.</summary>
    private static Vector2[] SegmentBar(float x, float top, float height, float axis, float from, float to, bool vertical)
    {
        float h = height * Thickness / 2f;
        Span<Vector2> local = vertical
            ? [new(axis, from), new(axis + h, from + h), new(axis + h, to - h), new(axis, to), new(axis - h, to - h), new(axis - h, from + h)]
            : [new(from, axis), new(from + h, axis - h), new(to - h, axis - h), new(to, axis), new(to - h, axis + h), new(from + h, axis + h)];
        var points = new Vector2[6];
        for (int i = 0; i < 6; i++) points[i] = Sheared(x, top, height, local[i]);
        return points;
    }

    private void Dot(float x, float top, float height, float centerY, float size, Color color)
    {
        Vector2[] square =
        [
            Sheared(x, top, height, new(0f, centerY - size / 2f)), Sheared(x, top, height, new(size, centerY - size / 2f)),
            Sheared(x, top, height, new(size, centerY + size / 2f)), Sheared(x, top, height, new(0f, centerY + size / 2f))
        ];
        DrawColoredPolygon(square, color);
    }

    private static Vector2 Sheared(float x, float top, float height, Vector2 local) =>
        new(x + local.X + (height - local.Y) * Slant, top + local.Y);
}
