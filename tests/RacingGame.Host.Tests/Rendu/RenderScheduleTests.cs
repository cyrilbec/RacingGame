using RacingGame.Frontend;
using RacingGame.Session;
using Xunit;
using RacingGame.Host.Features;

namespace RacingGame.Host.Tests;

/// <summary>Plan 128, prompt 04 : planning de rafraîchissement (rétroviseurs et sonde de carrosserie) publié par l'hôte.</summary>
[Collection("Allocations")]
public sealed class RenderScheduleTests
{
    private static (uint Frame, bool Mirrors, bool Probe)[] Run(int cadence, int probe, HostEngine engine, int frames)
    {
        RenderScheduleFeature feature = new(cadence, probe, engine);
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        var result = new (uint, bool, bool)[frames];
        for (int i = 0; i < frames; i++)
        {
            feature.Publish(in context, ref view);
            result[i] = (view.RenderSchedule.Frame, view.RenderSchedule.MirrorsDue != 0, view.RenderSchedule.ProbeDue != 0);
        }
        return result;
    }

    private static int[] Frames((uint Frame, bool Mirrors, bool Probe)[] run, bool mirrors) =>
        [.. run.Where(r => mirrors ? r.Mirrors : r.Probe).Select(r => (int)r.Frame)];

    private static void Case(int c, int p, int[] mirrors, int[] probe)
    {
        var run = Run(c, p, HostEngine.Godot, 6);
        Assert.Equal(mirrors, Frames(run, true));
        Assert.Equal(probe, Frames(run, false));
        Assert.Equal([0, 1, 2, 3, 4, 5], run.Select(r => (int)r.Frame));
    }

    [Fact(DisplayName = "planning de rafraîchissement : alternance des rétroviseurs et de la sonde")]
    public void Alternance()
    {
        Case(1, 1, [0, 1, 2, 3, 4, 5], [0, 1, 2, 3, 4, 5]);
        Case(2, 2, [0, 2, 4], [0, 1, 3, 5]);
        Case(2, 6, [0, 2, 4], [0, 1]);
        Case(3, 2, [0, 3], [0, 1, 3, 5]);
        Case(2, 0, [0, 2, 4], [0]);

        var run = Run(2, 2, HostEngine.Godot, 120);
        Assert.DoesNotContain(run.Skip(1), r => r.Mirrors && r.Probe);
        // Auto (-1) : miroirs à chaque image, sonde toutes les 2 images.
        Assert.Equal([0, 1, 2, 3, 4, 5], Frames(Run(-1, -1, HostEngine.Godot, 6), true));
        Assert.Equal([0, 2, 4], Frames(Run(1, -1, HostEngine.Godot, 6), false));
        // Unreal : jamais de sonde.
        Assert.Empty(Frames(Run(2, 2, HostEngine.Unreal, 6), false));
        Assert.Equal([0, 2, 4], Frames(Run(2, 2, HostEngine.Unreal, 6), true));
    }

    [Fact(DisplayName = "planning de rafraîchissement : zéro allocation et remise à zéro")]
    public void ZeroAllocationEtRemiseAZero()
    {
        RenderScheduleFeature feature = new(2, 2, HostEngine.Godot);
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        for (int i = 0; i < 100; i++) feature.Publish(in context, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++) feature.Publish(in context, ref view);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(10_099u, view.RenderSchedule.Frame);
        feature.Reset();
        feature.Publish(in context, ref view);
        Assert.Equal(0u, view.RenderSchedule.Frame);
        Assert.Equal(1, view.RenderSchedule.MirrorsDue);
    }
}
