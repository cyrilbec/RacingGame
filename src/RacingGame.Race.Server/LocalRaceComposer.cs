using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>Compose le serveur local : transport en mémoire, monde des IA (s'il y a des adversaires), directeur et serveur. Un seul chemin, avec ou sans adversaire.</summary>
public static class LocalRaceComposer
{
    public static RaceAttachment Attach(RaceCompositionContext context)
    {
        if (context.Opponents.Count == 0) context = context with { AiPipeline = false };
        if (!context.Network.IsNone) return AttachSimulated(context);
        if (context.NetworkMode) return AttachSeparate(context);
        InMemoryRaceLink link = new(new RaceLinkOptions(context.LatencyBatches, 1));
        RaceDirector director = ComposeDirector(context);
        AiWorld? ai = ComposeAi(context, director);
        RaceServer server = new(link.Server, ai, director);
        return new RaceAttachment(link.Client(ParticipantId.Local), server, server);
    }

    // Conditions réseau simulées : transport retardé et perdant, serveur enveloppé, voitures distantes prédites par la session.
    private static RaceAttachment AttachSimulated(RaceCompositionContext context)
    {
        SimulatedNetwork network = new(context.Network, context.Rate.FrequencyHz);
        ManualClock clock = new();
        IRaceConnection serverEnd = network.Server(clock);
        IRaceConnection client = network.Connect(ParticipantId.Local, clock);
        RaceDirector director = ComposeDirector(context);
        // Le serveur a sa propre piste (eau avancée par lui, gomme) : les IA la lisent et y écrivent, la session garde la sienne.
        ServerTrack? track = ServerTrack.Create(context);
        AiWorld? ai = ComposeAi(track is null ? context : context with { Water = track.Water, Rubber = track.Rubber }, director);
        RaceServer raceServer = new(serverEnd, ai, director);
        if (track is not null) raceServer.UseTrack(track);
        SimulatedLocalServer server = new(raceServer, network, clock, context.Rate.FrequencyHz);
        return new RaceAttachment(client, server, server, PredictsRemoteCars: true);
    }

    // Mode réseau sans conditions simulées (contrat-pipeline.md, sections 1 et 3) : la piste du serveur est la sienne, effets et classement voyagent
    // sérialisés, la session ne voit les voitures que par messages. Latence d'au moins 2 lots avec le pipeline. Avec lui le serveur tourne dans son thread
    // et le transport est à un producteur et un consommateur par sens ; sans lui (SeparateServer) le même serveur s'exécute dans le thread de la session.
    private static RaceAttachment AttachSeparate(RaceCompositionContext context)
    {
        int latency = context.AiPipeline ? Math.Max(2, context.LatencyBatches) : context.LatencyBatches;
        InMemoryRaceLink link = new(new RaceLinkOptions(latency, 1), threadSafe: context.AiPipeline);
        RaceServer raceServer = ComposeNetworkServer(context, link.Server, null, null);
        SeparateLocalServer server = context.AiPipeline ? new PipelinedLocalServer(raceServer) : new SeparateLocalServer(raceServer);
        return new RaceAttachment(link.Client(ParticipantId.Local), server, server, PredictsRemoteCars: true);
    }

    /// <summary>
    /// Serveur du mode réseau sur le côté serveur d'un transport : directeur (classement sérialisé), piste du serveur, IA sur cette piste. Avec <paramref name="secrets"/> il exige la
    /// poignée de main et les empreintes (<c>RequireFingerprints</c>) ; avec <paramref name="vehiclesDirectory"/> il vérifie les véhicules des arrivants. Sans l'un ni l'autre,
    /// le serveur du mode réseau local d'avant. Le serveur n'est pas avancé ici.
    /// </summary>
    public static RaceServer ComposeNetworkServer(RaceCompositionContext context, IRaceConnection serverEnd, ISessionSecrets? secrets, string? vehiclesDirectory)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(serverEnd);
        context = context with { SeparateServer = true };
        RaceDirector director = ComposeDirector(context);
        ServerTrack? track = ServerTrack.Create(context);
        AiWorld? ai = ComposeAi(track is null ? context : context with { Water = track.Water, Rubber = track.Rubber }, director);
        RaceServer server = new(serverEnd, ai, director);
        if (track is not null) server.UseTrack(track);
        if (secrets is not null)
        {
            server.UseSessionSecrets(secrets);
            server.RequireFingerprints = true;
        }
        if (vehiclesDirectory is not null) server.UseContent(vehiclesDirectory);
        return server;
    }

    /// <summary>Directeur de la course : partie libre (0 tour) = le directeur d'avant, sans suivi ni barrière.</summary>
    public static RaceDirector ComposeDirector(RaceCompositionContext context)
    {
        RaceDirector director = context.RaceLaps > 0 ? new(new RaceFormat(context.RaceLaps), context.Stage.Course, context.Rate) : new();
        director.SerializeStandings = context.NetworkMode;
        return director;
    }

    /// <summary>Monde des IA du serveur (null sans adversaire), avec leurs pilotes, retenus par la barrière du directeur s'il y en a une.</summary>
    public static AiWorld? ComposeAi(RaceCompositionContext context, RaceDirector director)
    {
        if (context.Opponents.Count == 0) return null;
        AiWorld ai = new(context.Rate, context.Stage.Terrain);
        int index = 0;
        foreach (OpponentRequest opponent in context.Opponents)
        {
            IVehicleSimulation solver = OpponentSolverFactory.Create(opponent, context);
            IDriverCommandSource driver = opponent.Driver
                ?? context.OpponentDriverFactory?.Invoke(index)
                ?? throw new NotSupportedException("Opponent without driver: give an OpponentDriverFactory (the caller references RacingGame.AI).");
            index++;
            if (director.Gate is { } gate) driver = new StartGateDriver(driver, gate);
            VehicleSpawn spawn = opponent.Spawn;
            ai.Add(solver, driver, in spawn);
        }
        ai.World.ConfigureTrack(context.Water, context.Rubber);
        ai.World.ConfigureWorkers(context.Workers);
        ComposeRaceView(context, ai);
        return ai;
    }

    // La vue de course n'existe que si un pilote la lit (contrat-vue.md, § 6) : sans elle, le monde des IA est celui d'avant, au bit près.
    private static void ComposeRaceView(RaceCompositionContext context, AiWorld ai)
    {
        if (!ai.World.WantsRaceView) return;
        RoadAlignment road = context.Stage.Course.Road;
        // La boucle de la vue est le tour, pas la route : le tracé importé déborde de la ligne, et deux voitures de part et d'autre du départ se croiraient à un tour d'écart.
        bool loop = context.Stage.Course.TryGetLapLength(out double lap);
        RaceView view = new((float)lap, loop);
        int stepsPerBuild = Math.Max(context.Rate.SubStepsPerBatch, context.Rate.FrequencyHz / 100);
        RaceViewBuilder builder = new(view, road, stepsPerBuild, context.Rate.StepDeltaSeconds);
        ai.World.UseRaceView(view);
        for (int i = 0; i < ai.Count; i++) builder.SetExtent(i + 1, in ai.Description(i));
        ai.ViewBuilder = builder;
    }

    /// <summary>Ajoute un adversaire déjà construit (contrôles et bancs) : le serveur local se crée au premier appel, avant le premier <c>Reset</c>.</summary>
    public static ParticipantId AddOpponent(PhysicsSession session, IVehicleSimulation solver, IDriverCommandSource driver, in VehicleSpawn spawn)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!Attached.TryGetValue(session, out AiWorld? ai))
        {
            ai = new AiWorld(session.Rate, session.AssistTrack);
            InMemoryRaceLink link = new(new RaceLinkOptions());
            RaceServer server = new(link.Server, ai, new RaceDirector());
            Attached.Add(session, ai);
            ParticipantId first = ai.Add(solver, driver, in spawn);
                session.ConfigureRace(link.Client(ParticipantId.Local), server);
            return first;
        }
        ParticipantId id = ai.Add(solver, driver, in spawn);
        return id;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PhysicsSession, AiWorld> Attached = new();
}
