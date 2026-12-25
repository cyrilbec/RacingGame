using System.Buffers;
using System.Text.Json;
using RacingGame.AI;
using RacingGame.AI.Limit;

namespace RacingGame.Harness;

/// <summary>
/// Relevé de l'apprentissage d'un couple, lu par la page de <c>tools/ai_learning</c> : <c>course.json</c> (tracé), <c>journal.txt</c> et un fichier par génération, <c>e&lt;étape&gt;-a&lt;graine&gt;-g&lt;numéro&gt;.json</c>.
/// Les nombres sont des entiers (cm, cm/s, ms, millièmes) et les trajectoires des écarts d'un relevé au suivant, pour rester sous une dizaine de mégaoctets par couple.
/// Un échec d'écriture arrête le relevé, jamais le calcul.
/// </summary>
public sealed class AiLimitTrace(string directory, Action<string>? log = null)
{
    public const int SchemaVersion = 1;
    public const string CourseFile = "course.json", JournalFile = "journal.txt", EndPrefix = "fin : ";
    private bool _failed;

    /// <summary>Ouvre le relevé. Un couple qui repart de zéro efface les générations de l'apprentissage précédent ; une reprise les garde, avec le journal de son état.</summary>
    public void Begin(AiLimitState? resumed) => Guard(() =>
    {
        Directory.CreateDirectory(directory);
        if (resumed is null) foreach (string file in Directory.GetFiles(directory, "e?-a?-g???.json")) File.Delete(file);
        File.WriteAllLines(Path.Combine(directory, JournalFile), resumed?.Journal ?? []);
    });

    /// <summary>Une ligne du journal du couple, dans un fichier à part : la page ne touche pas à l'état d'un calcul en cours.</summary>
    public void Journal(string text) => Guard(() => File.AppendAllText(Path.Combine(directory, JournalFile), text + Environment.NewLine));

    /// <summary>Le calcul du couple est fini.</summary>
    public void End(string reason) => Journal($"{EndPrefix}{reason}");

    public void WriteCourse(DrivableCorridor corridor, LimitCorridor options) => Guard(() => Write(CourseFile, w =>
    {
        int n = corridor.Count;
        w.WriteNumber("schema", SchemaVersion);
        w.WriteNumber("nodes", n);
        w.WriteNumber("spacingMeters", corridor.SpacingMeters);
        w.WriteNumber("lengthMeters", corridor.LengthMeters);
        w.WriteNumber("curbMeters", options.MaxCurbHeightMeters);
        Numbers(w, "x", n, i => Centi(corridor.Centre(i).X));
        Numbers(w, "y", n, i => Centi(corridor.Centre(i).Y));
        Numbers(w, "rightX", n, i => Milli(corridor.Right(i).X));
        Numbers(w, "rightY", n, i => Milli(corridor.Right(i).Y));
        Numbers(w, "lower", n, i => Centi(corridor.LowerOffset(i)));
        Numbers(w, "upper", n, i => Centi(corridor.UpperOffset(i)));
    }));

    public void WriteGeneration(int step, int attempt, AiLimitRefineRequest request, LimitRefineGeneration g) => Guard(() => Write($"e{step}-a{attempt}-g{g.Generation:D3}.json", w =>
    {
        w.WriteNumber("schema", SchemaVersion);
        w.WriteNumber("step", step);
        w.WriteNumber("attempt", attempt);
        w.WriteNumber("generation", g.Generation);
        w.WriteNumber("generations", request.Generations);
        w.WriteNumber("laps", request.Laps);
        w.WriteNumber("sampleSeconds", LimitRefiner.TraceSeconds);
        w.WriteNumber("lineSpreadMeters", request.LineSpreadMeters * g.Shrink);
        w.WriteNumber("speedSpread", request.SpeedSpread * g.Shrink);
        w.WriteNumber("brakeSpread", request.BrakeSpread * g.Shrink);
        Score(w, "bestScore", g.BestScore);
        Tuning(w, "centre", g.Centre);
        Tuning(w, "best", g.Best);
        Numbers(w, "winners", g.Winners.Length, z => g.Winners[z]);
        w.WriteStartArray("trials");
        foreach (LimitRefineTrial t in g.Trials)
        {
            w.WriteStartObject();
            Score(w, "score", t.Score);
            w.WriteString("lost", t.Lost ? t.LossReason : null);
            w.WriteNumber("lossZone", t.LossZone);
            w.WriteNumber("contacts", t.Contacts);
            w.WriteNumber("offences", t.Offences);
            w.WriteNumber("lap", t.Lap);
            Numbers(w, "zoneCost", t.ZoneCost.Length, z => double.IsFinite(t.ZoneCost[z]) ? Milli(t.ZoneCost[z]) : -1);
            Deltas(w, "x", t.Path, p => p.X);
            Deltas(w, "y", t.Path, p => p.Y);
            Numbers(w, "speed", t.Path.Length, i => Centi(t.Path[i].Speed));
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }));

    private static int Centi(double value) => (int)Math.Round(value * 100);
    private static int Milli(double value) => (int)Math.Round(value * 1000);

    private static void Score(Utf8JsonWriter w, string name, double value)
    {
        if (double.IsFinite(value)) w.WriteNumber(name, Math.Round(value, 4)); else w.WriteNull(name);
    }

    private static void Tuning(Utf8JsonWriter w, string name, LimitTuning t)
    {
        w.WriteStartObject(name);
        Numbers(w, "offsets", t.OffsetsMeters.Length, i => Centi(t.OffsetsMeters[i]));
        Numbers(w, "speed", t.SpeedScale.Length, i => Milli(t.SpeedScale[i]));
        Numbers(w, "brake", t.BrakeScale.Length, i => Milli(t.BrakeScale[i]));
        w.WriteEndObject();
    }

    private static void Numbers(Utf8JsonWriter w, string name, int count, Func<int, int> value)
    {
        w.WriteStartArray(name);
        for (int i = 0; i < count; i++) w.WriteNumberValue(value(i));
        w.WriteEndArray();
    }

    /// <summary>Premier relevé, puis écarts : la somme rend chaque valeur au centimètre, sans dérive.</summary>
    private static void Deltas(Utf8JsonWriter w, string name, LimitTracePoint[] path, Func<LimitTracePoint, float> value)
    {
        int last = 0;
        Numbers(w, name, path.Length, i => { int now = Centi(value(path[i])), step = now - last; last = now; return step; });
    }

    /// <summary>Fichier temporaire puis renommage : la page, qui lit pendant le calcul, ne voit jamais un fichier à moitié écrit.</summary>
    private void Write(string name, Action<Utf8JsonWriter> body)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            body(writer);
            writer.WriteEndObject();
        }
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name), temporary = $"{path}.{Environment.ProcessId}.tmp";
        File.WriteAllBytes(temporary, buffer.WrittenSpan);
        FileReplacer.Replace(temporary, path);
    }

    private void Guard(Action write)
    {
        if (_failed) return;
        try { write(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _failed = true;
            log?.Invoke($"{Path.GetFileName(directory)} : relevé de l'apprentissage arrêté ({ex.Message}), le calcul continue");
        }
    }
}
