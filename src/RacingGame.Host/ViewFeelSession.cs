using RacingGame.Frontend.Settings;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>
/// Réglages de ressenti de la vue (<c>view-feel.json</c>) tenus par le service de commandes : le catalogue d'options les écrit, le jeu les
/// relit à chaque image par <see cref="Revision"/>. Écrit sur le fil de l'interface ou du moteur, lu sur celui du moteur.
/// </summary>
internal sealed class ViewFeelSession(string directory)
{
    private ViewFeelSettings _current = ViewFeelSettings.Load(directory);
    private long _revision;
    private int _recenter;

    public ViewFeelSettings Current => _current;

    /// <summary>Augmente à chaque changement de réglage.</summary>
    public long Revision => Volatile.Read(ref _revision);

    /// <summary>Applique le changement, normalise et enregistre ; faux si le fichier n'a pas pu être écrit (la valeur reste appliquée pour la partie).</summary>
    public bool Update(Func<ViewFeelSettings, ViewFeelSettings> change)
    {
        ViewFeelSettings next = change(_current).Normalized();
        _current = next;
        Interlocked.Increment(ref _revision);
        return next.Save(directory);
    }

    /// <summary>Demande de recentrage du suivi de tête (action assignable ou option) : prise en compte à la prochaine image.</summary>
    public void RequestRecenter() => Volatile.Write(ref _recenter, 1);

    public bool TakeRecenter() => Interlocked.Exchange(ref _recenter, 0) != 0;

    // Récepteur OpenTrack : créé et fermé par le fil du moteur seulement, quand les réglages changent.
    private OpenTrackReceiver? _receiver;
    private long _syncedRevision = -1;

    /// <summary>Récepteur du suivi de tête ; null tant que le suivi est désactivé ou que le port n'a pas pu s'ouvrir.</summary>
    public OpenTrackReceiver? Receiver => _receiver;

    /// <summary>Fil du moteur, à chaque image : ouvre, ferme ou rouvre le récepteur quand le réglage (activation, port, interfaces) a changé.</summary>
    public void SyncReceiver(Action<string>? warn)
    {
        long revision = Revision;
        if (revision == _syncedRevision) return;
        _syncedRevision = revision;
        ViewFeelSettings settings = _current;
        if (_receiver is not null && (!settings.HeadTracking || _receiver.Port != settings.HeadTrackingPort
            || _receiver.AllInterfaces != settings.HeadTrackingAllInterfaces))
            CloseReceiver(keepRevision: true);
        if (!settings.HeadTracking || _receiver is not null) return;
        _receiver = OpenTrackReceiver.TryStart(settings.HeadTrackingPort, settings.HeadTrackingAllInterfaces, out string? error);
        if (_receiver is null) warn?.Invoke($"Suivi de tête : port UDP {settings.HeadTrackingPort} indisponible ({error}).");
    }

    /// <summary>Ferme le récepteur (fin de partie) ; le prochain <see cref="SyncReceiver"/> le rouvre si le réglage l'exige.</summary>
    public void CloseReceiver(bool keepRevision = false)
    {
        _receiver?.Dispose();
        _receiver = null;
        if (!keepRevision) _syncedRevision = -1;
    }
}
