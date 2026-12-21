using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Bench;

/// <summary>
/// Plan 136, prompt 07 : taille d'un replay hybride. 31 IA sur Sebring (pluie et gomme), 120 s simulées à 1 000 Hz, extrapolées à 1 h :
/// au plus 360 Mo au total et 120 Mo pour les états. Pire cas : le peloton du banc temps réel serre le joueur entre deux voitures à 5 m, en contact
/// à chaque pas (seuils relevés le 2026-12-20 ; après le rejeu exact du prompt 08 : 306 Mo et 100 Mo). Les commandes du joueur (quelques Mo l'heure) ne sont pas dans la mesure.
/// </summary>
internal static class ReplayHybrideTailleBench
{
    private const int Seconds = 120;
    private const int Hz = 1000;
    private const double HourFactor = 3600d / Seconds;
    private const double MaxTotalMegabytes = 360, MaxStatesMegabytes = 120;

    public static void Taille(string packagesDirectory, StageSetup sebring)
    {
        // Les deux conditions sont mesurées ; la plus lourde fait foi pour les seuils.
        List<string> failures = [];
        foreach (bool wet in new[] { true, false })
            try { Taille(packagesDirectory, sebring, wet); }
            catch (InvalidOperationException exception) { failures.Add(exception.Message); }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }

    private static void Taille(string packagesDirectory, StageSetup sebring, bool wet)
    {
        ComposedSession composed = ParcGrilleMixte.ComposePack(packagesDirectory, sebring, Hz, 0, wet);
        PhysicsSession session = composed.Session;
        HybridReplayRecorder recorder = new();
        recorder.Prefill(Hz, 32, Seconds + 20);
        session.HybridRecorder = recorder;
        session.Reset(composed.Spawn);
        long start = Stopwatch.GetTimestamp();
        for (int step = 1; step <= Seconds * Hz; step++)
        {
            session.Advance();
            if (step % 100 == 0) recorder.Replenish();
        }
        double wall = Stopwatch.GetElapsedTime(start).TotalSeconds;
        session.Reset(composed.Spawn);
        if (!recorder.TryTakeCompleted(out HybridAttempt? attempt) || attempt is null) throw new InvalidOperationException("Aucun essai hybride enregistré.");
        List<HybridParticipant> participants = [];
        if (session.PlayerDescription is { } player) participants.Add(new HybridParticipant(0, "gt3r", "", "", HybridParticipant.ToBytes(in player)));
        for (int id = 1; id <= 31; id++)
            if (recorder.Description(id) is { } description) participants.Add(new HybridParticipant((byte)id, "car" + id, "", "", HybridParticipant.ToBytes(in description)));
        HybridReplayData data = recorder.ToData(attempt, participants, session.TrackFootprint);
        long dropped = recorder.Dropped;
        session.Dispose();

        if (Environment.GetEnvironmentVariable("RG_HYBRID_DUMP") is { Length: > 0 } dump)
        {
            ReplayFile dumped = new(new ReplayHeader { VehicleId = "v", StageId = "s", PhysicsHz = Hz }, new VehicleSpawn(default, System.Numerics.Quaternion.Identity), [default]) { Hybrid = data };
            using FileStream stream = File.Create(Path.Combine(dump, wet ? "wet.rgreplay" : "dry.rgreplay"));
            dumped.Write(stream);
        }
        long total = Size(data);
        long states = Size(new HybridReplayData(data.StateIntervalSteps, data.Participants, data.States, [], []));
        long contacts = Size(new HybridReplayData(data.StateIntervalSteps, data.Participants, [], data.Contacts, []));
        long effects = Size(new HybridReplayData(data.StateIntervalSteps, data.Participants, [], [], data.Effects));
        double totalMb = total * HourFactor / 1e6, statesMb = states * HourFactor / 1e6;
        Console.WriteLine(FormattableString.Invariant(
            $"  ~ replay hybride {(wet ? "pluie" : "sec")}, {Seconds} s à {Hz} Hz, 31 IA : états {data.States.Length}, contacts {data.Contacts.Length}, effets {data.Effects.Length} ; octets total {total}, états {states}, contacts {contacts}, effets {effects} ; à 1 h : total {totalMb:F1} Mo, états {statesMb:F1} Mo ; simulation {wall:F1} s ; rejetés {dropped}"));
        if (dropped != 0) throw new InvalidOperationException($"{dropped} entrée(s) hybride(s) rejetée(s) faute de bloc préalloué.");
        if (totalMb > MaxTotalMegabytes || statesMb > MaxStatesMegabytes)
            throw new InvalidOperationException($"replay hybride : {totalMb:F1} Mo au total (max {MaxTotalMegabytes}) et {statesMb:F1} Mo d'états (max {MaxStatesMegabytes}) extrapolés à 1 h");
    }

    // Taille du fichier écrit pour ces données, commandes du joueur réduites au minimum (identiques d'une mesure à l'autre).
    private static long Size(HybridReplayData data)
    {
        ReplayHeader header = new() { VehicleId = "v", StageId = "s", PhysicsHz = Hz };
        ReplayFile file = new(header, new VehicleSpawn(default, System.Numerics.Quaternion.Identity), [default]) { Hybrid = data };
        using MemoryStream stream = new();
        file.Write(stream);
        return stream.Length;
    }
}
