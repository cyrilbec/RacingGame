using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session.Replay;
using Xunit;
using Particle = RacingGame.Harness.MobileObjectScenarios.Particle;

namespace RacingGame.Session.Tests;

/// <summary>
/// Format 9 : une voiture adverse agit sur un état partagé de la session (un objet mobile, une barrière de pneus), puis le joueur le rencontre. Le rejeu n'a aucune autre voiture :
/// il doit retrouver, au bit près, ce que le joueur a reçu. Chaque scénario est rejoué aussi sans la section d'obstacles, ce qui doit diverger (le scénario n'est pas vide).
/// </summary>
public sealed class ReplayHybrideObstaclesTests
{
    private const int Steps = 600;
    private static readonly IDriverCommandSource Neutral = new AdversairesScenarios.ConstantDriver(default);

    private sealed record Trace(Vector3[] Position, Vector3[] Velocity, Vector3[] Impulse);

    private static Trace Capture(Particle player, Trace into, int step)
    {
        into.Position[step - 1] = player.Position;
        into.Velocity[step - 1] = player.Velocity;
        into.Impulse[step - 1] = player.TotalImpulse;
        return into;
    }

    private static Trace NewTrace() => new(new Vector3[Steps], new Vector3[Steps], new Vector3[Steps]);

    private static int FirstMismatch(Trace a, Trace b)
    {
        for (int i = 0; i < Steps; i++)
            if (a.Position[i] != b.Position[i] || a.Velocity[i] != b.Velocity[i] || a.Impulse[i] != b.Impulse[i]) return i + 1;
        return -1;
    }

    // Enregistrement : le joueur et une voiture adverse (parquée loin au pas indiqué) dans la même session.
    private static (Trace Trace, HybridReplayData Data, long Dropped) Record(Action<PhysicsSession> configure, VehicleSpawn playerSpawn, Vector3 playerVelocity,
        VehicleSpawn otherSpawn, Vector3 otherVelocity, int parkAt, Particle player)
    {
        Particle other = new();
        using PhysicsSession session = new(player, Neutral);
        configure(session);
        LocalRaceComposer.AddOpponent(session, other, Neutral, in otherSpawn);
        HybridReplayRecorder recorder = new();
        recorder.Prefill(session.Rate.FrequencyHz, 2, 5);
        session.HybridRecorder = recorder;
        session.Reset(in playerSpawn);
        player.Velocity = playerVelocity;
        other.Velocity = otherVelocity;
        Trace trace = NewTrace();
        for (int step = 1; step <= Steps; step++)
        {
            session.Advance();
            if (step == parkAt) other.Park();
            Capture(player, trace, step);
            if (step % 50 == 0) recorder.Replenish();
        }
        HybridAttempt attempt = recorder.Seal() ?? throw new InvalidOperationException("aucun essai hybride enregistré");
        HybridReplayData data = recorder.ToData(attempt, []);
        recorder.Return(attempt);
        return (trace, data, recorder.Dropped);
    }

    // Rejeu : aucun serveur, aucune autre voiture ; seuls les états enregistrés et les entrées du fichier.
    private static Trace Replay(Action<PhysicsSession> configure, VehicleSpawn playerSpawn, Vector3 playerVelocity, HybridReplayData data, Particle player)
    {
        using PhysicsSession session = new(player, Neutral);
        configure(session);
        session.ConfigureRace(new ReplayRaceConnection(data), null);
        session.ConfigureHybridReplay(data);
        session.Reset(in playerSpawn);
        player.Velocity = playerVelocity;
        Trace trace = NewTrace();
        for (int step = 1; step <= Steps; step++)
        {
            session.Advance();
            Capture(player, trace, step);
        }
        return trace;
    }

    private static HybridReplayData WithoutObstacles(HybridReplayData data) =>
        new(data.StateIntervalSteps, data.Participants, data.States, data.Contacts, data.Effects, data.Wakes, data.Corrections);

    private static MobileObjectDefinition Cone(Vector3 position) => new("cone", position, Vector3.UnitX, Vector3.UnitZ,
        new(.172501f, .172796f, .318842f), 3.2f, new(.14f, .14f, .064f), .55f, .08f, .04f, .12f, .30f);

    [Fact]
    public void Objet_pousse_par_une_voiture_puis_rencontre_par_le_joueur()
    {
        FlatTrack terrain = new(SurfaceType.TarmacDry);
        void Configure(PhysicsSession session) => session.ConfigureMobileObjects([Cone(new(0, 0, .318842f))], terrain);
        VehicleSpawn player = new(new(0, 4, .318842f), Quaternion.Identity), other = new(new(0, -.2745f, .318842f), Quaternion.Identity);

        var recorded = Record(Configure, player, new(0, -3, 0), other, new(0, 5, 0), parkAt: 3, new Particle());
        Assert.Equal(0L, recorded.Dropped);
        Assert.NotEmpty(recorded.Data.Mobiles);
        Assert.Empty(recorded.Data.Barriers);
        Assert.True(recorded.Trace.Impulse[^1].Length() > 0, "le joueur doit avoir été heurté par l'objet poussé");

        Trace replayed = Replay(Configure, player, new(0, -3, 0), recorded.Data, new Particle());
        Assert.Equal(-1, FirstMismatch(recorded.Trace, replayed));
        Assert.NotEqual(-1, FirstMismatch(recorded.Trace, Replay(Configure, player, new(0, -3, 0), WithoutObstacles(recorded.Data), new Particle())));
    }

    [Fact]
    public void Barriere_comprimee_par_une_voiture_puis_percutee_par_le_joueur()
    {
        Vector3 face = new(10, 0, 1);
        void Configure(PhysicsSession session) => session.ConfigureTireBarriers([TireBarrierScenarios.Definition(face, "a")]);
        // La voiture adverse arrive la première ; le joueur arrive 0,12 s plus tard, la barrière étant encore chargée par l'autre.
        VehicleSpawn player = new(new(9.3f, 1, 1), Quaternion.Identity), other = new(new(9.85f, -1, 1), Quaternion.Identity);

        var recorded = Record(Configure, player, new(5, 0, 0), other, new(5, 0, 0), parkAt: Steps + 1, new Particle());
        Assert.Equal(0L, recorded.Dropped);
        Assert.NotEmpty(recorded.Data.Barriers);
        Assert.Contains(recorded.Data.Barriers, e => e.HasPlayerImpulse);
        Assert.Contains(recorded.Data.Barriers, e => !e.HasPlayerImpulse);
        Assert.Empty(recorded.Data.Mobiles);
        Assert.True(recorded.Trace.Impulse[^1].Length() > 0, "le joueur doit avoir percuté la barrière");

        Trace replayed = Replay(Configure, player, new(5, 0, 0), recorded.Data, new Particle());
        Assert.Equal(-1, FirstMismatch(recorded.Trace, replayed));
        Assert.NotEqual(-1, FirstMismatch(recorded.Trace, Replay(Configure, player, new(5, 0, 0), WithoutObstacles(recorded.Data), new Particle())));
    }

    [Fact]
    public void Sans_voiture_adverse_au_contact_rien_n_est_enregistre()
    {
        FlatTrack terrain = new(SurfaceType.TarmacDry);
        Vector3 face = new(10, 0, 1);
        void Configure(PhysicsSession session)
        {
            session.ConfigureTireBarriers([TireBarrierScenarios.Definition(face, "a")]);
            session.ConfigureMobileObjects([Cone(new(0, 20, .318842f))], terrain);
        }
        // L'autre voiture reste loin de la barrière et de l'objet, le joueur percute la barrière seul : aucune entrée, et le rejeu est identique sans.
        VehicleSpawn player = new(new(9.3f, 1, 1), Quaternion.Identity), other = new(new(0, -30, 1), Quaternion.Identity);
        var recorded = Record(Configure, player, new(5, 0, 0), other, default, parkAt: Steps + 1, new Particle());
        Assert.Empty(recorded.Data.Mobiles);
        Assert.Empty(recorded.Data.Barriers);
        Assert.True(recorded.Trace.Impulse[^1].Length() > 0);
        Assert.Equal(-1, FirstMismatch(recorded.Trace, Replay(Configure, player, new(5, 0, 0), recorded.Data, new Particle())));
    }
}
