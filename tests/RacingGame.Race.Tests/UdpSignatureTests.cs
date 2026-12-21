using RacingGame.Race.Udp;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 140, prompt 02 (contrat-udp.md, section 4) : clé et signature des trames fiables.</summary>
public sealed class UdpSignatureTests
{
    private static byte[] Token() => Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();

    private static byte[] SessionKey() => Enumerable.Repeat((byte)0xFF, 16).ToArray();

    private static byte[] Key(byte[] token)
    {
        byte[] key = new byte[FrameSigner.KeyBytes];
        FrameSigner.DeriveKey(token, SessionKey(), key);
        return key;
    }

    [Fact(DisplayName = "udp : la clé de signature dérivée du jeton et de la clé de partie vaut la valeur du contrat")]
    public void KeyMatchesContract() =>
        Assert.Equal("c89ffb1e5c8fbda047eb19e4ac9c9198d3f6015e8c60203f41d41388fc3916c8", Convert.ToHexStringLower(Key(Token())));

    [Fact(DisplayName = "udp : la signature de la trame 01 02 03 04 05 vaut la valeur du contrat (16 octets)")]
    public void SignatureMatchesContract()
    {
        byte[] signature = new byte[FrameSigner.SignatureBytes];
        FrameSigner.Sign(Key(Token()), [1, 2, 3, 4, 5], signature);
        Assert.Equal("86e658cbdf64c4738d9236127b9be305", Convert.ToHexStringLower(signature));
        Assert.True(FrameSigner.Verify(Key(Token()), [1, 2, 3, 4, 5], signature));
    }

    [Fact(DisplayName = "udp : une trame modifiée d'un bit, une signature modifiée ou la clé d'un autre pair sont refusées")]
    public void TamperedFramesAreRefused()
    {
        byte[] key = Key(Token());
        byte[] frame = [1, 2, 3, 4, 5];
        byte[] signature = new byte[FrameSigner.SignatureBytes];
        FrameSigner.Sign(key, frame, signature);

        byte[] flipped = [1, 2, 3, 4, 5 ^ 0x10];
        Assert.False(FrameSigner.Verify(key, flipped, signature));

        byte[] badSignature = (byte[])signature.Clone();
        badSignature[15] ^= 1;
        Assert.False(FrameSigner.Verify(key, frame, badSignature));
        Assert.False(FrameSigner.Verify(key, frame, signature.AsSpan(0, 15)));

        byte[] otherToken = Token();
        otherToken[0] ^= 1;
        Assert.False(FrameSigner.Verify(Key(otherToken), frame, signature));
    }
}
