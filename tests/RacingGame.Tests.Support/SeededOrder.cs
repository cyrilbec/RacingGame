using Xunit.Sdk;
using Xunit.v3;

namespace RacingGame.Tests.Support;

/// <summary>
/// Ordre aléatoire des collections et des cas de test, rejouable : la graine vient de RG_TEST_SEED (entier) ; absente, elle est tirée
/// et écrite une fois sur la sortie d'erreur.
/// </summary>
public sealed class SeededOrder : ITestCaseOrderer, ITestCollectionOrderer
{
    private static readonly Lazy<int> Seed = new(ReadSeed);

    public IReadOnlyCollection<TTestCase> OrderTestCases<TTestCase>(IReadOnlyCollection<TTestCase> testCases)
        where TTestCase : notnull, ITestCase =>
        Shuffle(testCases, test => test.UniqueID);

    public IReadOnlyCollection<TTestCollection> OrderTestCollections<TTestCollection>(IReadOnlyCollection<TTestCollection> testCollections)
        where TTestCollection : ITestCollection =>
        Shuffle(testCollections, collection => collection.UniqueID);

    private static List<T> Shuffle<T>(IEnumerable<T> items, Func<T, string> key)
    {
        // Tri stable d'abord : le résultat ne dépend que de la graine, pas de l'ordre de découverte.
        List<T> list = [.. items.OrderBy(key, StringComparer.Ordinal)];
        Random random = new(Seed.Value);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    private static int ReadSeed()
    {
        string? text = Environment.GetEnvironmentVariable("RG_TEST_SEED");
        if (!string.IsNullOrWhiteSpace(text))
            return int.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        int seed = Random.Shared.Next();
        Console.Error.WriteLine("graine : " + seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return seed;
    }
}
