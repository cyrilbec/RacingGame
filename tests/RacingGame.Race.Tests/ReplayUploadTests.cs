using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 140, prompt 07 (contrat-verification.md, section 1) : assemblage du replay reçu par morceaux, trace vérifiable et comparaison des états.</summary>
public sealed class ReplayUploadTests
{
    private static byte[] File(int length)
    {
        byte[] file = new byte[length];
        new Random(7).NextBytes(file);
        return file;
    }

    private static byte[] Chunk(byte[] file, int offset, int total)
    {
        int length = Math.Min(ReplayPayloads.ChunkBytes, file.Length - offset);
        byte[] payload = new byte[ReplayPayloads.ChunkHeaderBytes + length];
        ReplayPayloads.WriteChunk(payload, offset, total, file.AsSpan(offset, length));
        return payload;
    }

    private static void Send(ReplayAssembly assembly, byte[] file, bool reversed = false)
    {
        int count = (file.Length + ReplayPayloads.ChunkBytes - 1) / ReplayPayloads.ChunkBytes;
        for (int i = 0; i < count; i++)
        {
            int index = reversed ? count - 1 - i : i;
            assembly.OnChunk(Chunk(file, index * ReplayPayloads.ChunkBytes, file.Length));
        }
    }

    [Fact(DisplayName = "replay reçu : des morceaux dans l'ordre, puis le bon SHA-256, donnent le fichier entier et le pas annoncé")]
    public void AssemblageDansLOrdre()
    {
        byte[] file = File(3 * ReplayPayloads.ChunkBytes + 123);
        ReplayAssembly assembly = new();
        Send(assembly, file);
        Assert.Equal(AssemblyState.Receiving, assembly.State);
        assembly.OnDone(91_234, ReplayPayloads.Hash(file));
        Assert.Equal(AssemblyState.Complete, assembly.State);
        Assert.Equal(91_234, assembly.DoneStep);
        Assert.Equal(file, assembly.File);
        Assert.Equal(file, assembly.Take());
        Assert.Equal(AssemblyState.Empty, assembly.State);
    }

    [Fact(DisplayName = "replay reçu : un morceau en double est ignoré et l'ordre des décalages n'importe pas")]
    public void MorceauxEnDoubleEtDesordonnes()
    {
        byte[] file = File(2 * ReplayPayloads.ChunkBytes + 1);
        ReplayAssembly assembly = new();
        Send(assembly, file, reversed: true);
        assembly.OnChunk(Chunk(file, 0, file.Length));
        assembly.OnDone(5, ReplayPayloads.Hash(file));
        Assert.Equal(AssemblyState.Complete, assembly.State);
        Assert.Equal(file, assembly.File);
    }

    [Fact(DisplayName = "replay reçu : un SHA-256 faux refuse le fichier (LapsUnverified, valeur 2)")]
    public void ShaFaux()
    {
        byte[] file = File(2 * ReplayPayloads.ChunkBytes);
        ReplayAssembly assembly = new();
        Send(assembly, file);
        byte[] sha = ReplayPayloads.Hash(file);
        sha[0] ^= 1;
        assembly.OnDone(5, sha);
        Assert.Equal(AssemblyState.Rejected, assembly.State);
        Assert.Throws<InvalidOperationException>(() => assembly.File);
    }

    [Fact(DisplayName = "replay reçu : un morceau manquant au moment du Done refuse le fichier (valeur 2)")]
    public void MorceauManquant()
    {
        byte[] file = File(3 * ReplayPayloads.ChunkBytes);
        ReplayAssembly assembly = new();
        assembly.OnChunk(Chunk(file, 0, file.Length));
        assembly.OnChunk(Chunk(file, 2 * ReplayPayloads.ChunkBytes, file.Length));
        assembly.OnDone(5, ReplayPayloads.Hash(file));
        Assert.Equal(AssemblyState.Rejected, assembly.State);
    }

    [Fact(DisplayName = "replay reçu : un total annoncé au-delà de 256 Mio est refusé sans allouer (LapsUnverified, valeur 1)")]
    public void TropGros()
    {
        byte[] file = File(ReplayPayloads.ChunkBytes);
        ReplayAssembly assembly = new();
        assembly.OnChunk(Chunk(file, 0, ReplayPayloads.MaxTotalBytes + 1));
        Assert.Equal(AssemblyState.TooBig, assembly.State);
        assembly.OnChunk(Chunk(file, 0, file.Length));
        Assert.Equal(AssemblyState.TooBig, assembly.State);
    }

    [Fact(DisplayName = "replay reçu : un total incohérent d'un morceau à l'autre ou un découpage hors du pas fixe refuse le fichier")]
    public void DecoupageIncoherent()
    {
        byte[] file = File(3 * ReplayPayloads.ChunkBytes);
        ReplayAssembly total = new();
        total.OnChunk(Chunk(file, 0, file.Length));
        total.OnChunk(Chunk(file, ReplayPayloads.ChunkBytes, file.Length + 1));
        Assert.Equal(AssemblyState.Rejected, total.State);

        ReplayAssembly misaligned = new();
        byte[] payload = new byte[ReplayPayloads.ChunkHeaderBytes + 100];
        ReplayPayloads.WriteChunk(payload, 5, file.Length, file.AsSpan(0, 100));
        misaligned.OnChunk(payload);
        Assert.Equal(AssemblyState.Rejected, misaligned.State);
    }

    private static VehicleState At(float x, float vx = 50f) => new(new Vector3(x, 0f, 0f), Quaternion.Identity, new Vector3(vx, 0f, 0f), Vector3.Zero, 0f, 0);

    [Fact(DisplayName = "trace vérifiable : un état tous les dixièmes de seconde, plus celui de chaque passage de ligne")]
    public void TraceUnEtatParDixiemeEtPassagesDeLigne()
    {
        VerifiedTrace trace = new(2, 1000);
        for (long step = 0; step < 1000; step++) trace.Offer(step, At(step));
        Assert.Equal(10, trace.Count);
        Assert.True(trace.EndLap(1000, At(1000)));
        Assert.Equal(11, trace.Count);
        Assert.Equal(1000, trace.At(trace.LapEnd(1)).Step);
        // Un passage qui suit de près un état gardé garde son propre état.
        Assert.True(trace.EndLap(1010, At(1010)));
        Assert.Equal(12, trace.Count);
        Assert.Equal(1010, trace.At(trace.LapEnd(2)).Step);
        Assert.False(trace.EndLap(1020, At(1020)));
    }

    [Fact(DisplayName = "comparaison des états : exact au bit près, tolérant à 0,10 m et 10 ms près")]
    public void ComparaisonExacteEtTolerante()
    {
        VehicleState reference = At(100f);
        VehicleState oneBit = At(BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(100f) + 1));
        Assert.True(LapVerifier.Matches(VerificationMode.Exact, reference, At(100f)));
        Assert.False(LapVerifier.Matches(VerificationMode.Exact, reference, oneBit));
        Assert.True(LapVerifier.Matches(VerificationMode.Tolerance, reference, oneBit));
        Assert.True(LapVerifier.Matches(VerificationMode.Tolerance, reference, At(100.05f)));
        Assert.False(LapVerifier.Matches(VerificationMode.Tolerance, reference, At(100.3f)));
        // À 50 m/s, 10 ms valent 0,5 m : seule la limite de 0,10 m en position coupe ; à l'arrêt, seule la position compte.
        Assert.False(LapVerifier.Matches(VerificationMode.Tolerance, At(100f, 0f), At(100.2f, 0f)));
    }

    [Fact(DisplayName = "contenu de vérification : le circuit s'ouvre à la demande, une seule fois, jamais avant qu'une vérification le demande")]
    public void CircuitOuvertALaDemande()
    {
        int opened = 0;
        LapVerificationContent content = new(() => { Interlocked.Increment(ref opened); return null!; }, "oval", "", "vehicles");
        Assert.Equal(0, opened);
        // Sans circuit rendu, la vérification échoue ; la fabrique n'est pas rappelée à chaque vérification (le circuit, ou l'échec, est gardé).
        Assert.Throws<InvalidOperationException>(() => content.Stage);
        Assert.Throws<InvalidOperationException>(() => content.Stage);
        Assert.Equal(1, opened);
    }
}
