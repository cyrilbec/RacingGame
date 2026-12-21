using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Race.Tests;

public sealed class RaceDirectorPhaseTests
{
    private sealed class Events : IRaceMessageSink
    {
        public readonly List<(RaceEventKind Kind, long Step, int Value)> Seen = [];
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) { }
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) => Seen.Add((m.Kind, m.Header.EmitStep, m.Value));
    }

    private sealed class CountingDriver(DriverInputs command) : IDriverCommandSource
    {
        public int Calls, Resets;
        public bool UsesTarmacAssist => true;
        public bool ReadsSharedTrackState => false;
        public float SteeringLockExcessRadians => .25f;
        public void Reset() => Resets++;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) { Calls++; return command; }
    }

    // Circuit circulaire de 64 points, rayon 90 m : l'écart de fermeture (9,8 m) le déclare bouclé ; la moitié seule reste ouverte.
    private static StageCourse Course(bool loop)
    {
        const int points = 64;
        const float radius = 90f;
        int count = loop ? points : points / 2;
        List<RoadFrame> frames = [];
        float station = 0f;
        Vector3 previous = default;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / points;
            Vector3 center = new(radius * MathF.Cos(angle), radius * MathF.Sin(angle), 0f);
            if (i > 0) station += Vector3.Distance(previous, center);
            previous = center;
            frames.Add(new RoadFrame(station, center, new Vector2(-MathF.Sin(angle), MathF.Cos(angle)), 0f, 1f / radius));
        }
        RoadAlignment road = new(frames, []);
        Assert.Equal(loop, road.IsLoop);
        ConstructorInfo ctor = typeof(StageCourse).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)[0];
        return (StageCourse)ctor.Invoke([road, 0f, 0f, road.Length, Array.Empty<float>(), 6f, 3f]);
    }

    private static List<(RaceEventKind Kind, long Step, int Value)> Run(RaceDirector director, long steps, Action<long>? each = null)
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        IRaceConnection client = link.Client(ParticipantId.Local);
        for (long s = 1; s <= steps; s++)
        {
            director.OnStep(link.Server, s);
            each?.Invoke(s);
        }
        Events sink = new();
        client.Drain(long.MaxValue, sink);
        return sink.Seen;
    }

    [Theory(DisplayName = "directeur : feux aux pas G + (k - 1) x Hz, extinction à G + 5 x Hz, à 1 000 et 400 Hz")]
    [InlineData(1000, 2000, 7000)]
    [InlineData(400, 800, 2800)]
    public void Lights_AtContractSteps(int hz, long first, long start)
    {
        RaceDirector director = new(new RaceFormat(3), Course(true), new SimulationRate(hz));
        Assert.Equal(3, director.Laps);
        Assert.Equal(first, director.FirstLightStep);
        Assert.Equal(start, director.StartStep);
        List<(long Step, RacePhase Phase, int Lights, bool Released)> track = [];
        List<(RaceEventKind Kind, long Step, int Value)> events = Run(director, start + 2, s =>
        {
            if (s is 1 or 2) track.Add((s, director.Phase, director.LightsOn, director.Gate!.Released));
            if (s == first - 1 || s == first || s == start - 1 || s == start) track.Add((s, director.Phase, director.LightsOn, director.Gate!.Released));
        });

        Assert.Equal((RaceEventKind.Started, 1L, 0), events[0]);
        for (int k = 1; k <= 5; k++) Assert.Equal((RaceEventKind.LightOn, first + (k - 1) * hz, k), events[k]);
        Assert.Equal((RaceEventKind.LightsOut, start, 0), events[6]);
        Assert.Equal(7, events.Count);
        Assert.Equal((1L, RacePhase.Grid, 0, false), track[0]);
        Assert.Contains((first - 1, RacePhase.Grid, 0, false), track);
        Assert.Contains((first, RacePhase.Lights, 1, false), track);
        Assert.Contains((start - 1, RacePhase.Lights, 5, false), track);
        Assert.Contains((start, RacePhase.Racing, 0, true), track);
    }

    [Fact(DisplayName = "directeur : Reset ramène la grille, la barrière se referme et la course peut recommencer")]
    public void Reset_RestartsTheSequence()
    {
        RaceDirector director = new(new RaceFormat(2), Course(true), new SimulationRate(400));
        Run(director, director.StartStep);
        Assert.True(director.Gate!.Released);
        director.Reset();
        Assert.False(director.Gate.Released);
        Assert.Equal(RacePhase.Free, director.Phase);
        List<(RaceEventKind Kind, long Step, int Value)> again = Run(director, director.StartStep);
        Assert.Equal(7, again.Count);
        Assert.True(director.Gate.Released);
    }

    [Fact(DisplayName = "directeur : partie libre (0 tour ou circuit ouvert) = Started seul, aucune barrière")]
    public void FreePlay_OnlyStarted()
    {
        RaceDirector zero = new(new RaceFormat(0), Course(true), new SimulationRate(1000));
        RaceDirector open = new(new RaceFormat(3), Course(false), new SimulationRate(1000));
        RaceDirector bare = new();
        foreach (RaceDirector director in new[] { zero, open, bare })
        {
            Assert.Equal(0, director.Laps);
            Assert.Null(director.Gate);
            List<(RaceEventKind Kind, long Step, int Value)> events = Run(director, 8000);
            Assert.Equal([(RaceEventKind.Started, 1L, 0)], events);
            Assert.Equal(RacePhase.Free, director.Phase);
        }
    }

    [Fact(DisplayName = "format de course : tours bornés de 0 à 50")]
    public void Format_ClampsLaps()
    {
        Assert.Equal(0, new RaceFormat(-3).Laps);
        Assert.Equal(7, new RaceFormat(7).Laps);
        Assert.Equal(50, new RaceFormat(900).Laps);
    }

    [Fact(DisplayName = "pilote retenu : frein serré sans appeler le pilote avant S, le pilote après, attributs transmis")]
    public void StartGateDriver_HoldsThenForwards()
    {
        RaceStartGate gate = new();
        DriverInputs command = new() { Throttle = .8f, RequestedGear = 2 };
        CountingDriver inner = new(command);
        StartGateDriver driver = new(inner, gate);
        DriverStep step = new(1, .001f);

        DriverInputs held = driver.GetCommand(in step, default);
        Assert.Equal(1f, held.Brake);
        Assert.Equal(0f, held.Throttle);
        Assert.Equal(0, held.RequestedGear);
        Assert.Equal(0, inner.Calls);

        gate.Released = true;
        DriverInputs free = driver.GetCommand(in step, default);
        Assert.Equal(.8f, free.Throttle);
        Assert.Equal(2, free.RequestedGear);
        Assert.Equal(1, inner.Calls);

        driver.Reset();
        Assert.Equal(1, inner.Resets);
        Assert.True(driver.UsesTarmacAssist);
        Assert.False(driver.ReadsSharedTrackState);
        Assert.Equal(.25f, driver.SteeringLockExcessRadians);
    }

    [Fact(DisplayName = "directeur : la barrière se lève au pas S, une IA accélère au plus tôt à S + 1")]
    public void Gate_ReleasedDuringStepS()
    {
        RaceDirector director = new(new RaceFormat(1), Course(true), new SimulationRate(400));
        CountingDriver inner = new(new DriverInputs { Throttle = 1f });
        StartGateDriver driver = new(inner, director.Gate!);
        InMemoryRaceLink link = new(new RaceLinkOptions());
        for (long s = 1; s <= director.StartStep + 1; s++)
        {
            // Ordre du serveur : le pilote est interrogé avant le directeur.
            DriverStep step = new(s, .0025f);
            float throttle = driver.GetCommand(in step, default).Throttle;
            director.OnStep(link.Server, s);
            Assert.Equal(s == director.StartStep + 1 ? 1f : 0f, throttle);
        }
    }
}
