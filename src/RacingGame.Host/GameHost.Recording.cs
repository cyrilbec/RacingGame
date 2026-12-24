using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Controls;
using RacingGame.Frontend.Content;
using RacingGame.Host.Report;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

// Enregistrement des tours du joueur : le thread principal réapprovisionne l'enregistreur,
// reprend les essais finis et écrit les tours utiles en tâche de fond ; la simulation ne fait aucune allocation.
public sealed partial class GameHost
{
    private const int MaxTimestampedReplays = 50;
    private const int PrefilledSeconds = 300;
    private const int PrefillBudgetBytes = 64 * 1024 * 1024;
    private const int MinimumPrefilledBlocks = 16;
    private const string ReplayExtension = ".rgreplay";
    private const string LastReplayName = "last" + ReplayExtension;

    private long _finishedAttempt = -1;
    private string? _vehicleSha, _stageSha;
    private DamageMode _recordedDamage;
    private Task? _lastWrite;
    private string? _recordingError;
    private HybridReplayRecorder? _hybrid;
    private readonly Queue<HybridAttempt> _hybridPending = new();

    /// <summary>Un essai qui n'a pas franchi l'arrivée n'est écrit qu'à partir de cette durée simulée, en secondes (réglable par les contrôles).</summary>
    internal double MinimumRecordedSeconds { get; set; } = 30d;

    /// <summary>Dernière écriture d'un tour lancée en tâche de fond (null s'il n'y en a pas eu) ; pour les contrôles et l'arrêt.</summary>
    internal Task? PendingReplayWrite => _lastWrite;

    /// <summary>Dossier des tours du joueur : <c>&lt;données utilisateur&gt;/replays</c>.</summary>
    internal string ReplayDirectory => Path.Combine(_options.Content.UserDataDirectory, "replays");

    /// <summary>Blocs préremplis : <see cref="PrefilledSeconds"/> de commandes à la fréquence de la session, bornés à 64 Mo (au moins 16).</summary>
    internal static int PrefilledBlocksFor(int frequencyHz)
    {
        int maximum = PrefillBudgetBytes / (ReplayRecorder.BlockLength * Unsafe.SizeOf<DriverInputs>());
        long wanted = ((long)PrefilledSeconds * frequencyHz + ReplayRecorder.BlockLength - 1) / ReplayRecorder.BlockLength;
        return (int)Math.Clamp(wanted, MinimumPrefilledBlocks, Math.Max(MinimumPrefilledBlocks, maximum));
    }

    private void PrefillRecorder()
    {
        if (_composed is not { Recorder: { } recorder } composed) return;
        int blocks = PrefilledBlocksFor(composed.Session.Rate.FrequencyHz);
        recorder.ReserveCap = blocks;
        recorder.Replenish(blocks);
        // Course contre d'autres voitures : états, contacts du joueur et effets de piste sont enregistrés avec les commandes (format 7).
        // En réseau, l'enregistreur compte les participants de la course (inconnus de celui qui rejoint : le maximum) et le replay part au serveur après l'arrivée.
        bool network = _network is not null;
        if (_opponentVehicles.Count > 0 || network)
        {
            _hybrid = new HybridReplayRecorder();
            _hybrid.Prefill(composed.Session.Rate.FrequencyHz, network ? RacingGame.Race.Protocol.ParticipantId.MaxParticipants : 1 + _opponentVehicles.Count, PrefilledSeconds);
            composed.Session.HybridRecorder = _hybrid;
        }
        if (network && _hybrid is { } hybrid)
        {
            _vehicleSha ??= Fingerprint($"{_vehicleDirectory}/vehicle.json");
            _stageSha ??= Fingerprint($"stages/{_stageId}/stage.json");
            string livery = Info.Vehicle.Visual.LiveryId ?? "";
            ReplayHeader header = RacingGame.Session.Replay.NetworkReplay.Header(_vehicleId, _stageId, _vehicleSha, _stageSha, composed.Session.Rate.FrequencyHz, _specs, _stage, _recordedDamage, livery);
            composed.Session.ConfigureReplayUpload(new RacingGame.Session.Race.ReplayUpload(recorder, hybrid, header, _vehicleId, _vehicleSha, livery));
        }
    }

    /// <summary>Appelé par <see cref="Tick"/> : réserve, essais finis, écriture des tours utiles. Sans allocation tant qu'aucun tour n'est écrit.</summary>
    private void ServiceRecorder(PublishedStep? newest)
    {
        if (_composed is not { Recorder: { } recorder } composed) return;
        if (newest is { } latest && latest.Stage.IsFinished) _finishedAttempt = latest.Attempt;
        recorder.Replenish();
        if (_hybrid is { } hybrid)
        {
            hybrid.Replenish();
            while (hybrid.TryTakeCompleted(out HybridAttempt? finished)) _hybridPending.Enqueue(finished!);
        }
        while (recorder.TryTakeCompleted(out RecordedAttempt attempt))
        {
            HybridAttempt? hybridAttempt = TakeHybridAttempt(attempt.Attempt);
            // Bouton « signaler » tenu pendant la fin de l'essai marqué : son replay est pris avant que ses blocs soient rendus.
            if (Feature<ReportFeature>() is { Listening: true, HasReplay: false } report && report.Attempt == attempt.Attempt &&
                attempt.Count >= report.MarkStep && CaptureReplay(attempt.Attempt, attempt.Count, attempt, hybridAttempt) is { } ended)
                report.AttemptEnded(attempt.Count, ended);
            // En réseau, le replay part au serveur : aucun fichier local.
            if (_network is not null)
            {
                if (hybridAttempt is not null) _hybrid!.Return(hybridAttempt);
                recorder.Return(in attempt);
                continue;
            }
            if (attempt.Attempt == _finishedAttempt || attempt.Count >= MinimumRecordedSeconds * composed.Session.Rate.FrequencyHz)
                StartWrite(recorder, attempt, hybridAttempt);
            else
            {
                if (hybridAttempt is not null) _hybrid!.Return(hybridAttempt);
                recorder.Return(in attempt);
            }
        }
        if (_recordingError is not null && Interlocked.Exchange(ref _recordingError, null) is { } error)
            Report(HostLogLevel.Warning, error);
    }

    // Les essais hybrides plus anciens que celui des commandes ne seront plus écrits : ils sont rendus.
    private HybridAttempt? TakeHybridAttempt(long attempt)
    {
        while (_hybridPending.Count > 0 && _hybridPending.Peek().AttemptNumber < attempt) _hybrid!.Return(_hybridPending.Dequeue());
        return _hybridPending.Count > 0 && _hybridPending.Peek().AttemptNumber == attempt ? _hybridPending.Dequeue() : null;
    }

    private List<HybridParticipant> HybridParticipants()
    {
        List<HybridParticipant> list = [];
        CarDescription? player = Composed.Session.PlayerDescription;
        if (player is { } playerDescription)
            list.Add(new HybridParticipant(0, _vehicleId, Info.Vehicle.Visual.LiveryId ?? "", _vehicleSha ?? "", HybridParticipant.ToBytes(in playerDescription)));
        for (int i = 0; i < _opponentVehicles.Count; i++)
        {
            if (_hybrid!.Description(i + 1) is not { } description) continue;
            string id = _options.Opponents![i];
            list.Add(new HybridParticipant((byte)(i + 1), id, Info.Opponents.Count > i ? Info.Opponents[i].Visual.LiveryId ?? "" : "",
                Fingerprint($"{VehicleCatalog.Root}/{id}/vehicle.json"), HybridParticipant.ToBytes(in description)));
        }
        return list;
    }

    /// <summary>Identité du mode de calcul de la grille (joueur d'abord) : <c>legacy</c> tant qu'aucune voiture n'a de bloc <c>physicsModel</c>.</summary>
    private string PhysicsModelSignatureOfGrid()
    {
        List<PhysicsModelCar> grid = new(1 + _opponentVehicles.Count)
        {
            new(_vehicleId, _specs.PhysicsModel?.Revision ?? PhysicsModelRevision.Historical)
        };
        for (int i = 0; i < _opponentVehicles.Count; i++)
            grid.Add(new(_options.Opponents[i], _opponentVehicles[i].Specs.PhysicsModel?.Revision ?? PhysicsModelRevision.Historical));
        return PhysicsModelSignature.Build(grid);
    }

    private void StartWrite(ReplayRecorder recorder, RecordedAttempt attempt, HybridAttempt? hybridAttempt)
    {
        ComposedSession composed = Composed;
        ReplayHeader header = PlayerReplayHeader();
        VehicleSpawn spawn = composed.Spawn;
        List<HybridParticipant>? participants = hybridAttempt is { IsEmpty: false } ? HybridParticipants() : null;
        HybridTrackFootprint footprint = composed.Session.TrackFootprint;
        string directory = ReplayDirectory;
        string vehicleId = _vehicleId, stageId = _stageId;
        TimeProvider clock = _loop?.Clock ?? TimeProvider.System;
        Task previous = _lastWrite ?? Task.CompletedTask;
        _lastWrite = previous.ContinueWith(_ =>
        {
            try
            {
                ReplayFile file = recorder.ToFile(in attempt, header, in spawn, attempt.RubberStart, 1f);
                if (participants is not null) file.Hybrid = _hybrid!.ToData(hybridAttempt!, participants, in footprint);
                WriteReplayFiles(directory, vehicleId, stageId, file, clock);
            }
            catch (Exception exception)
            {
                Volatile.Write(ref _recordingError, $"Player lap not recorded: {exception.GetBaseException().Message}");
            }
            finally
            {
                recorder.Return(in attempt);
                if (hybridAttempt is not null) _hybrid!.Return(hybridAttempt);
            }
        }, TaskScheduler.Default);
    }

    private ReplayHeader PlayerReplayHeader()
    {
        _vehicleSha ??= Fingerprint($"{_vehicleDirectory}/vehicle.json");
        _stageSha ??= Fingerprint($"stages/{_stageId}/stage.json");
        return new ReplayHeader
        {
            VehicleId = _vehicleId, StageId = _stageId, VehicleConfigSha256 = _vehicleSha, StageConfigSha256 = _stageSha,
            PhysicsHz = Composed.Session.Rate.FrequencyHz, Origin = ReplayOrigin.Player, Damage = _recordedDamage,
            PhysicsModelSignature = PhysicsModelSignatureOfGrid(), LiveryId = Info.Vehicle.Visual.LiveryId,
        }.With(in _conditions).WithSetup(PlayerSetupReader.Setup(_options, null));
    }

    private static void WriteReplayFiles(string directory, string vehicleId, string stageId, ReplayFile file, TimeProvider clock)
    {
        Directory.CreateDirectory(directory);
        string stem = $"{clock.GetLocalNow().DateTime:yyyyMMdd-HHmmss}_{vehicleId}_{stageId}";
        string path = Path.Combine(directory, stem + ReplayExtension);
        for (int suffix = 2; File.Exists(path); suffix++) path = Path.Combine(directory, $"{stem}-{suffix}{ReplayExtension}");
        file.Save(path);
        string last = Path.Combine(directory, LastReplayName);
        File.Copy(path, last, overwrite: true);
        if (File.Exists(path + ".rubber.bin")) File.Copy(path + ".rubber.bin", last + ".rubber.bin", overwrite: true);
        else if (File.Exists(last + ".rubber.bin")) File.Delete(last + ".rubber.bin");
        PruneOldReplays(directory);
    }

    private static void PruneOldReplays(string directory)
    {
        string[] files = Directory.GetFiles(directory, "*" + ReplayExtension);
        Array.Sort(files, StringComparer.Ordinal);
        int stale = 0;
        foreach (string file in files)
            if (!string.Equals(Path.GetFileName(file), LastReplayName, StringComparison.Ordinal)) stale++;
        foreach (string file in files)
        {
            if (stale <= MaxTimestampedReplays) break;
            if (string.Equals(Path.GetFileName(file), LastReplayName, StringComparison.Ordinal)) continue;
            File.Delete(file);
            if (File.Exists(file + ".rubber.bin")) File.Delete(file + ".rubber.bin");
            stale--;
        }
    }

    /// <summary>SHA-256 des octets d'un fichier du contenu ; vide s'il est illisible (empreinte « non vérifiable »).</summary>
    private string Fingerprint(string path)
    {
        try
        {
            byte[] bytes = _options.Content.ReadBytes(path);
            return bytes.Length == 0 ? "" : ReplayHash.Sha256Hex(bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>À l'arrêt, boucle jointe : l'essai en cours (arrivée franchie, ou 30 s) part comme s'il était terminé par un reset.</summary>
    private void FlushRecorder()
    {
        if (_composed?.Recorder is not { } recorder) return;
        recorder.Reset();
        Composed.Session.FlushHybridRecording();
        _hybrid?.Reset(Composed.Session.Attempt + 1);
        ServiceRecorder(null);
    }

    /// <summary>Dossier des signalements ; null pendant un rejeu ou hors Godot (pas de bouton).</summary>
    internal string? ReportDirectory => Feature<ReportFeature>()?.Root;

    /// <summary>Écriture du dernier signalement (contrôles).</summary>
    internal Task? PendingReportWrite => Feature<ReportFeature>()?.PendingWrite;

    /// <summary>Appelé par <see cref="Tick"/> : bouton « signaler » tenu. Sans allocation tant que le bouton n'est pas utilisé.</summary>
    private void ServiceReport(double delta)
    {
        if (Feature<ReportFeature>() is not { } report) return;
        if (report.Service(delta) is { } done) RaiseNotice(done);
        bool held = !IsEditingInput && _router.IsActionHeld(ControlActionKind.Report);
        bool paused = PauseState != HostPauseState.Running;
        if (report.Listening)
        {
            report.Observe(LatestStep.Attempt, LatestStep.Tick);
            if (report.Elapse(delta) is { } listening) RaiseNotice(listening);
            // Une pause survenue bouton tenu termine le signalement.
            if (!held || paused && !report.StartedPaused) ReleaseReport(report);
        }
        else if (held && !report.WasHeld && LatestStep.Tick > 0)
            _events.EnqueueReportCapture(report.Begin(ReportOfLatestStep(), LatestStep.Attempt, paused));
        report.WasHeld = held;
    }

    private void ReleaseReport(ReportFeature report) =>
        report.Release(report.HasReplay ? null : CaptureReplay(report.Attempt, report.LastStep, null, null));

    /// <summary>
    /// Replay du joueur jusqu'au pas <paramref name="steps"/> de l'essai en cours, ou de l'essai fini <paramref name="ended"/> ; null sans
    /// enregistrement local (réseau, pilote injecté) ou si des pas manquent. Ne copie que des références : l'écriture se fait en tâche de fond.
    /// </summary>
    private ReportReplay? CaptureReplay(long attempt, long steps, RecordedAttempt? ended, HybridAttempt? endedHybrid)
    {
        if (_composed is not { Recorder: { } recorder } composed || _network is not null) return null;
        ReplaySnapshot? commands = ended is { } finished ? recorder.Snapshot(in finished) : recorder.TrySnapshot(attempt, (int)steps);
        if (commands is null) return null;
        HybridReplayRecorder? hybrid = _hybrid;
        HybridAttempt? others = hybrid is null ? null
            : ended is null ? hybrid.TrySnapshot(attempt, steps)
            : endedHybrid is null ? null : hybrid.Snapshot(endedHybrid);
        // Course contre d'autres voitures sans leurs états : le replay ne redonnerait pas l'essai.
        if (hybrid is not null && others is null)
        {
            commands.Dispose();
            return null;
        }
        ReplayHeader header = PlayerReplayHeader();
        VehicleSpawn spawn = composed.Spawn;
        List<HybridParticipant>? participants = others is { IsEmpty: false } ? HybridParticipants() : null;
        HybridTrackFootprint footprint = composed.Session.TrackFootprint;
        return new ReportReplay(path =>
        {
            ReplayFile file = commands.ToFile(header, in spawn, 1f);
            if (participants is not null) file.Hybrid = hybrid!.ToData(others!, participants, in footprint);
            file.Save(path);
        }, () =>
        {
            commands.Dispose();
            if (others is not null) hybrid!.ReleaseSnapshot();
        });
    }

    /// <summary>Contexte du signalement, lu sur la dernière publication (positions ISO, mètres).</summary>
    private ReportDocument ReportOfLatestStep()
    {
        PublishedStep step = LatestStep;
        Vector3 position = step.Vehicle.State.PositionMeters;
        List<ReportOther> others = [];
        for (int i = 0; i < step.OpponentCount; i++)
        {
            OpponentState other = step.Opponents[i];
            float distance = Vector3.Distance(position, other.PositionMeters);
            if (distance < ReportOtherRangeMeters)
                others.Add(new(i, ReportDocument.Meters(other.PositionMeters), other.LinearVelocityMps.Length() * 3.6f, distance));
        }
        int? lap = null;
        RaceStatus race = step.Race;
        if (race.Active && race.Phase != RacingGame.Race.Protocol.RacePhase.Free)
            for (int i = 0; i < race.Count; i++)
                if (race.Entries[i].Participant == 0) lap = Math.Min(race.Entries[i].LapsCompleted + 1, race.TotalLaps);
        TimeProvider clock = _loop?.Clock ?? TimeProvider.System;
        DateTimeOffset now = clock.GetLocalNow();
        return new ReportDocument
        {
            CreatedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)),
            VehicleId = _vehicleId,
            StageId = _stageId,
            Commit = ReportDocument.RunningCommit(),
            SimulationHz = Composed.Session.Rate.FrequencyHz,
            MarkStep = step.Tick,
            Lap = lap,
            StationMeters = _stage.Course.Road.Project(new Vector2(position.X, position.Y)).Station,
            PositionMeters = ReportDocument.Meters(position),
            SpeedKmh = step.Vehicle.State.LinearVelocityMps.Length() * 3.6f,
            Gear = step.Vehicle.State.Gear,
            Others = [.. others],
        };
    }

    private const float ReportOtherRangeMeters = 100f;

    private void WaitForPendingWrite()
    {
        try { _lastWrite?.Wait(TimeSpan.FromSeconds(StopTimeoutSeconds)); }
        catch (AggregateException) { }
    }
}
