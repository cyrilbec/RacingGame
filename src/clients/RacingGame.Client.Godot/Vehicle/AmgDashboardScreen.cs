using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// The "amg" layout (Mercedes-AMG GT3 Evo, imitating its Bosch display): a status strip on top (ABS, TC, MAP, brake bias, with
/// ABS and TC lit while they act), the gear very large in the centre with the speed under it, the lap time and delta on the
/// sides and the water and oil temperatures and fuel at the bottom. Pages: Drive, Tyres and Timing. Overlays for the pit limiter,
/// an engine alarm and low fuel. Selected by <c>dashboardDisplay.layout: "amg"</c>.
/// </summary>
/// <remarks>
/// The shift lights are the 10 LEDs above the screen (<c>dashboardLights</c>), so this screen draws no rev bar. Warning lights the
/// model has no LED for (ABS, TC, fuel, engine alarm) show here. Imitation: the real unit's exact page content is not published.
/// </remarks>
internal sealed partial class AmgDashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    : DashboardScreen(pages, firstPage, limits)
{
    private static readonly Color Label = new(0.62f, 0.67f, 0.74f);
    private static readonly Color Slot = new(0.06f, 0.08f, 0.1f);
    private static readonly Color PitGreen = new(0.02f, 0.38f, 0.12f);
    private static readonly Color PitRed = new(0.5f, 0.02f, 0.02f);

    private const float Margin = 12f;
    private const float StripHeight = 74f;

    protected override void DrawLayout(Rect2 bounds)
    {
        if (SlotOf(DashSlot.Pit).Present != 0)
        {
            DrawPitOverlay(bounds);
            return;
        }
        DrawStrip(new Rect2(Margin, Margin, bounds.Size.X - 2 * Margin, StripHeight));
        Rect2 body = new(Margin, Margin * 2 + StripHeight, bounds.Size.X - 2 * Margin, bounds.Size.Y - StripHeight - 3 * Margin);
        switch (CurrentPage)
        {
            case DashboardPageId.Tyres: DrawTyres(body); break;
            case DashboardPageId.Timing: DrawTiming(body); break;
            default: DrawDrive(body); break;
        }
        if (Active(DashboardSignalId.EngineAlarm) && Blink(3)) DrawBanner(bounds, "ENGINE", Red);
        else if (Active(DashboardSignalId.LowFuel)) DrawBanner(bounds, $"LOW FUEL  {SlotText(DashSlot.FuelLiters)}", Amber);
    }

    // ---------------------------------------------------------------- pieces

    private void DrawStrip(Rect2 area)
    {
        float cell = (area.Size.X - 3 * 8f) / 4f;
        bool abs = Active(DashboardSignalId.AbsActive), tc = Active(DashboardSignalId.TcActive);
        Cell(area.Position.X, area.Position.Y, cell, area.Size.Y, "ABS", SlotText(DashSlot.Abs), abs ? Amber : White, abs);
        Cell(area.Position.X + (cell + 8f), area.Position.Y, cell, area.Size.Y, "TC", SlotText(DashSlot.TractionControl), tc ? Amber : White, tc);
        Cell(area.Position.X + 2 * (cell + 8f), area.Position.Y, cell, area.Size.Y, "MAP", SlotText(DashSlot.EngineMap), White, false);
        Cell(area.Position.X + 3 * (cell + 8f), area.Position.Y, cell, area.Size.Y, "BB", SlotText(DashSlot.BrakeBias), White, false);
    }

    private void Cell(float x, float y, float w, float h, string label, string value, Color color, bool lit)
    {
        DrawRect(new Rect2(x, y, w, h), lit ? new Color(0.35f, 0.24f, 0f) : Slot);
        Text(label, x + 10, y + 24, 18, Label);
        Text(value, x + w - 10, y + h - 12, 34, color, HorizontalAlignment.Right, w - 20);
    }

    private void DrawDrive(Rect2 area)
    {
        float cx = area.Position.X + area.Size.X / 2f;
        Color gearColor = SlotOf(DashSlot.Limiter).Present != 0 && Blink(8) ? Red : White;
        Text(SlotText(DashSlot.Gear), cx, area.Position.Y + 300, 340, gearColor, HorizontalAlignment.Center, 420);
        Text(SlotText(DashSlot.Speed), cx, area.End.Y - 70, 120, White, HorizontalAlignment.Center, 420);
        Text("km/h", cx + 150, area.End.Y - 70, 24, Label);
        Rect2 left = new(area.Position.X, area.Position.Y + 20, 250, 150);
        DrawRect(left, Slot);
        Text("LAP TIME", left.Position.X + 10, left.Position.Y + 26, 18, Label);
        Text(SlotText(DashSlot.LapTime), left.Position.X + 10, left.Position.Y + 100, 40, White);
        Rect2 right = new(area.End.X - 250, area.Position.Y + 20, 250, 150);
        DrawRect(right, Slot);
        Text("DELTA", right.Position.X + 10, right.Position.Y + 26, 18, Label);
        Text(SlotText(DashSlot.Delta), right.End.X - 10, right.Position.Y + 100, 52, SlotColor(DashSlot.Delta), HorizontalAlignment.Right, 230);
        Rect2 fuel = new(area.End.X - 250, area.End.Y - 110, 250, 100);
        DrawRect(fuel, Slot);
        Text("FUEL", fuel.Position.X + 10, fuel.Position.Y + 26, 18, Label);
        Text(SlotText(DashSlot.FuelLiters), fuel.End.X - 10, fuel.End.Y - 16, 40, Active(DashboardSignalId.LowFuel) ? Amber : White, HorizontalAlignment.Right, 230);
        Rect2 water = new(area.Position.X, area.End.Y - 110, 250, 100);
        DrawRect(water, Slot);
        Text("WATER / OIL", water.Position.X + 10, water.Position.Y + 26, 18, Label);
        Text($"{SlotText(DashSlot.WaterTemperature)} / {SlotText(DashSlot.OilTemperature)}", water.Position.X + 10, water.End.Y - 16, 34,
            Active(DashboardSignalId.EngineAlarm) ? Red : White);
    }

    private void DrawTyres(Rect2 area)
    {
        float half = (area.Size.X - 12f) / 2f, high = (area.Size.Y - 12f) / 2f;
        string[] names = ["FL", "FR", "RL", "RR"];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float x = area.Position.X + (wheel % 2) * (half + 12f), y = area.Position.Y + (wheel / 2) * (high + 12f);
            DrawRect(new Rect2(x, y, half, high), Slot);
            Text(names[wheel], x + 12, y + 30, 22, Label);
            ref readonly DashWheelView wheelView = ref _screen.Wheels[wheel];
            Text(wheelView.Temp.Text(), x + half / 2f, y + high / 2f + 20, 84, ToColor(wheelView.TempColor), HorizontalAlignment.Center, half);
            Text(wheelView.Pressure.Text(), x + half / 2f, y + high - 20, 32, White, HorizontalAlignment.Center, half);
        }
    }

    private void DrawTiming(Rect2 area)
    {
        DrawRect(area, Slot);
        Text("LAP TIME", area.Position.X + 16, area.Position.Y + 34, 22, Label);
        Text(SlotText(DashSlot.LapTime), area.Position.X + 16, area.Position.Y + 130, 96, White);
        Text("BEST", area.Position.X + 16, area.Position.Y + 220, 22, Label);
        Text(SlotText(DashSlot.BestLap), area.Position.X + 16, area.Position.Y + 290, 64, White);
        Text("DELTA", area.Position.X + 16, area.Position.Y + 380, 22, Label);
        Text(SlotText(DashSlot.Delta), area.Position.X + 16, area.Position.Y + 460, 80, SlotColor(DashSlot.Delta));
    }

    private void DrawPitOverlay(Rect2 bounds)
    {
        bool speeding = Active(DashboardSignalId.PitSpeeding);
        DrawRect(bounds, speeding ? PitRed : PitGreen);
        float cx = bounds.Size.X / 2f;
        Text("PIT LIMITER", cx, 90, 52, White, HorizontalAlignment.Center, bounds.Size.X);
        Text(SlotText(DashSlot.Gear), cx, 420, 300, White, HorizontalAlignment.Center, bounds.Size.X);
        Text($"{SlotText(DashSlot.Speed)} / {SlotText(DashSlot.Pit)} km/h", cx, bounds.Size.Y - 50, 56, White,
            HorizontalAlignment.Center, bounds.Size.X);
    }

    private void DrawBanner(Rect2 bounds, string text, Color color)
    {
        Rect2 box = new(Margin, bounds.Size.Y / 2f - 50, bounds.Size.X - 2 * Margin, 100);
        DrawRect(box, color);
        Text(text, box.GetCenter().X, box.GetCenter().Y + 20, 56, Background, HorizontalAlignment.Center, box.Size.X);
    }

    /// <summary>A changed driver value (ABS, TC, map, bias) shows as a blue banner over the middle of the screen.</summary>
    protected override void DrawNotice(Vector2 size)
    {
        Rect2 box = new(size.X * 0.1f, size.Y * 0.38f, size.X * 0.8f, 150);
        DrawRect(box, new Color(0.08f, 0.32f, 0.85f));
        DrawRect(box, new Color(1, 1, 1, 0.8f), false, 3f);
        Text(_notice, box.GetCenter().X, box.GetCenter().Y + 22, 56, White, HorizontalAlignment.Center, box.Size.X);
    }
}
