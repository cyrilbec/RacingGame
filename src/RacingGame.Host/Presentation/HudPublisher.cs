using RacingGame.Host.Features;
using System.Globalization;
using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Plan 68 : textes, couleurs et libellés du HUD (vitesse, régime, rapport, chrono, volant, essence, pneus, météo, rejeu), transcrits de
/// <c>MinimalHud</c> et <c>ReplayController</c> du client Godot. Aucune allocation : tampons de pile et UTF-8 littéral.
/// </summary>
internal sealed class HudPublisher : IHostFeature
{
    public string Name => "hud";

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static ReadOnlySpan<byte> HelpReplay => "Espace pause · Page haut / bas vitesse · Retour arrière : début · Échap : options"u8;
    private static ReadOnlySpan<byte> AwaitingStartText => " Appuyez sur Espace pour lancer la lecture."u8;

    /// <summary>Densité du carburant (kg/L) de la ligne d'essence ; défaut de l'hôte.</summary>
    internal float FuelDensityKgPerLiter { get; set; } = 0.745f;
    /// <summary>Durée du rejeu (s) et message du verdict de lecture, affichés par le bandeau de rejeu.</summary>
    internal double ReplayDurationSeconds { get; set; }
    internal string ReplayVerdictMessage { get; set; } = "";
    /// <summary>Textes de la course, publiés dans <c>FrameView.Race</c>.</summary>
    internal RaceHudComposer? RaceHud { get; set; }
    /// <summary>Tour du classement affiché (option <c>hud.standings</c>).</summary>
    internal bool StandingsVisible { get; set; } = true;
    /// <summary>Source de l'option <c>hud.standings</c> (profil actif), relue à chaque image ; null : toujours affichée.</summary>
    internal Func<bool>? StandingsEnabled { get; set; }


    public void Publish(in FrameContext context, ref FrameView view)
    {
        ref HudView hud = ref view.Hud;
        PublishDriving(in view, ref hud);
        PublishStage(in view, ref hud);
        PublishFuel(in view, ref hud);
        PublishSteering(in view, ref hud);
        PublishTires(in view, ref hud);
        PublishWeather(in view, ref hud);
        PublishReplay(in context, in view, ref hud);
        PublishRace(in context, ref view.Race);
    }

    private void PublishRace(in FrameContext context, ref RaceHudView race)
    {
        race = default;
        RaceHudComposer? composer = RaceHud;
        if (composer is null) return;
        if (StandingsEnabled is not null) StandingsVisible = StandingsEnabled();
        composer.Compose(context.Latest.Race, StandingsVisible);
        if (context.ReplayActive || !composer.Visible) return;
        race.Visible = 1;
        race.LightsVisible = composer.LightsVisible ? (byte)1 : (byte)0;
        race.LightsOn = (byte)composer.LightsOn;
        composer.Position.CopyTo(race.Position);
        composer.Lap.CopyTo(race.Lap);
        composer.GapAhead.CopyTo(race.GapAhead);
        composer.Penalty.CopyTo(race.Penalty);
        composer.Banner.CopyTo(race.Banner);
        race.BannerColor = composer.BannerColor;
        race.BannerVisible = composer.BannerVisible ? (byte)1 : (byte)0;
        race.StandingsVisible = composer.StandingsVisible ? (byte)1 : (byte)0;
        race.StandingsCount = (byte)composer.StandingsCount;
        race.StandingsHighlight = composer.StandingsHighlight;
        int lines = Math.Min(composer.StandingsCount, RaceHudComposer.MaxStandingLines);
        for (int i = 0; i < lines; i++) composer.StandingsLine(i).CopyTo(race.StandingsLines[i]);
    }

    private static void PublishDriving(in FrameView view, ref HudView hud)
    {
        Span<byte> scratch = stackalloc byte[32];
        Utf8Line line = new(scratch);
        line.AddFloat(MathF.Round(view.Dynamics.SpeedMps * 3.6f), "000", Inv);
        line.Add(" km/h"u8);
        line.CopyTo(hud.Speed);

        line.Clear();
        line.Add("RPM  "u8);
        line.AddFloat(MathF.Round(view.Dynamics.EngineRpm), "0000", Inv);
        line.CopyTo(hud.Rpm);

        line.Clear();
        line.Add("GEAR  "u8);
        int gear = view.Dynamics.Gear;
        if (gear == -1) line.Add("R"u8);
        else if (gear == 0) line.Add("N"u8);
        else line.AddInt(gear, default, Inv);
        line.CopyTo(hud.Gear);
    }

    private static void PublishStage(in FrameView view, ref HudView hud)
    {
        ref readonly StageView stage = ref view.Stage;
        Span<byte> scratch = stackalloc byte[96];
        Utf8Line line = new(scratch);
        if (stage.IsFinished)
        {
            line.Add("ARRIVÉE  "u8);
            line.AddTime(stage.ElapsedSeconds);
            line.Add("  •  meilleur "u8);
            line.AddTime(stage.Best ?? stage.ElapsedSeconds);
        }
        else if (stage.IsRunning)
        {
            line.Add("CHRONO  "u8);
            line.AddTime(stage.ElapsedSeconds);
            line.Add("  •  "u8);
            line.AddFloat(stage.Progress01 * 100f, "0", Inv);
            line.Add("%  •  "u8);
            line.AddInt(stage.CheckpointsPassed, default, Inv);
            line.Add("/"u8);
            line.AddInt(stage.CheckpointCount, default, Inv);
            line.Add(" CP"u8);
        }
        else line.Add("SPÉCIALE  Rejoindre le départ"u8);
        line.CopyTo(hud.Stage);
    }

    private void PublishFuel(in FrameView view, ref HudView hud)
    {
        hud.Fuel = default;
        hud.FuelColor = ToColor(0.80f, 0.83f, 0.82f);
        if (!view.Dashboard.TryGet(DashboardSignalId.FuelKg, out float kg)) return;
        Span<byte> scratch = stackalloc byte[32];
        Utf8Line line = new(scratch);
        line.Add("ESSENCE  "u8);
        line.AddFloat(MathF.Max(0f, kg) / MathF.Max(FuelDensityKgPerLiter, 0.1f), "0", Inv);
        line.Add(" L"u8);
        line.CopyTo(hud.Fuel);
        bool low = view.Dashboard.TryGet(DashboardSignalId.LowFuel, out float lowFlag) && lowFlag > 0.5f;
        if (low) hud.FuelColor = ToColor(1f, 0.55f, 0.15f);
    }

    private static void PublishSteering(in FrameView view, ref HudView hud)
    {
        float wheelRad = view.Inputs.SteeringWheelRadians;
        float roadRad = 0.5f * (view.Wheels[0].SteerRadians + view.Wheels[1].SteerRadians);
        float lockRad = view.SteeringLockRad;
        hud.SteeringFraction = lockRad > 0f && float.IsFinite(wheelRad) ? Math.Clamp(wheelRad / lockRad, -1f, 1f) : 0f;

        float wheel = float.IsFinite(wheelRad) ? MathF.Round(wheelRad * 180f / MathF.PI) : 0f;
        float road = float.IsFinite(roadRad) ? MathF.Round(roadRad * 1800f / MathF.PI) / 10f : 0f;
        Span<byte> scratch = stackalloc byte[48];
        Utf8Line line = new(scratch);
        line.Add("VOLANT "u8);
        line.AddFloat(MathF.Abs(wheel), "0", Fr);
        line.Add("°"u8);
        line.AddSide(wheel);
        line.CopyTo(hud.Steering);

        line.Clear();
        line.Add("ROUES "u8);
        line.AddFloat(MathF.Abs(road), "0.0", Fr);
        line.Add("°"u8);
        line.AddSide(road);
        line.CopyTo(hud.RoadWheels);
    }

    private static void PublishTires(in FrameView view, ref HudView hud)
    {
        ref readonly TyresView tyres = ref view.Tyres;
        bool hasMeans = (tyres.Presence & 1) != 0, hasCells = (tyres.Presence & (1 << 4)) != 0;
        Vector4 window = tyres.OptimalTemperatureC;
        bool frontValid = hasCells && float.IsFinite(window.X) && float.IsFinite(window.Y) && window.X < window.Y;
        bool rearValid = hasCells && float.IsFinite(window.Z) && float.IsFinite(window.W) && window.Z < window.W;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2;
            bool valid = front ? frontValid : rearValid;
            float min = valid ? (front ? window.X : window.Z) : float.NaN;
            float max = valid ? (front ? window.Y : window.W) : float.NaN;
            for (int lane = 0; lane < HudView.BandsPerTire; lane++)
            {
                float band = hasCells ? MaximumBandTemperatureC(in tyres.Cells, wheel, lane) : float.NaN;
                hud.TireBands[wheel * HudView.BandsPerTire + lane] = valid && float.IsFinite(band)
                    ? TireTemperatureColor(band, min, max) : ToColor(0.30f, 0.32f, 0.34f);
            }
            float mean = hasMeans ? tyres.TemperatureC[wheel] : float.NaN;
            hud.TireTiles[wheel] = valid && float.IsFinite(mean) ? TireTemperatureColor(mean, min, max) : ToColor(0.67f, 0.69f, 0.70f);
        }
    }

    private const int Sectors = 8, CellsPerWheel = HudView.BandsPerTire * Sectors;

    /// <summary>Maximum de la température de bande de roulement, indépendant de la rotation ; NaN si une cellule n'est pas finie.</summary>
    private static float MaximumBandTemperatureC(in TireCells96 cells, int wheel, int lane)
    {
        int start = wheel * CellsPerWheel + lane * Sectors;
        float maximum = float.NegativeInfinity;
        for (int sector = 0; sector < Sectors; sector++)
        {
            float temperature = cells[start + sector].X;
            if (!float.IsFinite(temperature)) return float.NaN;
            maximum = MathF.Max(maximum, temperature);
        }
        return maximum;
    }

    private static HudColor TireTemperatureColor(float temperature, float minimum, float maximum)
    {
        Vector3 blue = new(0.24f, 0.53f, 0.93f), green = new(0.30f, 0.90f, 0.46f), red = new(0.96f, 0.25f, 0.18f);
        float transition = MathF.Max((maximum - minimum) * 0.7f, 12f);
        Vector3 color;
        if (temperature < minimum) color = Vector3.Lerp(blue, green, Math.Clamp((temperature - (minimum - transition)) / transition, 0f, 1f));
        else if (temperature > maximum) color = Vector3.Lerp(green, red, Math.Clamp((temperature - maximum) / transition, 0f, 1f));
        else color = green;
        return ToColor(color.X, color.Y, color.Z);
    }

    private static HudColor ToColor(float r, float g, float b) => new() { R = Channel(r), G = Channel(g), B = Channel(b), A = 255 };

    private static byte Channel(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

    private static void PublishWeather(in FrameView view, ref HudView hud)
    {
        ref readonly WeatherView weather = ref view.Weather;
        hud.Weather = default;
        hud.WeatherVisible = (byte)(weather.HudVisible != 0 ? 1 : 0);
        if (weather.HudVisible == 0) return;
        Span<byte> scratch = stackalloc byte[96];
        Utf8Line line = new(scratch);
        line.Add("PLUIE "u8);
        line.AddFloat(Math.Clamp(weather.HudIntensityPercent, 0f, 100f), "0", Inv);
        line.Add("% "u8);
        line.Add((HostRainTrend)weather.HudTrend switch { HostRainTrend.Rising => "↗"u8, HostRainTrend.Falling => "↘"u8, _ => "→"u8 });
        line.Add(" · "u8);
        line.Add((HostWaterLevel)weather.HudWaterLevel switch
        {
            HostWaterLevel.Dry => "Sec"u8, HostWaterLevel.Damp => "Humide"u8, HostWaterLevel.Wet => "Mouillé"u8, _ => "Détrempé"u8
        });
        line.Add(" · "u8);
        ReadOnlySpan<byte> compound = weather.TireCompound;
        int end = compound.IndexOf((byte)0);
        if (end < 0) end = compound.Length;
        if (end == 0) line.Add("pneus par défaut"u8);
        else line.Add(compound[..end]);
        line.CopyTo(hud.Weather);
    }

    private void PublishReplay(in FrameContext context, in FrameView view, ref HudView hud)
    {
        hud.ReplayStatus = default;
        hud.ReplayWarning = default;
        hud.ReplayHelp = default;
        hud.ReplayEnded = 0;
        if (!context.ReplayActive) return;
        ref readonly ReplayView replay = ref view.Replay;
        Span<byte> scratch = stackalloc byte[128];
        Utf8Line line = new(scratch);
        line.Add("REJEU · "u8);
        line.Add(replay.Ended != 0 ? "TERMINÉ"u8 : replay.UserPaused != 0 ? "PAUSE"u8 : "LECTURE"u8);
        line.Add(" · ×"u8);
        line.AddDouble(replay.TimeScale, "0.##", Inv);
        line.Add(" · "u8);
        line.AddClock(replay.SimulationSeconds);
        line.Add(" / "u8);
        line.AddClock(ReplayDurationSeconds);
        line.CopyTo(hud.ReplayStatus);

        line.Clear();
        line.AddString(ReplayVerdictMessage);
        if (replay.AwaitingStart != 0) line.Add(AwaitingStartText);
        line.CopyTo(hud.ReplayWarning);

        line.Clear();
        line.Add(HelpReplay);
        line.CopyTo(hud.ReplayHelp);
        hud.ReplayEnded = (byte)(replay.Ended != 0 ? 1 : 0);
    }

    /// <summary>Ligne UTF-8 construite dans un tampon de pile, copiée tronquée sur une frontière de caractère.</summary>
    internal ref struct Utf8Line
    {
        private readonly Span<byte> _buffer;
        private int _length;

        public Utf8Line(Span<byte> buffer)
        {
            _buffer = buffer;
            _length = 0;
        }

        public void Clear() => _length = 0;

        public readonly int Length => _length;

        /// <summary>Ajoute <paramref name="text"/> en UTF-8 (tronqué à la place restante), sans allocation.</summary>
        public void AddChars(ReadOnlySpan<char> text)
        {
            System.Text.Encoding.UTF8.TryGetBytes(text, _buffer[_length..], out int written);
            _length += written;
        }

        public void Add(ReadOnlySpan<byte> utf8)
        {
            int count = Math.Min(utf8.Length, _buffer.Length - _length);
            utf8[..count].CopyTo(_buffer[_length..]);
            _length += count;
        }

        public void AddString(string? text)
        {
            if (string.IsNullOrEmpty(text)) return;
            System.Text.Encoding.UTF8.TryGetBytes(text, _buffer[_length..], out int written);
            _length += written;
        }

        public void AddInt(int value, ReadOnlySpan<char> format, IFormatProvider provider)
        {
            if (value.TryFormat(_buffer[_length..], out int written, format, provider)) _length += written;
        }

        public void AddFloat(float value, ReadOnlySpan<char> format, IFormatProvider provider)
        {
            if (value.TryFormat(_buffer[_length..], out int written, format, provider)) _length += written;
        }

        public void AddDouble(double value, ReadOnlySpan<char> format, IFormatProvider provider)
        {
            if (value.TryFormat(_buffer[_length..], out int written, format, provider)) _length += written;
        }

        /// <summary><c>mm:ss.ss</c>, minutes = ⌊s/60⌋ (format d'origine, y compris ses arrondis).</summary>
        public void AddTime(double seconds)
        {
            AddInt((int)(seconds / 60), "00", Inv);
            Add(":"u8);
            AddDouble(seconds % 60, "00.00", Inv);
        }

        /// <summary><c>m:ss.s</c> du bandeau de rejeu.</summary>
        public void AddClock(double seconds)
        {
            AddInt((int)(seconds / 60), default, Inv);
            Add(":"u8);
            AddDouble(seconds % 60, "00.0", Inv);
        }

        public void AddSide(float value) => Add(value > 0f ? " G"u8 : value < 0f ? " D"u8 : default);

        /// <summary>Copie dans <paramref name="target"/> (terminé par 0), tronquée à capacité − 1 octets sur une frontière de caractère.</summary>
        public readonly void CopyTo(Span<byte> target)
        {
            target.Clear();
            int length = Math.Min(_length, target.Length - 1);
            while (length > 0 && length < _length && (_buffer[length] & 0xC0) == 0x80) length--;
            _buffer[..length].CopyTo(target);
        }
    }
}
