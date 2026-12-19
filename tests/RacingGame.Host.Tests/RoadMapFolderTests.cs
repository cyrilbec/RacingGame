using RacingGame.Host;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>
/// Repli des cartes de route (gomme, eau) : sous horloge virtuelle, la révision publiée ne doit pas dépendre de la vitesse du travailleur
/// (la vue de l'hôte rejouée se compare au bit près à <c>hote-reference.txt</c>).
/// </summary>
public sealed class RoadMapFolderTests
{
    private sealed class Snapshot(int version) { public int Version { get; } = version; }

    private sealed class Probe : IDisposable
    {
        public readonly ManualResetEventSlim Gate = new(false);
        public int FoldThread;
        public readonly RoadMapFolder<Snapshot> Folder;

        public Probe() => Folder = new(static s => s.Version, (s, pixels) =>
        {
            FoldThread = Environment.CurrentManagedThreadId;
            Gate.Wait();
            pixels.Fill((byte)s.Version);
        }, "RoadMapFolderTests");

        public void Dispose()
        {
            Gate.Set();
            Folder.Dispose();
        }
    }

    [Fact(DisplayName = "repli des cartes de route : synchrone, replié au fil de l'appelant et publié à l'image suivante")]
    public void Synchrone_revision_a_l_image_suivante()
    {
        using Probe probe = new();
        probe.Folder.Synchronous = true;
        probe.Gate.Set();
        byte[] target = new byte[16];
        Assert.Equal(0u, probe.Folder.Update(new Snapshot(1), target));
        Assert.Equal(Environment.CurrentManagedThreadId, probe.FoldThread);
        Assert.Equal(1u, probe.Folder.Update(new Snapshot(1), target));
        Assert.All(target, b => Assert.Equal(1, b));
        Assert.Equal(1u, probe.Folder.Update(new Snapshot(2), target));
        Assert.Equal(2u, probe.Folder.Update(new Snapshot(2), target));
        Assert.All(target, b => Assert.Equal(2, b));
    }

    [Fact(DisplayName = "repli des cartes de route : en jeu, le travailleur ne bloque pas l'image (révision publiée seulement une fois le repli fini)")]
    public void Asynchrone_ne_bloque_pas()
    {
        using Probe probe = new();
        byte[] target = new byte[16];
        Assert.Equal(0u, probe.Folder.Update(new Snapshot(1), target));
        Assert.Equal(0u, probe.Folder.Update(new Snapshot(1), target));
        probe.Gate.Set();
        HeadlessEnvironment.Until(() => probe.Folder.Update(new Snapshot(1), target) == 1u, "le repli doit finir");
        Assert.NotEqual(Environment.CurrentManagedThreadId, probe.FoldThread);
        Assert.All(target, b => Assert.Equal(1, b));
    }
}
