using System.Globalization;
using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Conditions de la preuve de déterminisme vérifiées par la suite elle-même : mesure d'allocation exacte quoi que fassent les
/// autres fils, et empreinte d'une sortie indépendante de la culture d'affichage.
/// </summary>
internal static class ProofInvarianceScenarios
{
    private const int MinimumRounds = 300, MinimumCollections = 100;
    private static double _sink;

    /// <summary>
    /// Les contrôles « zéro allocation » lisent <see cref="GC.GetAllocatedBytesForCurrentThread"/>. Avec la GC concurrente,
    /// une collecte de fond peut y ajouter jusqu'à un quantum d'allocation (~8 Ko) sur un fil qui n'alloue rien : le verdict
    /// dépendait de la charge. La suite bloquante s'exécute donc sans GC concurrente (projet du banc).
    /// </summary>
    public static void AllocationMeasureUnderCollections()
    {
        Require(System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.Batch,
            $"la suite bloquante doit tourner sans GC concurrente (mode de latence {System.Runtime.GCSettings.LatencyMode})");
        bool stop = false;
        Thread collector = new(() =>
        {
            byte[][] live = new byte[20_000][];
            Random random = new(1);
            while (!Volatile.Read(ref stop))
            {
                for (int i = 0; i < 200; i++) live[random.Next(live.Length)] = new byte[random.Next(16, 4_000)];
                GC.Collect(2, GCCollectionMode.Forced, blocking: false);
                Thread.Yield();
            }
        }) { IsBackground = true };
        int rounds = 0, biased = 0, collections = 0;
        long worst = 0;
        MeasureWithoutAllocating(0);
        int first = GC.CollectionCount(2);
        collector.Start();
        try
        {
            // Assez de mesures et assez de collectes pendant qu'elles tournent : un état attendu, jamais une durée.
            HeadlessEnvironment.Until(() =>
            {
                long bytes = MeasureWithoutAllocating(++rounds);
                if (bytes != 0) { biased++; worst = Math.Max(worst, bytes); }
                collections = GC.CollectionCount(2) - first;
                return rounds >= MinimumRounds && collections >= MinimumCollections;
            }, "mesures d'allocation sous collectes d'un autre fil");
        }
        finally
        {
            Volatile.Write(ref stop, true);
            collector.Join(HeadlessEnvironment.Guard);
        }
        Console.WriteLine($"  ~ {rounds} mesures, {collections} collectes complètes d'un autre fil");
        Require(biased == 0, $"{biased} mesure(s) d'un fil sans allocation non nulle(s), jusqu'à {worst} octets");
        Console.WriteLine("  fil sans allocation : 0 octet à chaque mesure sous collectes complètes d'un autre fil");
    }

    // Compilée d'emblée en code optimisé : aucune recompilation en cours de boucle ne s'ajoute à la mesure.
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static long MeasureWithoutAllocating(int round)
    {
        // Contexte d'allocation entamé avant la mesure : c'est son reste qu'une collecte de fond pouvait compter.
        GC.KeepAlive(new byte[24 + round * 37 % 3_000]);
        long before = GC.GetAllocatedBytesForCurrentThread();
        double sum = 0d;
        for (int i = 0; i < 100_000; i++) sum += Math.Sqrt(i + round);
        _sink = sum;
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>Les mêmes valeurs affichées sous plusieurs cultures donnent la même empreinte ; une autre valeur, non.</summary>
    public static void FingerprintIgnoresDisplayCulture()
    {
        static string Print(string culture, double share) => SuiteRunner.Fingerprint("PASS", null,
        [
            string.Create(CultureInfo.GetCultureInfo(culture),
                $"  mesure {1234.5678:F3} m, part {share:P1}, baisse {-0.05:P0} puis {0.98:P0} du maximum ({-12.5:F1} N)"),
        ]);
        string invariant = Print("", .123);
        foreach (string culture in new[] { "fr-FR", "tr-TR", "en-US", "de-DE" })
            Require(Print(culture, .123) == invariant, $"empreinte différente sous la culture {culture}");
        Require(Print("", .124) != invariant, "une autre valeur doit changer l'empreinte");
        Console.WriteLine("  empreinte identique sous les cultures invariante, fr-FR, tr-TR, en-US et de-DE ; sensible à la valeur");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
