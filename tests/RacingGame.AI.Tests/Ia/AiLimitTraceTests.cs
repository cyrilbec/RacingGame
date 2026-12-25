using System.Text.Json;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Relevé de l'apprentissage lu par <c>tools/ai_learning</c>, et remplacement d'un fichier tenu par un lecteur.</summary>
public sealed class AiLimitTraceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("rg-trace-").FullName;
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static LimitRefineGeneration Generation(int number)
    {
        LimitTuning tuning = LimitTuning.Of([.5f, -1.25f]);
        LimitRefineTrial valid = new(100.1234, false, null, -1, 0, 1, [50.5, double.NaN], 1, [new(1.004f, 2f, 10f), new(3.5f, 1f, 12.5f), new(3.5f, -4f, 13f)]);
        LimitRefineTrial lost = new(double.PositiveInfinity, true, "offline", 1, 2, 0, [double.NaN, 10], 2, []);
        return new LimitRefineGeneration(number, .5f, 100.1234, tuning, tuning, [0, -1], [valid, lost]);
    }

    private static readonly AiLimitRefineRequest Request = new(LimitTuning.Of([0f, 0f]), default, .08f, 0f, 40, 3, .2f, .015f, .06f, 1, true);

    [Fact(DisplayName = "Relevé d'apprentissage : essais, pertes et trajectoires relus au centimètre")]
    public void Generation_reads_back()
    {
        AiLimitTrace trace = new(_directory);
        trace.Begin(null);
        trace.WriteGeneration(2, 0, Request, Generation(7));
        using JsonDocument json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_directory, "e2-a0-g007.json")));
        JsonElement root = json.RootElement, trials = root.GetProperty("trials");
        Assert.Equal(.1, root.GetProperty("lineSpreadMeters").GetDouble(), 6);
        int[] offsets = Ints(root.GetProperty("centre"), "offsets"), winners = Ints(root, "winners"), cost = Ints(trials[0], "zoneCost"), steps = Ints(trials[0], "x");
        Assert.Equal([50, -125], offsets);
        Assert.Equal([0, -1], winners);
        Assert.Equal([50500, -1], cost);
        Assert.Equal([100, 250, 0], steps);
        Assert.Equal(("offline", 1, JsonValueKind.Null), (trials[1].GetProperty("lost").GetString(), trials[1].GetProperty("lossZone").GetInt32(), trials[1].GetProperty("score").ValueKind));
    }

    private static int[] Ints(JsonElement parent, string name) => [.. parent.GetProperty(name).EnumerateArray().Select(v => v.GetInt32())];

    [Fact(DisplayName = "Relevé d'apprentissage : une reprise garde les générations, un départ de zéro les efface")]
    public void Restart_clears_and_resume_keeps()
    {
        string file = Path.Combine(_directory, "e2-a0-g000.json"), journal = Path.Combine(_directory, AiLimitTrace.JournalFile);
        AiLimitTrace trace = new(_directory);
        trace.Begin(null);
        trace.WriteGeneration(2, 0, Request, Generation(0));
        trace.Begin(new AiLimitState { Revisions = LimitRevisions.Current, PhysicsHash = "p", ModelSignature = "s", EnvelopeHash = "e", CourseHash = "c", OptionsKey = "o", Journal = ["avant"] });
        trace.End("Refined");
        Assert.True(File.Exists(file));
        string[] lines = File.ReadAllLines(journal);
        Assert.Equal(["avant", "fin : Refined"], lines);
        trace.Begin(null);
        Assert.False(File.Exists(file));
        Assert.Empty(File.ReadAllLines(journal));
    }

    [Fact(DisplayName = "Relevé d'apprentissage : un dossier impossible à écrire arrête le relevé, pas le calcul")]
    public void Unwritable_directory_only_stops_the_trace()
    {
        string blocked = Path.Combine(_directory, "fichier");
        File.WriteAllText(blocked, "");
        List<string> log = [];
        AiLimitTrace trace = new(blocked, log.Add);
        trace.Begin(null);
        trace.WriteGeneration(2, 0, Request, Generation(0));
        Assert.Single(log);
    }

    [Fact(DisplayName = "État d'un calcul : le remplacement attend le lecteur qui tient le fichier")]
    public void Replacement_waits_for_a_reader()
    {
        string path = Path.Combine(_directory, "state.json"), temporary = path + ".tmp";
        File.WriteAllText(path, "ancien");
        File.WriteAllText(temporary, "nouveau");
        int waits = 0;
        using FileStream reader = File.OpenRead(path);
        FileReplacer.Replace(temporary, path, () => { if (++waits == 3) reader.Dispose(); });
        Assert.Equal((OperatingSystem.IsWindows() ? 3 : 0, "nouveau"), (waits, File.ReadAllText(path)));
    }
}
