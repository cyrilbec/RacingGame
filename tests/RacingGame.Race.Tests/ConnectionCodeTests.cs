using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Code de connexion <c>adresse:port:clé</c> (contrat-programmes.md, section 2) : clé en base32 RFC 4648 majuscules sans remplissage.</summary>
public sealed class ConnectionCodeTests
{
    private static byte[] Sequence() => [.. Enumerable.Range(0, 16).Select(i => (byte)i)];

    [Theory(DisplayName = "code de connexion : clé en base32")]
    [InlineData(0, "AAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData(1, "AAAQEAYEAUDAOCAJBIFQYDIOB4")]
    [InlineData(2, "77777777777777777777777774")]
    public void La_cle_est_en_base32(int which, string expected)
    {
        byte[] key = which switch { 0 => new byte[16], 1 => Sequence(), _ => [.. Enumerable.Repeat((byte)0xFF, 16)] };
        Assert.Equal(expected, ConnectionCode.EncodeKey(key));
        byte[] back = new byte[16];
        Assert.True(ConnectionCode.TryDecodeKey(expected, back));
        Assert.Equal(key, back);
    }

    [Fact(DisplayName = "code de connexion : adresse, port et clé lus")]
    public void Le_code_est_lu()
    {
        byte[] key = new byte[16];
        Assert.True(ConnectionCode.TryParse("192.168.1.20:47800:AAAQEAYEAUDAOCAJBIFQYDIOB4", out string address, out int port, key));
        Assert.Equal("192.168.1.20", address);
        Assert.Equal(47800, port);
        Assert.Equal(Sequence(), key);
        Assert.Equal("192.168.1.20:47800:AAAQEAYEAUDAOCAJBIFQYDIOB4", ConnectionCode.Format(address, port, key));
        Assert.True(ConnectionCode.TryParse("ma-machine:47800:aaaqeayeaudaocajbifqydiob4", out address, out port, key));
        Assert.Equal("ma-machine", address);
    }

    [Theory(DisplayName = "code de connexion : refus")]
    [InlineData("192.168.1.20:47800:AAAQEAYEAUDAOCAJBIFQYDIOB")]       // clé de 25 caractères
    [InlineData("192.168.1.20:0:AAAQEAYEAUDAOCAJBIFQYDIOB4")]          // port 0
    [InlineData("192.168.1.20:70000:AAAQEAYEAUDAOCAJBIFQYDIOB4")]      // port hors bornes
    [InlineData("192.168.1.20:47800:1AAQEAYEAUDAOCAJBIFQYDIOB4")]      // « 1 » hors de l'alphabet
    [InlineData("47800:AAAQEAYEAUDAOCAJBIFQYDIOB4")]                   // pas d'adresse
    [InlineData("")]
    public void Un_code_mal_forme_est_refuse(string text) => Assert.False(ConnectionCode.TryParse(text, out _, out _, new byte[16]));
}
