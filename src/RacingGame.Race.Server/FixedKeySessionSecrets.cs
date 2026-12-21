namespace RacingGame.Race.Server;

/// <summary>
/// Hébergement : la clé de partie est celle du code de connexion donné aux autres joueurs (premier tirage, 16 octets) ; les jetons des participants sont ensuite tirés
/// par <paramref name="tokens"/> (<see cref="RandomSessionSecrets"/> par défaut). Le serveur tire la clé en premier, à <c>UseSessionSecrets</c>.
/// </summary>
public sealed class FixedKeySessionSecrets : ISessionSecrets
{
    private readonly byte[] _key;
    private readonly ISessionSecrets _tokens;
    private bool _keyGiven;

    public FixedKeySessionSecrets(ReadOnlySpan<byte> key, ISessionSecrets? tokens = null)
    {
        if (key.Length != 16) throw new ArgumentException("La clé de partie fait 16 octets.", nameof(key));
        _key = key.ToArray();
        _tokens = tokens ?? new RandomSessionSecrets();
    }

    public void Fill(Span<byte> destination)
    {
        if (!_keyGiven)
        {
            _keyGiven = true;
            if (destination.Length == _key.Length)
            {
                _key.CopyTo(destination);
                return;
            }
        }
        _tokens.Fill(destination);
    }
}
