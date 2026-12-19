namespace RacingGame.Host;

/// <summary>Replie un instantané de carte de route (gomme, eau) dans un tampon de texture.</summary>
internal delegate void RoadMapFold<in TSnapshot>(TSnapshot snapshot, Span<byte> pixels);

/// <summary>
/// Repli des cartes de route hors du fil principal : sur Sebring, la gomme (12 000 × 192 cases, 6,9 Mo) prenait 8 à 9 ms au fil du moteur
/// quatre fois par seconde. Le travailleur replie l'instantané le plus récent dans un tampon privé ; <see cref="Update"/> recopie le
/// résultat dans le tampon publié (une copie, 0,3 ms) et n'annonce sa révision qu'alors. La carte affichée a donc une image de retard
/// sur la publication de la simulation, et le tampon publié n'est jamais écrit hors du fil qui appelle <c>Tick</c>.
/// Les instantanés viennent d'un anneau de trois (<c>TrackRubberState</c>, <c>TrackWaterState</c>) : celui qu'on replie n'est réécrit
/// qu'après deux publications plus récentes ; dans ce cas, le repli est jeté et repris sur la plus récente.
/// </summary>
internal sealed class RoadMapFolder<TSnapshot> : IDisposable where TSnapshot : class
{
    private readonly BackgroundWorker _worker;
    private readonly Func<TSnapshot, int> _version;
    private readonly RoadMapFold<TSnapshot> _fold;
    private TSnapshot? _folding;
    private int _foldingVersion, _length;
    private byte[] _folded = [];

    public RoadMapFolder(Func<TSnapshot, int> version, RoadMapFold<TSnapshot> fold, string name)
    {
        _version = version;
        _fold = fold;
        _worker = new BackgroundWorker(Fold, name);
    }

    /// <summary>Version de l'instantané présent dans le tampon publié (-1 : aucun).</summary>
    public int Version { get; private set; } = -1;

    /// <summary>
    /// Repli au fil de l'appelant (hôte sous horloge virtuelle ou à pas fixe) : même retard d'une image qu'avec le travailleur, mais la
    /// révision publiée ne dépend plus de sa vitesse. Faux en jeu.
    /// </summary>
    public bool Synchronous { get; set; }

    private Exception? _syncFailure;

    // Exécuté par le travailleur : l'instantané et la longueur sont déposés avant le lancement.
    private void Fold() => _fold(_folding!, _folded.AsSpan(0, _length));

    /// <summary>
    /// À chaque image, au fil de <c>Tick</c> : publie un repli fini dans <paramref name="target"/>, en lance un sur <paramref name="latest"/>
    /// s'il est plus récent. Rend la révision du tampon publié (0 sans instantané ou tant qu'aucun repli n'a abouti).
    /// </summary>
    public uint Update(TSnapshot? latest, Span<byte> target)
    {
        if (_folding is { } folding && _worker.IsIdle)
        {
            _folding = null;
            bool intact = _worker.Failure is null && _syncFailure is null && _version(folding) == _foldingVersion
                && (latest is null || _version(latest) - _foldingVersion < 2) && _length == target.Length;
            if (intact)
            {
                _folded.AsSpan(0, _length).CopyTo(target);
                Version = _foldingVersion;
            }
        }
        if (latest is null) return 0u;
        if (_folding is null && _version(latest) != Version)
        {
            _length = target.Length;
            if (_folded.Length < _length) _folded = new byte[_length];
            _folding = latest;
            _foldingVersion = _version(latest);
            if (!Synchronous) _worker.Run();
            else
            {
                _syncFailure = null;
                try { Fold(); }
                catch (Exception exception) { _syncFailure = exception; }
            }
        }
        return Version < 0 ? 0u : (uint)Version;
    }

    public void Dispose() => _worker.Dispose();
}
