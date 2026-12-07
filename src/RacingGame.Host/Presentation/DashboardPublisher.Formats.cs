using System.Globalization;

namespace RacingGame.Host;

// Formats, couleurs et lecteurs de signaux de l'écran de bord.
internal sealed partial class DashboardPublisher
{

    private static ref DashSlotView Slot(ref DashboardScreenView screen, DashSlot slot) => ref screen.Slots[(int)slot];

    private static float Signal(in DashboardView signals, DashboardSignalId id) => signals.TryGet(id, out float value) ? value : 0f;

    private static bool Active(in DashboardView signals, DashboardSignalId id) => signals.TryGet(id, out float value) && value > 0.5f;

    private float RevFraction(float rpm)
    {
        float top = MathF.Max(_limits.RedlineRpm, 1f), bottom = MathF.Min(_limits.IdleRpm, top - 1f);
        return Math.Clamp((rpm - bottom) / (top - bottom), 0f, 1f);
    }

    private float UpshiftFraction(in DashboardView signals)
    {
        float top = MathF.Max(_limits.RedlineRpm, 1f), bottom = MathF.Min(_limits.IdleRpm, top - 1f);
        return signals.TryGet(DashboardSignalId.UpshiftRpm, out float up) ? Math.Clamp((up - bottom) / (top - bottom), 0f, 1f) : 0.9f;
    }

    private static HudColor Rgb(float r, float g, float b) => new() { R = Channel(r), G = Channel(g), B = Channel(b), A = 255 };

    private static byte Channel(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

    private static void Begin(ref DashSlotView slot, HudColor color, float value, bool present)
    {
        slot.Text = default;
        slot.Color = color;
        slot.Value = value;
        slot.Present = (byte)(present ? 1 : 0);
    }

    private static void Dash(ref DashSlotView slot, HudColor color) => Literal(ref slot, "—"u8, color, false);

    private static void Literal(ref DashSlotView slot, ReadOnlySpan<byte> text, HudColor color, bool present, float value = 0f)
    {
        Begin(ref slot, color, value, present);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.Add(text);
        line.CopyTo(slot.Text);
    }

    private static void Number(ref DashSlotView slot, float number, string format, ReadOnlySpan<byte> prefix, ReadOnlySpan<byte> suffix,
        HudColor color, float value, bool present)
    {
        Begin(ref slot, color, value, present);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.Add(prefix);
        line.AddFloat(number, format, Inv);
        line.Add(suffix);
        line.CopyTo(slot.Text);
    }

    private static void CheckpointCount(ref DashSlotView slot, in StageView stage)
    {
        Begin(ref slot, Dim, stage.Progress01, true);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.AddInt(stage.CheckpointsPassed, default, Inv);
        line.Add("/"u8);
        line.AddInt(stage.CheckpointCount, default, Inv);
        line.CopyTo(slot.Text);
    }

    /// <summary><c>m:ss.000</c>, minutes = ⌊s/60⌋ (<c>DashboardScreen.FormatTime</c>).</summary>
    private static void Time(ref DashSlotView slot, double seconds, HudColor color)
    {
        Begin(ref slot, color, (float)seconds, true);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        int minutes = (int)(seconds / 60d);
        line.AddInt(minutes, default, Inv);
        line.Add(":"u8);
        line.AddDouble(seconds - minutes * 60d, "00.000", Inv);
        line.CopyTo(slot.Text);
    }

    /// <summary><c>FormatMinutes</c> : « — » au-delà de 36 000 s.</summary>
    private static void Minutes(ref DashSlotView slot, float seconds)
    {
        if (seconds >= 36000f) { Dash(ref slot, White); return; }
        Begin(ref slot, White, seconds, true);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.AddInt((int)(seconds / 60f), default, Inv);
        line.Add(" min "u8);
        line.AddInt((int)(seconds % 60f), "00", Inv);
        line.Add(" s"u8);
        line.CopyTo(slot.Text);
    }

    private static void Signed(ref DashSlotView slot, double number, string format, ReadOnlySpan<byte> suffix, HudColor color)
    {
        Begin(ref slot, color, (float)number, true);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.AddDouble(number, format, Inv);
        line.Add(suffix);
        line.CopyTo(slot.Text);
    }

    /// <summary>Écart au meilleur : vert si ≤ 0, rouge sinon.</summary>
    private static void DeltaSlot(ref DashSlotView slot, in StageView stage, string format)
    {
        if (stage.Delta is { } delta) Signed(ref slot, delta, format, default, delta <= 0d ? Green : Red);
        else Dash(ref slot, White);
    }

    /// <summary>Prédit = meilleur + écart, seulement en course.</summary>
    private static void Predicted(ref DashSlotView slot, in StageView stage)
    {
        if (stage.Best is { } best && stage.Delta is { } delta && stage.IsRunning) Time(ref slot, best + delta, White);
        else Dash(ref slot, White);
    }

    private static void Gear(ref DashSlotView slot, int gear)
    {
        Begin(ref slot, White, gear, true);
        Span<byte> buffer = stackalloc byte[16];
        HudPublisher.Utf8Line line = new(buffer);
        if (gear < 0) line.Add("R"u8); else if (gear == 0) line.Add("N"u8); else line.AddInt(gear, default, Inv);
        line.CopyTo(slot.Text);
    }

    private static void Whole(ref DashSlotView slot, in DashboardView signals, DashboardSignalId id)
    {
        if (!signals.TryGet(id, out float value)) { Dash(ref slot, White); return; }
        Number(ref slot, (int)value, "0", default, default, White, value, true);
    }

    private void Liters(ref DashSlotView slot, float kg)
    {
        if (FuelDensityKgPerLiter > 0f) Number(ref slot, kg / FuelDensityKgPerLiter, "0.0", default, " L"u8, White, kg, true);
        else Dash(ref slot, White);
    }

    private static void Temperature(ref DashSlotView slot, in DashboardView signals, DashboardSignalId id)
    {
        if (!signals.TryGet(id, out float value)) { Dash(ref slot, White); return; }
        Number(ref slot, value, "0", default, "°"u8, White, value, true);
    }

    private static void RaceTemperature(ref DashSlotView slot, in DashboardView signals, DashboardSignalId id, ReadOnlySpan<byte> label)
    {
        bool present = signals.TryGet(id, out float value);
        Begin(ref slot, White, present ? value : 0f, present);
        Span<byte> buffer = stackalloc byte[16];
        HudPublisher.Utf8Line line = new(buffer);
        line.Add(label);
        if (present) { line.AddFloat(value, "0", Inv); line.Add("°"u8); } else line.Add("—"u8);
        line.CopyTo(slot.Text);
    }

    /// <summary>Jauge de température : texte <c>87°C</c>, fraction dans l'échelle, rouge à partir de l'alarme.</summary>
    private static void Gauge(ref DashSlotView slot, in DashboardView signals, DashboardSignalId id, float min, float max, float alarm)
    {
        if (!signals.TryGet(id, out float value)) { Dash(ref slot, White); return; }
        Number(ref slot, value, "0", default, "°C"u8, value >= alarm ? Red : White, Math.Clamp((value - min) / (max - min), 0f, 1f), true);
    }

    /// <summary>Niveau d'une aide réglable, « ON » pour une aide fixe active, « — » sinon, « OFF » coupée (<c>AidValue</c>).</summary>
    private static void Aid(ref DashSlotView slot, in DashboardView signals, DashboardSignalId level, DashboardSignalId active)
    {
        if (signals.TryGet(level, out float value)) { AidLevel(ref slot, value); return; }
        if (signals.IsAvailable(active)) Literal(ref slot, "ON"u8, White, true); else Dash(ref slot, White);
    }

    /// <summary>Niveau d'une aide pour l'écran AMG : « OFF », le niveau ou « — ».</summary>
    private static void Aid(ref DashSlotView slot, in DashboardView signals, DashboardSignalId level)
    {
        if (signals.TryGet(level, out float value)) AidLevel(ref slot, value); else Dash(ref slot, White);
    }

    private static void AidLevel(ref DashSlotView slot, float level)
    {
        if (level < 0.5f) Literal(ref slot, "OFF"u8, White, true, level);
        else Number(ref slot, (int)level, "0", default, default, White, level, true);
    }

    private static void AidSetup(ref DashSlotView slot, in DashboardView signals, DashboardSignalId level)
    {
        if (!signals.TryGet(level, out float value)) { Literal(ref slot, "fixe"u8, White, false, -1f); return; }
        if (value < 0.5f) Literal(ref slot, "coupé"u8, White, true);
        else Number(ref slot, (int)value, "0", "niveau "u8, default, White, 0f, true);
        slot.Value = Math.Clamp(value / 12f, 0f, 1f);
    }

    private static void Bias(ref DashSlotView slot, in DashboardView signals)
    {
        if (signals.TryGet(DashboardSignalId.BrakeBiasFrontPercent, out float percent)) Number(ref slot, percent, "0.0", default, default, White, percent, true);
        else Dash(ref slot, White);
    }

    private void EngineMap(ref DashSlotView slot, in DashboardView signals, bool shortText)
    {
        if (!signals.TryGet(DashboardSignalId.EngineMap, out float map))
        {
            if (shortText) Dash(ref slot, White); else Literal(ref slot, "fixe"u8, White, false);
            return;
        }
        int index = (int)map;
        string name = index >= 1 && index <= _limits.EngineMapNames.Count ? _limits.EngineMapNames[index - 1] : "";
        Begin(ref slot, White, map, true);
        Span<byte> buffer = stackalloc byte[32];
        HudPublisher.Utf8Line line = new(buffer);
        line.AddInt(index, default, Inv);
        if (!shortText && name.Length > 0) { line.Add(" · "u8); line.AddString(name); }
        line.CopyTo(slot.Text);
    }

    private float EngineMapFraction(in DashboardView signals) => signals.TryGet(DashboardSignalId.EngineMap, out float map) && _limits.EngineMapNames.Count > 1
        ? (map - 1f) / (_limits.EngineMapNames.Count - 1) : -1f;
}
