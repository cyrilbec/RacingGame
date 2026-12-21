using System.Security.Cryptography;
using RacingGame.Race.Protocol;

namespace RacingGame.Host.Multiplayer;

/// <summary>Clé de partie de l'hôte : tirage et texte base32 (26 caractères) du code de connexion.</summary>
internal static class HostKeys
{
    public static string New() => ConnectionCode.EncodeKey(RandomNumberGenerator.GetBytes(ConnectionCode.KeyBytes));

    public static bool IsValid(string? text) => text is { Length: ConnectionCode.KeyCharacters } && ConnectionCode.TryDecodeKey(text, new byte[ConnectionCode.KeyBytes]);
}
