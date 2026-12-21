using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using System.Globalization;

namespace RacingGame.Host;

/// <summary>
/// Prompt 05 du plan 137 : compose les textes du HUD de course (position, tour, écarts, pénalités, bandeau, feux, tour du classement) à partir
/// du <see cref="RaceStatus"/> de la session. Tampons UTF-8 fixes alloués à la construction, aucune allocation par composition, nombres au
/// format français avec la virgule décimale écrite explicitement. Leur publication dans <c>FrameView</c> vient avec le prompt 06.
/// </summary>
internal sealed class RaceHudComposer
{
    /// <summary>Lignes du classement affichées.</summary>
    public const int MaxStandingLines = 10;
    private const int NameWidth = 14;
    private const int BannerSeconds = 3;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly IReadOnlyList<VehicleInfo> _opponents;
    private readonly int _stepsPerSecond;
    private readonly byte[] _position = new byte[16], _lap = new byte[16], _gapAhead = new byte[32], _penalty = new byte[64], _banner = new byte[64];
    private readonly byte[][] _lines = new byte[MaxStandingLines][];

    public RaceHudComposer(IReadOnlyList<VehicleInfo> opponents, int stepsPerSecond)
    {
        _opponents = opponents;
        _stepsPerSecond = Math.Max(1, stepsPerSecond);
        for (int i = 0; i < _lines.Length; i++) _lines[i] = new byte[32];
    }

    /// <summary>Course en cours (<see cref="RaceStatus.Active"/>).</summary>
    public bool Visible { get; private set; }
    public bool LightsVisible { get; private set; }
    public int LightsOn { get; private set; }
    public bool BannerVisible { get; private set; }
    public HudColor BannerColor { get; private set; }
    public bool StandingsVisible { get; private set; }
    public int StandingsCount { get; private set; }
    /// <summary>Indice de la ligne du joueur, 255 si absente.</summary>
    public byte StandingsHighlight { get; private set; } = 255;

    public ReadOnlySpan<byte> Position => _position;
    public ReadOnlySpan<byte> Lap => _lap;
    public ReadOnlySpan<byte> GapAhead => _gapAhead;
    public ReadOnlySpan<byte> Penalty => _penalty;
    public ReadOnlySpan<byte> Banner => _banner;
    public ReadOnlySpan<byte> StandingsLine(int index) => _lines[index];

    private static HudColor Rgb(byte r, byte g, byte b) => new() { R = r, G = g, B = b, A = 255 };

    /// <summary>Recompose tous les textes ; <paramref name="standingsEnabled"/> : option « hud.standings ».</summary>
    public void Compose(in RaceStatus status, bool standingsEnabled)
    {
        Array.Clear(_position); Array.Clear(_lap); Array.Clear(_gapAhead); Array.Clear(_penalty); Array.Clear(_banner);
        for (int i = 0; i < _lines.Length; i++) Array.Clear(_lines[i]);
        BannerVisible = false;
        StandingsVisible = false;
        StandingsCount = 0;
        StandingsHighlight = 255;
        LightsOn = 0;
        LightsVisible = false;
        Visible = status.Active && status.Phase != RacePhase.Free;
        if (!Visible) return;

        bool beforeStart = status.Phase is RacePhase.Grid or RacePhase.Lights;
        LightsVisible = beforeStart;
        LightsOn = beforeStart ? Math.Clamp((int)status.LightsOn, 0, 5) : 0;

        ReadOnlySpan<StandingsEntry> entries = status.Entries;
        int count = Math.Min((int)status.Count, entries.Length);
        int playerIndex = -1;
        for (int i = 0; i < count; i++)
            if (entries[i].Participant == 0) { playerIndex = i; break; }

        Span<byte> scratch = stackalloc byte[96];
        HudPublisher.Utf8Line line = new(scratch);
        if (playerIndex >= 0)
        {
            StandingsEntry player = entries[playerIndex];
            PublishPosition(ref line, in player, count);
            PublishLap(ref line, in status, in player);
            if (!beforeStart) PublishGap(ref line, in player);
            PublishPenalty(ref line, in player);
            PublishBanner(ref line, in status, in player, beforeStart);
        }
        PublishStandings(ref line, in status, entries, count, playerIndex, standingsEnabled);
    }

    private void PublishPosition(ref HudPublisher.Utf8Line line, in StandingsEntry player, int count)
    {
        line.Clear();
        line.Add("P"u8);
        line.AddInt(player.Position, default, Inv);
        line.Add("/"u8);
        line.AddInt(count, default, Inv);
        line.CopyTo(_position);
    }

    private void PublishLap(ref HudPublisher.Utf8Line line, in RaceStatus status, in StandingsEntry player)
    {
        line.Clear();
        if (status.PlayerFinishOrder > 0) line.Add("Arrivée"u8);
        else
        {
            line.Add("Tour "u8);
            line.AddInt(Math.Min(player.LapsCompleted + 1, status.TotalLaps), default, Inv);
            line.Add("/"u8);
            line.AddInt(status.TotalLaps, default, Inv);
        }
        line.CopyTo(_lap);
    }

    private void PublishGap(ref HudPublisher.Utf8Line line, in StandingsEntry player)
    {
        if (player.Position <= 1) return;
        line.Clear();
        if (player.GapAheadLaps > 0)
        {
            line.Add("Devant +"u8);
            AddLaps(ref line, player.GapAheadLaps);
        }
        else if (player.GapAheadMs > 0)
        {
            line.Add("Devant +"u8);
            AddSeconds(ref line, player.GapAheadMs);
        }
        else return;
        line.CopyTo(_gapAhead);
    }

    private void PublishPenalty(ref HudPublisher.Utf8Line line, in StandingsEntry player)
    {
        int limits = player.Warnings % 3;
        if (player.PenaltyMs <= 0 && limits == 0) return;
        line.Clear();
        if (player.PenaltyMs > 0)
        {
            line.Add("Pénalités +"u8);
            line.AddInt(player.PenaltyMs / 1000, default, Inv);
            line.Add(" s"u8);
        }
        if (limits > 0)
        {
            if (player.PenaltyMs > 0) line.Add(" · "u8);
            line.Add("limites "u8);
            line.AddInt(limits, default, Inv);
            line.Add("/3"u8);
        }
        line.CopyTo(_penalty);
    }

    private void PublishBanner(ref HudPublisher.Utf8Line line, in RaceStatus status, in StandingsEntry player, bool beforeStart)
    {
        if (beforeStart) return;
        long window = (long)BannerSeconds * _stepsPerSecond;
        line.Clear();
        HudColor color;
        if (status.PlayerFinishOrder > 0)
        {
            line.Add("ARRIVÉE — P"u8);
            line.AddInt(status.Phase == RacePhase.Finished ? player.Position : status.PlayerFinishOrder, default, Inv);
            color = Rgb(255, 255, 255);
        }
        else if (status.LastPenaltyKind != 0 && status.LastPenaltyStep >= 0 && status.Step - status.LastPenaltyStep < window)
        {
            line.Add(status.LastPenaltyKind == 1 ? "PÉNALITÉ +5 s — départ anticipé"u8 : "PÉNALITÉ +5 s — limites de piste"u8);
            color = Rgb(255, 40, 40);
        }
        else if (player.Warnings > 0 && status.LastWarningStep >= 0 && status.Step - status.LastWarningStep < window)
        {
            line.Add("LIMITES DE PISTE — AVERTISSEMENT "u8);
            line.AddInt((player.Warnings - 1) % 3 + 1, default, Inv);
            line.Add("/3"u8);
            color = Rgb(255, 150, 30);
        }
        else if ((status.LocalFlags & (byte)RaceFlags.Chequered) != 0) { line.Add("DRAPEAU À DAMIER"u8); color = Rgb(255, 255, 255); }
        else if ((status.LocalFlags & (byte)RaceFlags.Blue) != 0) { line.Add("DRAPEAU BLEU"u8); color = Rgb(60, 130, 255); }
        else if ((status.LocalFlags & (byte)RaceFlags.Yellow) != 0) { line.Add("DRAPEAU JAUNE"u8); color = Rgb(255, 220, 40); }
        else if ((status.LocalFlags & (byte)RaceFlags.Green) != 0) { line.Add("DRAPEAU VERT"u8); color = Rgb(60, 200, 80); }
        else return;
        line.CopyTo(_banner);
        BannerColor = color;
        BannerVisible = true;
    }

    private void PublishStandings(ref HudPublisher.Utf8Line line, in RaceStatus status, ReadOnlySpan<StandingsEntry> entries, int count,
        int playerIndex, bool enabled)
    {
        if (!enabled || count == 0) return;
        int shown = Math.Min(count, MaxStandingLines);
        for (int row = 0; row < shown; row++)
        {
            int index = row == MaxStandingLines - 1 && playerIndex >= MaxStandingLines ? playerIndex : row;
            ref readonly StandingsEntry entry = ref entries[index];
            line.Clear();
            if (entry.Position < 10) line.Add(" "u8);
            line.AddInt(entry.Position, default, Inv);
            line.Add(" "u8);
            AddName(ref line, entry.Participant);
            line.Add(" "u8);
            if (entry.Position <= 1) line.Add("Tête"u8);
            else if (entry.GapLeaderLaps > 0)
            {
                line.Add("+"u8);
                AddLaps(ref line, entry.GapLeaderLaps);
            }
            else
            {
                line.Add("+"u8);
                AddSeconds(ref line, entry.GapLeaderMs);
            }
            line.CopyTo(_lines[row]);
            if (index == playerIndex) StandingsHighlight = (byte)row;
        }
        StandingsCount = shown;
        StandingsVisible = true;
    }

    private void AddName(ref HudPublisher.Utf8Line line, int participant)
    {
        int start = line.Length;
        int chars;
        if (participant == 0)
        {
            line.Add("Vous"u8);
            chars = 4;
        }
        else if ((uint)(participant - 1) < (uint)_opponents.Count && _opponents[participant - 1].DisplayName is { Length: > 0 } name)
        {
            ReadOnlySpan<char> text = name.AsSpan(0, Math.Min(NameWidth, name.Length));
            line.AddChars(text);
            chars = text.Length;
        }
        else
        {
            line.Add("IA "u8);
            line.AddInt(participant, default, Inv);
            chars = line.Length - start;
        }
        for (; chars < NameWidth; chars++) line.Add(" "u8);
    }

    private static void AddLaps(ref HudPublisher.Utf8Line line, int laps)
    {
        line.AddInt(laps, default, Inv);
        line.Add(laps == 1 ? " tour"u8 : " tours"u8);
    }

    /// <summary>« 12,3 s » : dixièmes arrondis, virgule écrite explicitement.</summary>
    private static void AddSeconds(ref HudPublisher.Utf8Line line, int milliseconds)
    {
        int tenths = (Math.Max(milliseconds, 0) + 50) / 100;
        line.AddInt(tenths / 10, default, Inv);
        line.Add(","u8);
        line.AddInt(tenths % 10, default, Inv);
        line.Add(" s"u8);
    }
}
