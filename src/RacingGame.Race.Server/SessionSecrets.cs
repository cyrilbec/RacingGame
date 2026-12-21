using System.Security.Cryptography;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>Source des secrets d'une partie : clé de partie et jetons des participants (contrat-participants.md, section 1).</summary>
public interface ISessionSecrets
{
    void Fill(Span<byte> destination);
}

/// <summary>Production : octets aléatoires du système.</summary>
public sealed class RandomSessionSecrets : ISessionSecrets
{
    public void Fill(Span<byte> destination) => RandomNumberGenerator.Fill(destination);
}

/// <summary>Bancs et tests : octets tirés d'une graine, donc reproductibles.</summary>
public sealed class SeededSessionSecrets(ulong seed) : ISessionSecrets
{
    private DeterministicRandom _random = new(seed);

    public void Fill(Span<byte> destination)
    {
        for (int i = 0; i < destination.Length; i += 8)
        {
            ulong value = _random.NextUInt64();
            for (int j = 0; j < 8 && i + j < destination.Length; j++) destination[i + j] = (byte)(value >> (8 * j));
        }
    }
}
