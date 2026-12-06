using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// The "gt3" layout (used by the Porsche 911 GT3 R (992), after the iRacing user manual, Dash Pages): left columns of engine,
/// fuel and aid values, speed, gear and tyre box in the centre, lap and brake-bias columns on the right. Pages Race 1,
/// Race 2 (fuel instead of engine) and Qual (last lap time and live split); overlays for the pit limiter, a changed
/// value and low fuel. Selected by <c>dashboardDisplay.layout: "gt3"</c>.
/// </summary>
/// <remarks>
/// Values the simulation does not model (oil, water and fuel pressure, air conditioning, FC1) show a dash or a fixed
/// zero, like the manual's "inoperable" entries. The stage is point to point, so LAP is always 1 and LAPTIME is the
/// previous run of the session.
/// </remarks>
internal sealed partial class Gt3DashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    : DashboardScreen(pages, firstPage, limits)
{
    private static readonly Color Label = new(0.62f, 0.67f, 0.74f);
    private static readonly Color Slot = new(0.08f, 0.1f, 0.13f);
    private static readonly Color PitGreen = new(0.02f, 0.38f, 0.12f);
    private static readonly Color PitRed = new(0.5f, 0.02f, 0.02f);
    private static readonly Color Notice = new(0.08f, 0.32f, 0.85f);

    private const float Margin = 10f;
    private const float LeftWidth = 250f;
    private const float RightWidth = 250f;
    private const float RowHeight = 34f;
    private const double BiasBarSeconds = 3d;

    private string _lastBias = "";
    private double _biasBarUntil;

    protected override void OnPresented()
    {
        // The bias bar shows for a few seconds after the value changes.
        string bias = SlotText(DashSlot.BrakeBias);
        if (SlotPresent(DashSlot.BrakeBias))
        {
            if (_lastBias.Length > 0 && bias != _lastBias) _biasBarUntil = _clock + BiasBarSeconds;
            _lastBias = bias;
        }
    }

    protected override void DrawLayout(Rect2 bounds)
    {
        if (SlotOf(DashSlot.Pit).Present != 0)
        {
            DrawPitOverlay(bounds);
            return;
        }
        string page = CurrentPage;
        DrawLeft(page, new Rect2(Margin, Margin, LeftWidth, bounds.Size.Y - 2 * Margin));
        DrawCenter(new Rect2(Margin * 2 + LeftWidth, Margin, bounds.Size.X - LeftWidth - RightWidth - Margin * 4, bounds.Size.Y - 2 * Margin));
        Rect2 right = new(bounds.Size.X - RightWidth - Margin, Margin, RightWidth, bounds.Size.Y - 2 * Margin);
        DrawRight(page, right);
        if (Active(DashboardSignalId.LowFuel)) DrawLowFuel(right);
    }

    // ---------------------------------------------------------------- columns

    private void DrawLeft(string page, Rect2 area)
    {
        string[] labels = ["MAP", "AC", "THR", "FC1", "", "", "", "", "TC-LA", "TC-LO", "ABS"];
        string[] values =
        [
            SlotText(DashSlot.EngineMap), "0", SlotText(DashSlot.Throttle), "0", "", "", "", "",
            SlotText(DashSlot.TractionControl), SlotText(DashSlot.TractionControl), SlotText(DashSlot.Abs)
        ];
        Color[] colors = new Color[11];
        Array.Fill(colors, White);
        switch (page)
        {
            case DashboardPageId.Race2:
                (labels[4], labels[5], labels[6], labels[7]) = ("FUEL USED", "FUEL P. LAP", "FUEL PRESS", "FUEL LEVEL");
                (values[4], values[5], values[6], values[7]) = (SlotText(DashSlot.FuelUsed), SlotText(DashSlot.FuelPerLap), "—", SlotText(DashSlot.FuelLiters));
                if (Active(DashboardSignalId.LowFuel)) colors[7] = Red;
                break;
            case DashboardPageId.Qual:
                break;
            default:
                (labels[4], labels[5], labels[6], labels[7]) = ("OIL TEMP", "OIL PRESS", "WATER TEMP", "WATER PRESS");
                (values[4], values[5], values[6], values[7]) = (SlotText(DashSlot.OilTemperature), "—", SlotText(DashSlot.WaterTemperature), "—");
                bool alarm = Active(DashboardSignalId.EngineAlarm);
                if (alarm && Blink(3)) colors[4] = colors[6] = Red;
                break;
        }
        for (int row = 0; row < labels.Length; row++)
        {
            if (page == DashboardPageId.Qual && row is >= 4 and <= 7) continue;
            Row(labels[row], values[row], area.Position.X, area.Position.Y + row * (RowHeight + 0.2f), area.Size.X, RowHeight - 3f, colors[row]);
        }
        if (page == DashboardPageId.Qual)
        {
            float y = area.Position.Y + 4 * (RowHeight + 0.2f);
            DrawRect(new Rect2(area.Position.X, y, area.Size.X, 4 * RowHeight - 3f), Slot);
            Text("LAPTIME", area.Position.X + 10, y + 28, 18, Label);
            Text(SlotText(DashSlot.LapTime), area.Position.X + area.Size.X / 2f, y + 96, 36, White,
                HorizontalAlignment.Center, area.Size.X);
        }
    }

    private void DrawCenter(Rect2 area)
    {
        float cx = area.Position.X + area.Size.X / 2f;
        Text(SlotText(DashSlot.Speed), cx - 20, 100, 96, White, HorizontalAlignment.Center, area.Size.X);
        Text("km/h", cx + 92, 100, 22, Label);
        Color gearColor = SlotOf(DashSlot.Limiter).Present != 0 && Blink(8) ? Red : White;
        Text(SlotText(DashSlot.Gear), cx, 268, 205, gearColor, HorizontalAlignment.Center, area.Size.X);
        DrawTyreBox(new Rect2(area.Position.X + 40, area.End.Y - 100, area.Size.X - 80, 100));
    }

    private void DrawRight(string page, Rect2 area)
    {
        float x = area.Position.X, w = area.Size.X, y = area.Position.Y;
        if (page == DashboardPageId.Qual)
        {
            DrawSplit(new Rect2(x, y, w, 160));
            Row("LAP", "1", x, y + 168, w, 50, White, 30);
        }
        else
        {
            Row("LAP", "1", x, y, w, 50, White, 30);
            Row("LAPTIME", SlotText(DashSlot.LapTime), x, y + 54, w, 50, White, 30);
            Row("TIME DIFF", SlotText(DashSlot.Delta), x, y + 108, w, 50, SlotColor(DashSlot.Delta), 30);
            Row("PRED. TIME", SlotText(DashSlot.Predicted), x, y + 162, w, 50, White, 30);
        }
        DrawBrakeBias(new Rect2(x, area.End.Y - 140, w, 140));
    }

    private void DrawSplit(Rect2 rect)
    {
        DrawRect(rect, Slot);
        Text("TIME DIFF", rect.Position.X + 10, rect.Position.Y + 26, 18, Label);
        float? diff = _screen.DeltaPresent != 0 ? _screen.DeltaSeconds : null;
        Text(SlotText(DashSlot.Delta), rect.GetCenter().X, rect.Position.Y + 92, 54, SlotColor(DashSlot.Delta), HorizontalAlignment.Center, rect.Size.X);
        // Split bar: centre is the best lap, faster to the left (green), slower to the right (red); one second at the edge.
        Rect2 bar = new(rect.Position.X + 12, rect.End.Y - 38, rect.Size.X - 24, 16);
        DrawRect(bar, new Color(1, 1, 1, 0.1f));
        float middle = bar.GetCenter().X;
        if (diff is { } split)
        {
            float length = Mathf.Clamp(MathF.Abs(split), 0f, 1f) * bar.Size.X / 2f;
            DrawRect(split <= 0 ? new Rect2(middle - length, bar.Position.Y, length, bar.Size.Y) : new Rect2(middle, bar.Position.Y, length, bar.Size.Y),
                SlotColor(DashSlot.Delta));
        }
        DrawRect(new Rect2(middle - 1.5f, bar.Position.Y - 4, 3, bar.Size.Y + 8), White);
    }

    private void DrawBrakeBias(Rect2 rect)
    {
        DrawRect(rect, Slot);
        Text("BRAKE BIAS", rect.Position.X + 10, rect.Position.Y + 26, 18, Label);
        Text(SlotText(DashSlot.BrakeBias), rect.GetCenter().X, rect.Position.Y + 76, 48, White, HorizontalAlignment.Center, rect.Size.X);
        if (_clock < _biasBarUntil && SlotPresent(DashSlot.BrakeBias))
            Bar(new Rect2(rect.Position.X + 12, rect.End.Y - 38, rect.Size.X - 24, 16), SlotValue(DashSlot.BrakeBias), Cyan);
    }

    private void DrawTyreBox(Rect2 rect)
    {
        DrawRect(rect, Slot);
        DrawRect(rect, Label * new Color(1, 1, 1, 0.5f), false, 2f);
        Text("kPa", rect.GetCenter().X, rect.Position.Y + 16, 14, Label, HorizontalAlignment.Center, 60);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool left = wheel % 2 == 0, top = wheel < 2;
            ref readonly DashWheelView wheelView = ref _screen.Wheels[wheel];
            float y = top ? rect.Position.Y + 28 : rect.End.Y - 12;
            Text(wheelView.Temp.Text(), left ? rect.Position.X + 10 : rect.End.X - 10, y, 24, ToColor(wheelView.TempColor),
                left ? HorizontalAlignment.Left : HorizontalAlignment.Right, left ? -1f : 100f);
            Text(wheelView.Pressure.Text(), rect.GetCenter().X + (left ? -58 : 58), top ? rect.Position.Y + 48 : rect.End.Y - 22, 26,
                White, HorizontalAlignment.Center, 110);
        }
    }

    // ---------------------------------------------------------------- overlays

    private void DrawPitOverlay(Rect2 bounds)
    {
        bool speeding = Active(DashboardSignalId.PitSpeeding);
        DrawRect(bounds, speeding ? PitRed : PitGreen);
        float cx = bounds.Size.X / 2f;
        // While the limiter is on, the top indicator shows the engine speed instead of the road speed.
        Text(SlotText(DashSlot.Rpm), cx, 56, 40, White, HorizontalAlignment.Center, bounds.Size.X);
        Text(SlotText(DashSlot.Gear), cx, 290, 250, White, HorizontalAlignment.Center, 320);
        Text(SlotText(DashSlot.Speed), 190, 200, 120, White, HorizontalAlignment.Center, 330);
        Text("km/h", 190, 240, 26, White, HorizontalAlignment.Center, 330);
        Text(SlotText(DashSlot.Pit), bounds.Size.X - 190, 200, 120, White, HorizontalAlignment.Center, 330);
        Text("PIT LIMIT", bounds.Size.X - 190, 240, 26, White, HorizontalAlignment.Center, 330);
    }

    private void DrawLowFuel(Rect2 right)
    {
        Rect2 box = new(right.Position.X, right.End.Y - 140, right.Size.X, 140);
        DrawRect(box, Red);
        Text("LOW FUEL", box.GetCenter().X, box.Position.Y + 58, 38, White, HorizontalAlignment.Center, box.Size.X);
        if (SlotPresent(DashSlot.FuelLiters))
            Text(SlotText(DashSlot.FuelLiters), box.GetCenter().X, box.Position.Y + 112, 44, White, HorizontalAlignment.Center, box.Size.X);
    }

    /// <summary>A changed driver value (ABS, TC, ...) shows as a blue box on the right side, cleared shortly after the last change.</summary>
    protected override void DrawNotice(Vector2 size)
    {
        // The box disappears at once, like the real display; only the text is on while the box is there.
        Rect2 box = new(size.X - RightWidth - Margin, 120, RightWidth, 150);
        DrawRect(box, Notice);
        DrawRect(box, new Color(1, 1, 1, 0.8f), false, 3f);
        DrawMultilineString(_font, new Vector2(box.Position.X + 8, box.Position.Y + 62), _notice, HorizontalAlignment.Center,
            box.Size.X - 16, 32, 3, White);
    }

    // ---------------------------------------------------------------- pieces

    private void Row(string label, string value, float x, float y, float w, float h, Color valueColor, int valueSize = 24)
    {
        DrawRect(new Rect2(x, y, w, h), Slot);
        if (h > 40f)
        {
            Text(label, x + 10, y + 17, 15, Label);
            Text(value, x + w - 10, y + h - 8, valueSize - 4, valueColor, HorizontalAlignment.Right, w - 20);
        }
        else
        {
            Text(label, x + 10, y + h * 0.7f, 17, Label);
            Text(value, x + w - 10, y + h * 0.78f, valueSize, valueColor, HorizontalAlignment.Right, w * 0.6f);
        }
    }
}
