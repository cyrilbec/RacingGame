using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Layout that works for any vehicle: five pages (race, tyres, engine, timing, setup) built only from signals.
/// Selected by <c>dashboardDisplay.layout: "generic"</c>, the default.
/// </summary>
internal sealed partial class GenericDashboardScreen(IReadOnlyList<string> pages, string? firstPage, DashboardScreenLimits limits)
    : DashboardScreen(pages, firstPage, limits)
{
    private const float FooterHeight = 30f;

    protected override void DrawLayout(Rect2 bounds)
    {
        Vector2 size = bounds.Size;
        Rect2 area = new(0, 0, size.X, size.Y - FooterHeight);
        if (SlotPresent(DashSlot.EngineOff))
            DrawEngineOff(area);
        else
            switch (CurrentPage)
            {
                case DashboardPageId.Tyres: DrawTyres(area); break;
                case DashboardPageId.Engine: DrawEngine(area); break;
                case DashboardPageId.Timing: DrawTiming(area); break;
                case DashboardPageId.Setup: DrawSetup(area); break;
                default: DrawRace(area); break;
            }
        DrawFooter(size);
    }

    // ---------------------------------------------------------------- pages

    private void DrawEngineOff(Rect2 area)
    {
        Text("MOTEUR COUPÉ", area.GetCenter().X, area.GetCenter().Y - 10, 64, Amber, HorizontalAlignment.Center, area.Size.X);
        Text("Commande « Démarrer le moteur » (embrayage débrayé ou point mort)", area.GetCenter().X, area.GetCenter().Y + 40, 24, Dim,
            HorizontalAlignment.Center, area.Size.X);
    }

    private void DrawRace(Rect2 area)
    {
        float width = area.Size.X;
        DrawRevBar(new Rect2(16, 10, width - 32, 34));

        Color gearColor = SlotPresent(DashSlot.Limiter) ? Red : White;
        Text(SlotText(DashSlot.Gear), 150, 250, 230, gearColor, HorizontalAlignment.Center, 220);
        Text("RAPPORT", 150, 292, 20, Dim, HorizontalAlignment.Center, 220);

        Text(SlotText(DashSlot.Speed), 520, 200, 140, White, HorizontalAlignment.Center, 330);
        Text("km/h", 520, 235, 26, Dim, HorizontalAlignment.Center, 330);
        Text(SlotText(DashSlot.Rpm), 520, 285, 32, Cyan, HorizontalAlignment.Center, 330);

        // Aids and settings column.
        float x = width - 290, y = 60;
        Chip("ABS", SlotText(DashSlot.Abs), x, y, 134, 70, Active(DashboardSignalId.AbsActive));
        Chip("TC", SlotText(DashSlot.TractionControl), x + 146, y, 134, 70, Active(DashboardSignalId.TcActive));
        Chip("BB", SlotText(DashSlot.BrakeBias), x, y + 82, 134, 70, false);
        Chip("MAP", SlotText(DashSlot.EngineMap), x + 146, y + 82, 134, 70, false);
        if (SlotPresent(DashSlot.Pit))
            Chip("STAND", SlotText(DashSlot.Pit), x, y + 164, 280, 62,
                true, Active(DashboardSignalId.PitSpeeding) && Blink(6));
        else
            DrawStageLine(x, y + 164, 280);

        // Bottom row: fuel, temperatures.
        float baseY = area.Size.Y - 18;
        DrawFuelMini(new Rect2(16, baseY - 36, 340, 36));
        string water = SlotText(DashSlot.WaterTemperature), oil = SlotText(DashSlot.OilTemperature);
        bool alarm = Active(DashboardSignalId.EngineAlarm);
        Text(water, 380, baseY - 6, 28, alarm && Blink(3) ? Red : White);
        Text(oil, 560, baseY - 6, 28, alarm && Blink(3) ? Red : White);
    }

    private void DrawStageLine(float x, float y, float w)
    {
        DrawRect(new Rect2(x, y, w, 62), Panel);
        int state = (int)SlotValue(DashSlot.StageState);
        if (state == 2)
            Text(SlotText(DashSlot.LapTime), x + w / 2, y + 44, 38, SlotColor(DashSlot.LapTime), HorizontalAlignment.Center, w);
        else if (state == 1)
        {
            Text(SlotText(DashSlot.LapTime), x + 12, y + 44, 38, SlotColor(DashSlot.LapTime));
            if (SlotPresent(DashSlot.Delta))
                Text(SlotText(DashSlot.Delta), x + w - 10, y + 44, 30, SlotColor(DashSlot.Delta), HorizontalAlignment.Right, 110);
        }
        else
            Text(SlotText(DashSlot.LapTime), x + w / 2, y + 44, 34, SlotColor(DashSlot.LapTime), HorizontalAlignment.Center, w);
    }

    private void DrawTyres(Rect2 area)
    {
        Text("PNEUS · FREINS", 16, 36, 28, Cyan);
        string[] names = ["AVG", "AVD", "ARG", "ARD"];
        float cellW = (area.Size.X - 48) / 2f, cellH = (area.Size.Y - 60) / 2f;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float cx = 16 + (wheel % 2) * (cellW + 16), cy = 50 + (wheel / 2) * (cellH + 8);
            DrawRect(new Rect2(cx, cy, cellW, cellH), Panel);
            Text(names[wheel], cx + 12, cy + 34, 28, Dim);
            ref readonly DashWheelView wheelView = ref _screen.Wheels[wheel];
            Text(wheelView.Temp.Text(), cx + cellW * 0.5f, cy + 92, 64, ToColor(wheelView.TempColor), HorizontalAlignment.Center, cellW * 0.5f);
            Text(wheelView.Pressure.Text(), cx + 12, cy + cellH - 14, 26, White);
            Text(wheelView.Brake.Text(), cx + cellW - 10, cy + cellH - 14, 26, ToColor(wheelView.BrakeColor), HorizontalAlignment.Right, 240);
            if (wheelView.WearPresent != 0)
            {
                Rect2 wearBar = new(cx + cellW - 160, cy + 12, 148, 12);
                Bar(wearBar, wheelView.WearBar01, ToColor(wheelView.WearColor));
                if (wheelView.FlatSpot != 0) DrawRect(new Rect2(wearBar.Position.X + wearBar.Size.X - 6f, wearBar.Position.Y - 6f, 6f, wearBar.Size.Y + 12f), Red);
            }
        }
    }

    private void DrawEngine(Rect2 area)
    {
        Text("MOTEUR · CARBURANT", 16, 36, 28, Cyan);
        float half = (area.Size.X - 48) / 2f;
        Gauge("EAU", DashSlot.WaterTemperature, new Rect2(16, 56, half, 110));
        Gauge("HUILE", DashSlot.OilTemperature, new Rect2(32 + half, 56, half, 110));

        DrawRect(new Rect2(16, 180, area.Size.X - 32, area.Size.Y - 190), Panel);
        Text("CARBURANT", 32, 214, 24, Dim);
        Text(SlotText(DashSlot.FuelLiters), 32, 292, 84, Active(DashboardSignalId.LowFuel) && Blink(2) ? Red : White);
        Bar(new Rect2(32, area.Size.Y - 50, 420, 22), SlotValue(DashSlot.FuelLiters), Active(DashboardSignalId.LowFuel) ? Red : Green);
        float x = 520;
        Text("MASSE", x, 206, 24, Dim);
        Text(SlotText(DashSlot.FuelMass), x, 244, 36, White);
        Text("DÉBIT", x + 200, 206, 24, Dim);
        Text(SlotText(DashSlot.LitersPerMinute), x + 200, 244, 36, White);
        Text("AUTONOMIE", x, 288, 24, Dim);
        Text(SlotText(DashSlot.FuelRange), x, 326, 36, White);
        Text("RÉGIME MAX", x + 200, 288, 24, Dim);
        Text(SlotText(DashSlot.Redline), x + 200, 326, 36, White);
    }

    private void DrawTiming(Rect2 area)
    {
        Text("CHRONO", 16, 36, 28, Cyan);
        int state = (int)SlotValue(DashSlot.StageState);
        string label = state == 2 ? "TERMINÉ" : state == 1 ? "EN COURS" : "EN ATTENTE DU DÉPART";
        Color stateColor = SlotColor(DashSlot.StageState);
        Text(label, area.Size.X - 16, 36, 26, stateColor, HorizontalAlignment.Right, 480);
        Text(SlotText(DashSlot.LapTime), area.Size.X / 2f, 150, 110, stateColor, HorizontalAlignment.Center, area.Size.X);
        Text("MEILLEUR", 40, 220, 24, Dim);
        Text(SlotText(DashSlot.BestLap), 40, 262, 46, White);
        Text("ÉCART", area.Size.X - 40, 220, 24, Dim, HorizontalAlignment.Right, 300);
        Text(SlotText(DashSlot.Delta), area.Size.X - 40, 262, 46, SlotColor(DashSlot.Delta), HorizontalAlignment.Right, 300);
        Text("PROGRESSION", 40, 312, 22, Dim);
        Bar(new Rect2(40, 322, area.Size.X - 80, 16), SlotValue(DashSlot.Checkpoints), Cyan);
        Text($"Points de passage {SlotText(DashSlot.Checkpoints)}", area.Size.X - 40, 312, 22, Dim,
            HorizontalAlignment.Right, 420);
    }

    private void DrawSetup(Rect2 area)
    {
        Text("RÉGLAGES", 16, 36, 28, Cyan);
        string[] labels = ["ABS", "ANTIPATINAGE (TC)", "RÉPARTITION DE FREINAGE", "CARTOGRAPHIE MOTEUR", "LIMITEUR DE STAND"];
        string[] values =
        [
            SlotText(DashSlot.Abs), SlotText(DashSlot.TractionControl), SlotText(DashSlot.BrakeBias), SlotText(DashSlot.EngineMap), SlotText(DashSlot.Pit)
        ];
        float[] fractions =
        [
            SlotValue(DashSlot.Abs), SlotValue(DashSlot.TractionControl), SlotValue(DashSlot.BrakeBias), SlotValue(DashSlot.EngineMap), -1f
        ];
        float rowH = (area.Size.Y - 56) / labels.Length;
        for (int row = 0; row < labels.Length; row++)
        {
            float y = 52 + row * rowH;
            DrawRect(new Rect2(16, y, area.Size.X - 32, rowH - 6), Panel);
            Text(labels[row], 32, y + rowH * 0.62f, 26, Dim);
            Text(values[row], 560, y + rowH * 0.66f, 34, White);
            if (fractions[row] >= 0f) Bar(new Rect2(32 + 360, y + rowH * 0.5f - 8, 150, 12), fractions[row], Cyan);
        }
    }

    // ---------------------------------------------------------------- pieces

    private void DrawRevBar(Rect2 rect)
    {
        const int segments = 30;
        float fraction = SlotValue(DashSlot.Rpm), upshift = SlotValue(DashSlot.Limiter);
        bool limiter = SlotPresent(DashSlot.Limiter);
        float gap = 3f, w = (rect.Size.X - gap * (segments - 1)) / segments;
        for (int i = 0; i < segments; i++)
        {
            float position = (i + 0.5f) / segments;
            Color color = position > upshift ? Red : position > upshift - 0.12f ? Amber : Green;
            bool lit = position <= fraction && (!limiter || Blink(8));
            DrawRect(new Rect2(rect.Position.X + i * (w + gap), rect.Position.Y, w, rect.Size.Y), lit ? color : color * new Color(1, 1, 1, 0.12f));
        }
    }

    private void DrawFuelMini(Rect2 rect)
    {
        bool low = Active(DashboardSignalId.LowFuel);
        Text("CARB", rect.Position.X, rect.Position.Y + 26, 24, Dim);
        Bar(new Rect2(rect.Position.X + 80, rect.Position.Y + 8, 150, 18), SlotValue(DashSlot.FuelLiters), low ? Red : Green);
        Text(SlotText(DashSlot.FuelLiters), rect.Position.X + 240, rect.Position.Y + 28, 28, low && Blink(2) ? Red : White);
    }

    private void Chip(string label, string value, float x, float y, float w, float h, bool alert, bool flash = false)
    {
        DrawRect(new Rect2(x, y, w, h), alert ? (flash ? Red : Amber) * new Color(1, 1, 1, 0.9f) : Panel);
        Color text = alert ? new Color(0.05f, 0.05f, 0.05f) : White;
        Text(label, x + 10, y + 24, 20, alert ? text : Dim);
        Text(value, x + w / 2f, y + h - 12, h > 64 ? 40 : 34, text, HorizontalAlignment.Center, w);
    }

    private void Gauge(string label, DashSlot slot, Rect2 rect)
    {
        DrawRect(rect, Panel);
        Text(label, rect.Position.X + 14, rect.Position.Y + 30, 24, Dim);
        Color color = SlotColor(slot);
        Text(SlotText(slot), rect.End.X - 14, rect.Position.Y + 76, 52, color, HorizontalAlignment.Right, rect.Size.X);
        Bar(new Rect2(rect.Position.X + 14, rect.End.Y - 22, rect.Size.X - 28, 12), SlotPresent(slot) ? SlotValue(slot) : 0f, color == Red ? Red : Green);
    }

    private void DrawFooter(Vector2 size)
    {
        float y = size.Y - FooterHeight;
        DrawRect(new Rect2(0, y, size.X, FooterHeight), Panel);
        string title = CurrentPage switch
        {
            DashboardPageId.Tyres => "PNEUS", DashboardPageId.Engine => "MOTEUR", DashboardPageId.Timing => "CHRONO",
            DashboardPageId.Setup => "RÉGLAGES", _ => "COURSE"
        };
        Text(title, 16, y + 22, 20, Dim);
        for (int i = 0; i < _pages.Count; i++)
            DrawCircle(new Vector2(size.X - 24 - (_pages.Count - 1 - i) * 22, y + FooterHeight / 2f), 6f, i == _page ? Cyan : Dim * new Color(1, 1, 1, 0.5f));
    }
}
