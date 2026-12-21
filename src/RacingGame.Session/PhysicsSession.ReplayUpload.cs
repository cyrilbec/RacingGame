using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>Envoi du replay au serveur après l'arrivée du joueur, en mode réseau (contrat-verification.md, section 1).</summary>
public sealed partial class PhysicsSession
{
    private ReplayUpload? _upload;
    private VehicleSpawn _attemptSpawn;

    /// <summary>L'envoi du replay de cette session ; null sans <see cref="ConfigureReplayUpload"/>.</summary>
    public ReplayUpload? ReplayUpload => _upload;

    /// <summary>
    /// Après l'arrivée du joueur, la session écrit son replay (commandes et section hybride) et l'envoie au serveur. À appeler après <see cref="ConfigureRace"/> ; l'enregistreur
    /// des commandes doit envelopper le pilote de la session et l'enregistreur hybride être posé par <see cref="HybridRecorder"/>.
    /// </summary>
    public void ConfigureReplayUpload(ReplayUpload upload)
    {
        _upload = upload ?? throw new ArgumentNullException(nameof(upload));
        if (_connection is null) throw new InvalidOperationException("L'envoi du replay demande ConfigureRace.");
    }

    // Retenue de la voiture qui attend la piste : le replay envoyé commence au pas 1, la retenue y figure comme une commande.
    private DriverInputs HeldCommand(in DriverStep step)
    {
        _upload?.Commands.RecordImposed(in step, HoldCommand);
        return HoldCommand;
    }

    private void ResetReplayUpload(in VehicleSpawn spawn)
    {
        _attemptSpawn = spawn;
        _upload?.Reset();
        if (_remote is { } remote) remote.LocalFinished = false;
    }

    // A chaque pas, après l'état posté : l'arrivée écrit le fichier, puis chaque pas poste ses morceaux.
    private void StepReplayUpload(IRaceConnection connection, long step)
    {
        ReplayUpload upload = _upload!;
        if (!upload.Started)
        {
            if (_remote is not { LocalFinished: true }) return;
            WriteReplayUpload(upload, step);
        }
        upload.Pump(connection, step);
    }

    private void WriteReplayUpload(ReplayUpload upload, long step)
    {
        FlushHybridRecording();
        ReplayFile file = upload.Commands.ToFile(upload.Header, in _attemptSpawn);
        if (_hybrid is { } recorder)
        {
            if (recorder.Seal() is { } attempt)
            {
                file.Hybrid = recorder.ToData(attempt, ReplayParticipants(upload, recorder), TrackFootprint);
                recorder.Return(attempt);
            }
            // The race is over for the file: nothing more is recorded.
            _hybrid = null;
        }
        MemoryStream stream = new(1 << 20);
        file.Write(stream);
        upload.Begin(stream.GetBuffer(), (int)stream.Length, file.StepCount, step);
    }

    // The cars of the race as the replay knows them: the player first, then the others by slot (their identifier in the replay is the slot + 1, as the recording wrote it).
    private List<HybridParticipant> ReplayParticipants(ReplayUpload upload, HybridReplayRecorder recorder)
    {
        List<HybridParticipant> list = [];
        if (PlayerDescription is { } own)
            list.Add(new HybridParticipant(0, upload.VehicleId, upload.LiveryId, upload.VehicleSha256, HybridParticipant.ToBytes(in own)));
        RemoteCarSet remote = _remote!;
        for (int slot = 0; slot < remote.Count; slot++)
        {
            if (!remote.IsPresent(slot) || recorder.Description(remote.IdOf(slot).Value) is not { } description) continue;
            list.Add(new HybridParticipant((byte)(slot + 1), "", "", "", HybridParticipant.ToBytes(in description)));
        }
        return list;
    }
}
