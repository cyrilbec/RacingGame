using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 136, prompt 02 : aller-retour d'un <see cref="OpponentState"/> par <see cref="CarStateMessage"/>.</summary>
public sealed class RaceStateCodecTests
{
    [Fact]
    public void Aller_retour_conserve_tous_les_champs()
    {
        DamageZoneValues crush = default;
        for (int i = 0; i < DamageZoneValues.Length; i++) crush[i] = .01f * (i + 1);
        OpponentState state = new(new Vector3(1, 2, 3), Quaternion.Normalize(new Quaternion(.1f, .2f, .3f, .9f)), new Vector3(4, 5, 6),
            new Vector4(1, 2, 3, 4), new Vector4(.1f, .2f, 0, 0), new Vector4(.01f, .02f, .03f, .04f))
        {
            WaterSprayKgPerS = new Vector4(.5f, 0, 0, .7f),
            WaterDepthMeters = new Vector4(.01f, 0, .02f, 0),
            OffRoadShare01 = .25f,
            WetTarmac = true,
            BrakeLightOn = true,
            CrushMeters = crush,
            BrokenWheelMask = 5,
            SplitterDetached = true,
            WingDetached = true,
        };
        MessageHeader header = new(new ParticipantId(1), ParticipantId.Local, 42, 0, 0);
        CarStateMessage message = RaceStateCodec.ToMessage(in state, in header, new ParticipantId(1));
        OpponentState back = RaceStateCodec.ToOpponentState(in message);
        Assert.True(state.SameAs(in back));
        Assert.Equal(new ParticipantId(1), message.Car);
    }

    [Fact]
    public void Etat_par_defaut_aller_retour()
    {
        OpponentState state = default;
        CarStateMessage message = RaceStateCodec.ToMessage(in state, default, ParticipantId.Local);
        OpponentState back = RaceStateCodec.ToOpponentState(in message);
        Assert.True(state.SameAs(in back));
    }
}
