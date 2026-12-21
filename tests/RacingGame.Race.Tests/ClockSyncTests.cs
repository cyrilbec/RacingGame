using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 138, prompt 03 (contrat-transport.md, section 5) : estimation, synchronisation initiale et régulateur de l'horloge.</summary>
public sealed class ClockSyncTests
{
    // Anneau plein de Pong de rtt 200 et d'écart exact "offset" (reçus aux pas 1 000 + 100·i), puis synchronisation à 20 Pong.
    private static ClockSync Synchronized(long offset, out long lastLocal)
    {
        ClockSync sync = new(1000);
        lastLocal = 0;
        for (int i = 0; i < ClockSync.InitialSamples; i++)
        {
            long r = 1000 + 100 * i, c = r - 200;
            sync.OnPong(c, r + offset - 100, r);
            lastLocal = r;
        }
        return sync;
    }

    [Fact(DisplayName = "horloge : à moins de 10 Hz, un Ping reste posé à chaque pas (intervalle d'au moins 1, pas de division par zéro)")]
    public void IntervalleDePingJamaisNul()
    {
        ClockSync sync = new(5);
        Assert.True(sync.PingIntervalSteps >= 1);
        ClockedConnection connection = new(new InMemoryRaceLink(new RaceLinkOptions(1, 1)).Client(ParticipantId.Local), sync);
        Assert.Equal(0, connection.Drain(5, new NullSink()));
    }

    private sealed class NullSink : IRaceMessageSink
    {
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message) { }
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
    }

    [Fact(DisplayName = "horloge : Pong(100, 5 000) reçu au pas 300 donne un aller-retour de 200 et un écart de 4 800")]
    public void CasDuContrat()
    {
        ClockSync sync = new(1000);
        sync.OnPong(100, 5000, 300);
        Assert.Equal(200, sync.BestRtt);
        Assert.Equal(4800, sync.Estimate);
    }

    [Fact(DisplayName = "horloge : l'estimation est la moyenne des écarts des 4 plus petits aller-retour (150 à 153, écarts 4 790, 4 792, 4 788, 4 790)")]
    public void MoyenneDesQuatreMeilleurs()
    {
        ClockSync sync = new(1000);
        long[] rtt = [150, 151, 152, 153];
        long[] off = [4790, 4792, 4788, 4790];
        for (int i = 0; i < 4; i++)
        {
            long r = 1000 + rtt[i];
            sync.OnPong(1000, (long)(off[i] + r - rtt[i] / 2d), r);
        }
        for (int i = 0; i < 20; i++) sync.OnPong(1000, 5000, 1000 + 200 + i);
        Assert.Equal(150, sync.BestRtt);
        Assert.Equal(4790, sync.Estimate, 0.5);   // rtt impairs : serverStep entier, écart à 0,5 près
    }

    [Fact(DisplayName = "horloge : un échantillon sorti de l'anneau de 32 n'est plus retenu")]
    public void SortieDeLAnneau()
    {
        ClockSync sync = new(1000);
        sync.OnPong(0, 10, 50);                                       // rtt 50, plus petit
        for (int i = 0; i < ClockSync.RingSize; i++) sync.OnPong(0, 10, 100 + i);
        Assert.Equal(100, sync.BestRtt);
    }

    [Fact(DisplayName = "horloge : à égalité d'aller-retour, les échantillons les plus récents sont retenus")]
    public void EgaliteLesPlusRecents()
    {
        ClockSync sync = new(1000);
        for (int i = 0; i < 6; i++) sync.OnPong(1000, 5000 + 100 * i + 100, 1200);   // rtt 200, écart 4 800 + 100·i + ... croissant
        // Les 4 derniers (i = 2..5) : écarts offset_i = 5000 + 100·i + 100 + 100 − 1200.
        double expected = (4000 + 100 * 2 + 4000 + 100 * 3 + 4000 + 100 * 4 + 4000 + 100 * 5) / 4d;
        Assert.Equal(expected, sync.Estimate);
    }

    [Fact(DisplayName = "horloge : synchronisation initiale après 20 Pong, une seule fois")]
    public void SynchronisationInitiale()
    {
        ClockSync sync = new(1000);
        for (int i = 0; i < ClockSync.InitialSamples - 1; i++)
        {
            sync.OnPong(100 + i, 5000, 300 + i);
            Assert.False(sync.Synchronized);
            Assert.Equal(0, sync.Rate);
        }
        sync.OnPong(110, 5000, 310);
        Assert.True(sync.Synchronized);
        Assert.Equal((long)Math.Round(sync.Estimate), sync.StepOffset);
        long fixedOffset = sync.StepOffset;
        sync.OnPong(400, 9000, 600);
        Assert.Equal(fixedOffset, sync.StepOffset);
    }

    [Fact(DisplayName = "horloge : un écart de 10 pas et I nul donne une cadence de 0,001")]
    public void CadenceProportionnelle()
    {
        ClockSync sync = Synchronized(0, out long last);
        long offset = sync.StepOffset;
        // Quatre Pong de rtt 2 (plus petits) à écart offset + 10, au même pas local que le dernier : dt = 0, I = 0.
        for (int i = 0; i < 4; i++) sync.OnPong(last - 2, last - 1 + offset + 10, last);
        Assert.Equal(offset + 10, sync.Estimate);
        Assert.Equal(0.001, sync.Rate, 12);
    }

    [Fact(DisplayName = "horloge : un écart de 100 pas donne une cadence bornée à +0,005, et -100 à -0,005")]
    public void CadenceBornee()
    {
        ClockSync sync = Synchronized(0, out long last);
        long offset = sync.StepOffset;
        for (int i = 0; i < 4; i++) sync.OnPong(last - 2, last - 1 + offset + 100, last);
        Assert.Equal(0.005, sync.Rate);
        sync = Synchronized(0, out last);
        offset = sync.StepOffset;
        for (int i = 0; i < 4; i++) sync.OnPong(last - 2, last - 1 + offset - 100, last);
        Assert.Equal(-0.005, sync.Rate);
    }

    [Fact(DisplayName = "horloge : le Pong rend le pas du client et pose le pas du serveur")]
    public void Reponse()
    {
        ClockMessage ping = new(new MessageHeader(new ParticipantId(3), ParticipantId.Server, 250, 0, 0), ClockKind.Ping, 250, 0);
        ClockMessage pong = ClockSync.Reply(in ping, 777);
        Assert.Equal(ClockKind.Pong, pong.Kind);
        Assert.Equal(250, pong.ClientStep);
        Assert.Equal(777, pong.ServerStep);
        Assert.Equal(new ParticipantId(3), pong.Header.To);
    }
}
