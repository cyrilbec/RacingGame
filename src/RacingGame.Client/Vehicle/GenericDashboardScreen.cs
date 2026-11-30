using Godot;
using RacingGame.Host;
using RacingGame.Physics.Dashboard;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Vehicle;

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
        if (_data.Signals.TryGet(DashboardSignalId.EngineRunning, out float running) && running < 0.5f && _data.Signals.IsAvailable(DashboardSignalId.Rpm)
            && Signal(DashboardSignalId.Rpm) < 50f)
            DrawEngineOff(area);
        else
            switch (CurrentPage)
            {
                case DashboardPage.Tyres: DrawTyres(area); break;
                case DashboardPage.Engine: DrawEngine(area); break;
                case DashboardPage.Timing: DrawTiming(area); break;
                case DashboardPage.Setup: DrawSetup(area); break;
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

        int gear = (int)Signal(DashboardSignalId.Gear);
        string gearText = gear switch { < 0 => "R", 0 => "N", _ => gear.ToString() };
        Color gearColor = _data.Signals.TryGet(DashboardSignalId.RevLimiter, out float lim) && lim > 0.5f ? Red : White;
        Text(gearText, 150, 250, 230, gearColor, HorizontalAlignment.Center, 220);
        Text("RAPPORT", 150, 292, 20, Dim, HorizontalAlignment.Center, 220);

        float speed = Signal(DashboardSignalId.SpeedKph);
        Text(Mathf.RoundToInt(speed).ToString(), 520, 200, 140, White, HorizontalAlignment.Center, 330);
        Text("km/h", 520, 235, 26, Dim, HorizontalAlignment.Center, 330);
        Text($"{Mathf.RoundToInt(Signal(DashboardSignalId.Rpm))} tr/min", 520, 285, 32, Cyan, HorizontalAlignment.Center, 330);

        // Aids and settings column.
        float x = width - 290, y = 60;
        Chip("ABS", AidValue(DashboardSignalId.AbsLevel, DashboardSignalId.AbsActive), x, y, 134, 70, Active(DashboardSignalId.AbsActive));
        Chip("TC", AidValue(DashboardSignalId.TcLevel, DashboardSignalId.TcActive), x + 146, y, 134, 70, Active(DashboardSignalId.TcActive));
        Chip("BB", BrakeBiasText(), x, y + 82, 134, 70, false);
        Chip("MAP", EngineMapText(short_: true), x + 146, y + 82, 134, 70, false);
        if (Active(DashboardSignalId.PitLimiter))
            Chip("STAND", Active(DashboardSignalId.PitSpeeding) ? "VITESSE !" : $"{_limits.PitLimitKph:0}", x, y + 164, 280, 62,
                true, Active(DashboardSignalId.PitSpeeding) && Blink(6));
        else
            DrawStageLine(x, y + 164, 280);

        // Bottom row: fuel, temperatures.
        float baseY = area.Size.Y - 18;
        DrawFuelMini(new Rect2(16, baseY - 36, 340, 36));
        string water = Signals(DashboardSignalId.WaterTempC) is { } w ? $"EAU {w:0}°" : "EAU —";
        string oil = Signals(DashboardSignalId.OilTempC) is { } o ? $"HUILE {o:0}°" : "HUILE —";
        bool alarm = Active(DashboardSignalId.EngineAlarm);
        Text(water, 380, baseY - 6, 28, alarm && Blink(3) ? Red : White);
        Text(oil, 560, baseY - 6, 28, alarm && Blink(3) ? Red : White);
    }

    private void DrawStageLine(float x, float y, float w)
    {
        DrawRect(new Rect2(x, y, w, 62), Panel);
        if (_data.Stage.IsFinished)
            Text(FormatTime(_data.Stage.ElapsedSeconds), x + w / 2, y + 44, 38, Green, HorizontalAlignment.Center, w);
        else if (_data.Stage.IsRunning)
        {
            Text(FormatTime(_data.Stage.ElapsedSeconds), x + 12, y + 44, 38, White);
            if (_data.Stage.Delta is { } delta)
                Text($"{delta:+0.00;-0.00}", x + w - 10, y + 44, 30, delta <= 0 ? Green : Red, HorizontalAlignment.Right, 110);
        }
        else
            Text("Prêt", x + w / 2, y + 44, 34, Amber, HorizontalAlignment.Center, w);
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
            float temp = Element(_data.TireTempC, wheel, float.NaN);
            float min = _data.TireOptimalC is { } window ? (wheel < 2 ? window.X : window.Z) : float.NaN;
            float max = _data.TireOptimalC is { } window2 ? (wheel < 2 ? window2.Y : window2.W) : float.NaN;
            Color tempColor = float.IsNaN(temp) || float.IsNaN(min) ? White : temp < min ? Blue : temp > max ? Red : Green;
            Text(float.IsNaN(temp) ? "—" : $"{temp:0}°", cx + cellW * 0.5f, cy + 92, 64, tempColor, HorizontalAlignment.Center, cellW * 0.5f);
            float pressure = Element(_data.TirePressureBar, wheel, float.NaN);
            Text(float.IsNaN(pressure) ? "—" : $"{pressure:0.00} bar", cx + 12, cy + cellH - 14, 26, White);
            float brake = Element(_data.BrakeTempC, wheel, float.NaN);
            Text(float.IsNaN(brake) ? "—" : $"Frein {brake:0}°", cx + cellW - 10, cy + cellH - 14, 26,
                brake > 750f ? Red : brake > 600f ? Amber : White, HorizontalAlignment.Right, 240);
            float wear = Element(_data.TireWear01, wheel, float.NaN);
            if (!float.IsNaN(wear))
            {
                Rect2 wearBar = new(cx + cellW - 160, cy + 12, 148, 12);
                Bar(wearBar, 1f - wear, wear > 0.7f ? Red : wear > 0.4f ? Amber : Green);
                // Marqueur rouge à l'extrémité de la barre : plat au-delà de 0,3 mm.
                float flatMm = Element(_data.TireFlatSpotMm, wheel, float.NaN);
                if (flatMm > 0.3f) DrawRect(new Rect2(wearBar.Position.X + wearBar.Size.X - 6f, wearBar.Position.Y - 6f, 6f, wearBar.Size.Y + 12f), Red);
            }
        }
    }

    private void DrawEngine(Rect2 area)
    {
        Text("MOTEUR · CARBURANT", 16, 36, 28, Cyan);
        float half = (area.Size.X - 48) / 2f;
        Gauge("EAU", Signals(DashboardSignalId.WaterTempC), 40f, _limits.WaterAlarmC * 1.1f, _limits.WaterAlarmC, new Rect2(16, 56, half, 110), "°C");
        Gauge("HUILE", Signals(DashboardSignalId.OilTempC), 40f, _limits.OilAlarmC * 1.1f, _limits.OilAlarmC, new Rect2(32 + half, 56, half, 110), "°C");

        float fuelKg = Signal(DashboardSignalId.FuelKg);
        float liters = _limits.FuelDensityKgPerLiter > 0f ? fuelKg / _limits.FuelDensityKgPerLiter : 0f;
        DrawRect(new Rect2(16, 180, area.Size.X - 32, area.Size.Y - 190), Panel);
        Text("CARBURANT", 32, 214, 24, Dim);
        Text(Signals(DashboardSignalId.FuelKg) is null ? "—" : $"{liters:0.0} L", 32, 292, 84, Active(DashboardSignalId.LowFuel) && Blink(2) ? Red : White);
        float fraction = Signal(DashboardSignalId.FuelFraction);
        Bar(new Rect2(32, area.Size.Y - 50, 420, 22), fraction, Active(DashboardSignalId.LowFuel) ? Red : Green);
        float x = 520;
        Text("MASSE", x, 206, 24, Dim);
        Text($"{fuelKg:0.0} kg", x, 244, 36, White);
        Text("DÉBIT", x + 200, 206, 24, Dim);
        float litersPerMinute = _fuelFlowKgPerSecond * 60f / Math.Max(0.3f, _limits.FuelDensityKgPerLiter);
        Text($"{litersPerMinute:0.0} L/min", x + 200, 244, 36, White);
        Text("AUTONOMIE", x, 288, 24, Dim);
        string range = _fuelFlowKgPerSecond > 1e-5f ? FormatMinutes(fuelKg / _fuelFlowKgPerSecond) : "—";
        Text(range, x, 326, 36, White);
        Text("RÉGIME MAX", x + 200, 288, 24, Dim);
        Text($"{_limits.RedlineRpm:0}", x + 200, 326, 36, White);
    }

    private void DrawTiming(Rect2 area)
    {
        Text("CHRONO", 16, 36, 28, Cyan);
        StageView stage = _data.Stage;
        string state = stage.IsFinished ? "TERMINÉ" : stage.IsRunning ? "EN COURS" : "EN ATTENTE DU DÉPART";
        Color stateColor = stage.IsFinished ? Green : stage.IsRunning ? White : Amber;
        Text(state, area.Size.X - 16, 36, 26, stateColor, HorizontalAlignment.Right, 480);
        Text(FormatTime(stage.ElapsedSeconds), area.Size.X / 2f, 150, 110, stateColor, HorizontalAlignment.Center, area.Size.X);
        Text("MEILLEUR", 40, 220, 24, Dim);
        Text(stage.Best is { } best ? FormatTime(best) : "—", 40, 262, 46, White);
        Text("ÉCART", area.Size.X - 40, 220, 24, Dim, HorizontalAlignment.Right, 300);
        if (stage.Delta is { } delta)
            Text($"{delta:+0.00;-0.00} s", area.Size.X - 40, 262, 46, delta <= 0 ? Green : Red, HorizontalAlignment.Right, 300);
        else
            Text("—", area.Size.X - 40, 262, 46, Dim, HorizontalAlignment.Right, 300);
        Text("PROGRESSION", 40, 312, 22, Dim);
        Bar(new Rect2(40, 322, area.Size.X - 80, 16), stage.Progress01, Cyan);
        Text($"Points de passage {stage.CheckpointsPassed}/{stage.CheckpointCount}", area.Size.X - 40, 312, 22, Dim,
            HorizontalAlignment.Right, 420);
    }

    private void DrawSetup(Rect2 area)
    {
        Text("RÉGLAGES", 16, 36, 28, Cyan);
        string[] labels = ["ABS", "ANTIPATINAGE (TC)", "RÉPARTITION DE FREINAGE", "CARTOGRAPHIE MOTEUR", "LIMITEUR DE STAND"];
        string[] values =
        [
            AidSetupText(DashboardSignalId.AbsLevel),
            AidSetupText(DashboardSignalId.TcLevel),
            Signals(DashboardSignalId.BrakeBiasFrontPercent) is { } bias ? $"{bias:0.0} % avant" : "fixe",
            EngineMapText(short_: false),
            _data.Signals.IsAvailable(DashboardSignalId.PitLimiter) ? (Active(DashboardSignalId.PitLimiter) ? $"ACTIF · {_limits.PitLimitKph:0} km/h" : $"prêt · {_limits.PitLimitKph:0} km/h") : "absent"
        ];
        float[] fractions =
        [
            LevelFraction(DashboardSignalId.AbsLevel), LevelFraction(DashboardSignalId.TcLevel),
            Signals(DashboardSignalId.BrakeBiasFrontPercent) is { } b ? Mathf.Clamp((b - 50f) / 20f, 0f, 1f) : -1f,
            EngineMapFraction(), -1f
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
        float rpm = Signal(DashboardSignalId.Rpm);
        float top = Math.Max(_limits.RedlineRpm, 1f), bottom = Math.Min(_limits.IdleRpm, top - 1f);
        float fraction = Mathf.Clamp((rpm - bottom) / (top - bottom), 0f, 1f);
        float upshift = Signals(DashboardSignalId.UpshiftRpm) is { } up ? Mathf.Clamp((up - bottom) / (top - bottom), 0f, 1f) : 0.9f;
        bool limiter = Active(DashboardSignalId.RevLimiter);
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
        Bar(new Rect2(rect.Position.X + 80, rect.Position.Y + 8, 150, 18), Signal(DashboardSignalId.FuelFraction), low ? Red : Green);
        string text = Signals(DashboardSignalId.FuelKg) is { } kg && _limits.FuelDensityKgPerLiter > 0f
            ? $"{kg / _limits.FuelDensityKgPerLiter:0.0} L" : "—";
        Text(text, rect.Position.X + 240, rect.Position.Y + 28, 28, low && Blink(2) ? Red : White);
    }

    private void Chip(string label, string value, float x, float y, float w, float h, bool alert, bool flash = false)
    {
        DrawRect(new Rect2(x, y, w, h), alert ? (flash ? Red : Amber) * new Color(1, 1, 1, 0.9f) : Panel);
        Color text = alert ? new Color(0.05f, 0.05f, 0.05f) : White;
        Text(label, x + 10, y + 24, 20, alert ? text : Dim);
        Text(value, x + w / 2f, y + h - 12, h > 64 ? 40 : 34, text, HorizontalAlignment.Center, w);
    }

    private void Gauge(string label, float? value, float min, float max, float alarm, Rect2 rect, string unit)
    {
        DrawRect(rect, Panel);
        Text(label, rect.Position.X + 14, rect.Position.Y + 30, 24, Dim);
        Color color = value is { } v && v >= alarm ? Red : White;
        Text(value is { } shown ? $"{shown:0}{unit}" : "—", rect.End.X - 14, rect.Position.Y + 76, 52, color, HorizontalAlignment.Right, rect.Size.X);
        float fraction = value is { } current ? Mathf.Clamp((current - min) / (max - min), 0f, 1f) : 0f;
        Bar(new Rect2(rect.Position.X + 14, rect.End.Y - 22, rect.Size.X - 28, 12), fraction, color == Red ? Red : Green);
    }


    private void DrawFooter(Vector2 size)
    {
        float y = size.Y - FooterHeight;
        DrawRect(new Rect2(0, y, size.X, FooterHeight), Panel);
        string title = CurrentPage switch
        {
            DashboardPage.Tyres => "PNEUS", DashboardPage.Engine => "MOTEUR", DashboardPage.Timing => "CHRONO",
            DashboardPage.Setup => "RÉGLAGES", _ => "COURSE"
        };
        Text(title, 16, y + 22, 20, Dim);
        for (int i = 0; i < _pages.Count; i++)
            DrawCircle(new Vector2(size.X - 24 - (_pages.Count - 1 - i) * 22, y + FooterHeight / 2f), 6f, i == _page ? Cyan : Dim * new Color(1, 1, 1, 0.5f));
    }
}
