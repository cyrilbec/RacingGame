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

    // Un Pong au pas local "local" pour un Ping parti au pas "client", aller de "toServer" pas et retour de "toClient" pas, serveur en avance de "offset".
    private static void Pong(ClockSync sync, long client, long toServer, long toClient, long offset) =>
        sync.OnPong(client, client + toServer + offset, client + toServer + toClient);

    [Fact(DisplayName = "horloge : 20 Pong de 7 s d'aller-retour ne fixent pas l'écart ; les quatre premiers Pong de 0,2 s le fixent à ±1 pas de la vérité")]
    public void PremiereSynchronisationApresUnRetourRetarde()
    {
        const long truth = 7000;
        ClockSync sync = new(1000);
        long c = 0;
        for (int i = 0; i < 20; i++) { c += 100; Pong(sync, c, 100, 6900, truth); }
        Assert.False(sync.Synchronized);
        Assert.Equal(0, sync.StepOffset);
        for (int i = 0; i < 3; i++) { c += 100; Pong(sync, c, 100, 100, truth); Assert.False(sync.Synchronized); }
        c += 100;
        Pong(sync, c, 100, 100, truth);
        Assert.True(sync.Synchronized);
        Assert.InRange(sync.StepOffset, truth - 1, truth + 1);
        Assert.Equal(0, sync.Resyncs);
    }

    [Theory(DisplayName = "horloge : un saut de 1,5 s de l'horloge locale recale l'écart à ±1 pas en moins d'une seconde")]
    [InlineData(1500)]
    [InlineData(-1500)]
    public void RecalageApresUnSaut(int jump)
    {
        const long truth = 4000;
        ClockSync sync = Synchronized(truth, out long last);
        Assert.InRange(sync.StepOffset, truth - 1, truth + 1);
        // Le client a perdu (jump > 0 : le serveur est plus loin) ou gagné des pas : le vrai écart change de "jump" ; un Ping tous les 100 pas, rtt 200.
        long c = last;
        long jumped = truth + jump;
        int pongs = 0;
        while (sync.Resyncs == 0 && pongs < 10) { c += 100; Pong(sync, c, 100, 100, jumped); pongs++; }
        Assert.Equal(1, sync.Resyncs);
        Assert.True(pongs <= 10, "moins d'une seconde (un Ping tous les 100 pas à 1 000 Hz)");
        Assert.InRange(sync.StepOffset, jumped - 1, jumped + 1);
        for (int i = 0; i < 20; i++) { c += 100; Pong(sync, c, 100, 100, jumped); }
        Assert.Equal(1, sync.Resyncs);
        Assert.InRange(sync.StepOffset, jumped - 1, jumped + 1);
        Assert.InRange(sync.Rate, -0.0005, 0.0005);
    }

    [Fact(DisplayName = "horloge : 10 000 Pong à la gigue de référence (100 ms ± 20 ms, 2 % de perte) ne recalent jamais l'horloge")]
    public void LaGigueDeReferenceNeRecalePas()
    {
        const long truth = 3000;
        Random random = new(20261221);
        ClockSync sync = new(1000);
        long c = 0;
        int pongs = 0;
        while (pongs < 10_000)
        {
            c += 100;
            if (random.NextDouble() < 0.02) continue;
            long toServer = 80 + random.Next(41), toClient = 80 + random.Next(41);
            Pong(sync, c, toServer, toClient, truth);
            pongs++;
        }
        Assert.True(sync.Synchronized);
        Assert.Equal(0, sync.Resyncs);
        Assert.InRange(sync.StepOffset, truth - 20, truth + 20);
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
