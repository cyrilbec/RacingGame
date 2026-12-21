using System.Collections.Concurrent;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

// Vérification des tours par re-simulation du replay du client (contrat-verification.md) : le serveur garde les états reçus des humains pendant la course,
// assemble le replay qu'ils envoient après leur arrivée, le re-simule dans un thread de fond et annule les tours que le replay ne redonne pas.
public sealed partial class RaceServer
{
    private const byte PhaseRacing = 0, PhaseArrived = 1, PhaseVerifying = 2, PhaseSettled = 3;

    /// <summary>Secondes après l'arrivée d'un humain au bout desquelles un replay absent laisse ses tours non vérifiés.</summary>
    public const int ReplayWaitSeconds = 60;

    private LapVerificationContent? _verification;
    private readonly VerifiedTrace?[] _traces = new VerifiedTrace?[ParticipantId.MaxParticipants];
    private readonly ReplayAssembly?[] _assemblies = new ReplayAssembly?[ParticipantId.MaxParticipants];
    private readonly byte[] _verifyPhase = new byte[ParticipantId.MaxParticipants];
    private readonly long[] _arrivedStep = new long[ParticipantId.MaxParticipants];
    private readonly LapVerificationResult?[] _lapResults = new LapVerificationResult?[ParticipantId.MaxParticipants];
    private readonly ConcurrentQueue<LapVerificationResult> _verifyResults = new();
    private CancellationTokenSource _verifyCancel = new();
    private int _verifyGeneration;

    /// <summary>
    /// Active la vérification des tours : le contenu du serveur (circuit, véhicules, gomme de départ) sert à re-simuler le replay de chaque humain. Sans poignée de main, sans tours
    /// ou sans fréquence, rien n'est vérifié. À appeler avant la première remise à zéro.
    /// </summary>
    public void UseVerification(LapVerificationContent content) => _verification = content ?? throw new ArgumentNullException(nameof(content));

    /// <summary>Contenu de la vérification des tours ; null tant que <see cref="UseVerification"/> n'a pas été appelé (rien n'est vérifié).</summary>
    public LapVerificationContent? VerificationContent => _verification;

    /// <summary>Résultat de la vérification des tours du participant, null tant qu'elle n'est pas finie.</summary>
    public LapVerificationResult? LapVerification(ParticipantId participant) => participant.Value < _lapResults.Length ? _lapResults[participant.Value] : null;

    /// <summary>États gardés du participant pour la vérification ; null s'il n'en a pas.</summary>
    public VerifiedTrace? TraceOf(ParticipantId participant) => participant.Value < _traces.Length ? _traces[participant.Value] : null;

    /// <summary>Où en est la réception du replay du participant ; <see cref="AssemblyState.Empty"/> s'il n'a rien envoyé.</summary>
    public AssemblyState ReplayStateOf(ParticipantId participant) =>
        participant.Value < _assemblies.Length && _assemblies[participant.Value] is { } assembly ? assembly.State : AssemblyState.Empty;

    // The trace of a human: allocated at its handshake (or at the reset), not in the step.
    private void PrepareTrace(int id)
    {
        if (_verification is null || _secrets is null || Director.Laps == 0 || Hz <= 0 || _traces[id] is not null) return;
        _traces[id] = new VerifiedTrace(Director.Laps, Hz);
    }

    private void ResetVerification()
    {
        _verifyCancel.Cancel();
        _verifyCancel.Dispose();
        _verifyCancel = new CancellationTokenSource();
        _verifyGeneration++;
        while (_verifyResults.TryDequeue(out _)) { }
        Array.Clear(_traces);
        Array.Clear(_assemblies);
        Array.Clear(_verifyPhase);
        Array.Clear(_arrivedStep);
        Array.Clear(_lapResults);
        if (_verification is null) return;
        for (int id = 0; id < _tokenSet.Length; id++)
            if (_tokenSet[id]) PrepareTrace(id);
    }

    // A state received during the race: kept when it is 0.1 s after the last one kept (the crossing states are kept by StepVerification).
    private void KeepState(int id, in CarStateMessage message)
    {
        if (_traces[id] is { } trace && _verifyPhase[id] == PhaseRacing && Director.IsRacing) trace.Offer(message.Header.EmitStep, message.State);
    }

    // After the director: the crossings and the arrivals, the replays that are complete or late, the verifications that are done.
    private void StepVerification()
    {
        if (_verification is null) return;
        while (_verifyResults.TryDequeue(out LapVerificationResult? result)) ApplyVerification(result);
        for (int id = 0; id < _traces.Length; id++)
        {
            if (_traces[id] is not { } trace) continue;
            switch (_verifyPhase[id])
            {
                case PhaseRacing:
                    int laps = Director.LapsOf(id);
                    // The state that crossed the line closes the lap.
                    while (trace.Laps < laps && _hasState[id] && trace.EndLap(_state[id].Header.EmitStep, _state[id].State)) { }
                    if (Director.IsFinished(id))
                    {
                        _verifyPhase[id] = PhaseArrived;
                        _arrivedStep[id] = _step;
                    }
                    break;
                case PhaseArrived:
                    WaitForReplay(id, trace);
                    break;
            }
        }
    }

    private void WaitForReplay(int id, VerifiedTrace trace)
    {
        ReplayAssembly? assembly = _assemblies[id];
        switch (assembly?.State)
        {
            case AssemblyState.Complete:
                long doneStep = assembly.DoneStep;
                byte[] file = assembly.Take();
                _verifyPhase[id] = PhaseVerifying;
                LapVerifier.Start(new ParticipantId((byte)id), _verifyGeneration, file, doneStep, trace, _verification!, Hz, _verifyResults, _verifyCancel.Token);
                break;
            case AssemblyState.TooBig:
                Settle(id, 1, "replay au-delà de 256 Mio");
                break;
            case AssemblyState.Rejected:
                Settle(id, 2, "replay refusé : morceaux incohérents, incomplet ou SHA-256 faux");
                break;
            default:
                if (_step - _arrivedStep[id] >= (long)ReplayWaitSeconds * Hz) Settle(id, 0, $"aucun replay {ReplayWaitSeconds} s après l'arrivée");
                break;
        }
    }

    // The laps stay counted and are marked unverified: the replay is absent, too big or refused.
    private void Settle(int id, int reason, string detail)
    {
        _verifyPhase[id] = PhaseSettled;
        Director.MarkUnverified(id);
        _lapResults[id] = new LapVerificationResult(new ParticipantId((byte)id), _verifyGeneration, reason, VerificationMode.Exact, [], 0, 0, 0, null, detail);
        Emit(RaceEventKind.LapsUnverified, id, reason);
    }

    // The verdict of the thread: each lap is verified or voided, the voided laps leave the count and the standings go out again.
    private void ApplyVerification(LapVerificationResult result)
    {
        if (result.Generation != _verifyGeneration) return;
        int id = result.Participant.Value;
        _lapResults[id] = result;
        _verifyPhase[id] = PhaseSettled;
        if (result.IsUnverified)
        {
            Director.MarkUnverified(id);
            Emit(RaceEventKind.LapsUnverified, id, result.UnverifiedReason);
            return;
        }
        int voided = 0;
        for (int lap = 1; lap <= result.Laps.Length; lap++)
        {
            if (result.Laps[lap - 1]) Emit(RaceEventKind.LapVerified, id, lap);
            else
            {
                voided++;
                Emit(RaceEventKind.LapVoided, id, lap);
            }
        }
        Director.VoidLaps(id, voided);
        // Laps the trace could not hold (it was full) stay counted and are marked.
        if (_traces[id] is { Overflowed: true } || Director.LapsOf(id) + voided > result.Laps.Length)
        {
            Director.MarkUnverified(id);
            Emit(RaceEventKind.LapsUnverified, id, 2);
        }
    }

    private void Emit(RaceEventKind kind, int subject, int value) =>
        Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, _step, 0, 0), kind, new ParticipantId((byte)subject), value));

    // The pieces of the replay of a human, in the order of the reliable channel.
    private void OnReplayPayload(in PayloadMessage message, ReadOnlySpan<byte> payload, ParticipantId from)
    {
        int id = from.Value;
        if (_verification is null || id >= _traces.Length || _traces[id] is null || _verifyPhase[id] >= PhaseVerifying) return;
        ReplayAssembly assembly = _assemblies[id] ??= new ReplayAssembly();
        if (message.Kind == PayloadKind.ReplayChunk) assembly.OnChunk(payload);
        else assembly.OnDone(message.Step, payload);
    }

    private void DisposeVerification()
    {
        _verifyCancel.Cancel();
    }
}
