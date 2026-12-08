using RacingGame.Audio;

namespace RacingGame.Physics.Headless;

/// <summary>Body-impact sample bank (<see cref="ImpactSampleBank"/>): manifest, tiers, variants, absent files.</summary>
internal static class ImpactSampleScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private const string Json = """
    { "version": 1, "sets": [
      { "material": "concrete", "tier": "light",  "files": ["c_l_1.wav", "c_l_2.wav"] },
      { "material": "concrete", "tier": "heavy",  "files": ["c_h_1.wav", "c_h_2.wav", "c_h_3.wav"] },
      { "material": "armco",    "tier": "medium", "files": ["a_m_1.wav", "a_m_missing.wav"] }
    ], "body": [ { "tier": "medium", "files": ["b_m_1.wav"] }, { "tier": "heavy", "files": ["b_h_1.wav"] } ] }
    """;

    public static void Verify()
    {
        List<string> log = [];
        ImpactSampleBank bank = ImpactSampleBank.Parse(Json, n => !n.Contains("missing"), log.Add);
        Require(log.Count == 1 && log[0].Contains("a_m_missing"), $"fichier absent : un message attendu, {log.Count} obtenus");
        Require(bank.FileCount == 8, $"fichier absent ignoré : 8 fichiers attendus, {bank.FileCount}");

        ImpactSampleBank.SampleSet S(ImpactMaterial m, float s) => bank.Sets[bank.Select(m, s, 1u).SetIndex];
        Require(S(ImpactMaterial.Concrete, .2f).Tier == ImpactTier.Light, "0,2 -> light");
        Require(S(ImpactMaterial.Concrete, .9f).Tier == ImpactTier.Heavy, "0,9 -> heavy");
        Require(S(ImpactMaterial.Concrete, .5f).Tier is ImpactTier.Light or ImpactTier.Heavy, "0,5 : medium absent, palier voisin");
        Require(ImpactSampleBank.TierOf(.5f) == ImpactTier.Medium && ImpactSampleBank.TierOf(.2f) == ImpactTier.Light && ImpactSampleBank.TierOf(.9f) == ImpactTier.Heavy, "paliers 0,2 / 0,5 / 0,9");
        Require(S(ImpactMaterial.Armco, .2f).Tier == ImpactTier.Medium && S(ImpactMaterial.Armco, .9f).Tier == ImpactTier.Medium, "palier absent -> le plus proche");
        Require(S(ImpactMaterial.Building, .2f).Material == ImpactMaterial.Concrete && S(ImpactMaterial.Grandstand, .9f).Material == ImpactMaterial.Concrete, "Building/Grandstand -> concrete");
        Require(bank.Select(ImpactMaterial.Tyres, .5f, 1u) == (-1, -1), "matière sans échantillon -> (-1, -1)");

        int last = -1;
        for (uint i = 0; i < 50; i++)
        {
            (int set, int file) = bank.Select(ImpactMaterial.Concrete, .9f, 7u);
            Require(file >= 0 && file < bank.Sets[set].Files.Length, "variante hors bornes");
            Require(file != last, $"tourniquet : répétition au tirage {i}");
            last = file;
        }

        Require(bank.SelectBody(.2f, 1u) == (-1, -1), "body absent en light");
        Require(bank.Sets[bank.SelectBody(.5f, 1u).SetIndex].Tier == ImpactTier.Medium, "body medium");
        Require(bank.Sets[bank.SelectBody(.9f, 1u).SetIndex].Tier == ImpactTier.Heavy, "body heavy");
        Require(bank.Sets[bank.SelectBody(.9f, 1u).SetIndex].Material is null, "body sans matière");

        string dir = Path.Combine(Path.GetTempPath(), "rg-no-impacts-absent");
        List<string> log2 = [];
        ImpactSampleBank none = ImpactSampleBank.Load(dir, log2.Add);
        Require(none.IsEmpty && log2.Count == 1, "manifeste absent : banque vide, un message");
        Require(none.Select(ImpactMaterial.Concrete, .9f, 1u) == (-1, -1) && none.SelectBody(.9f, 1u) == (-1, -1), "banque vide : aucune sélection");
        Require(ImpactSampleBank.Load(null).IsEmpty, "dossier null : banque vide");
        Require(ImpactSampleBank.Parse("{ pas du json", _ => true).IsEmpty, "manifeste invalide : banque vide sans exception");

        string repo = FindManifest();
        ImpactSampleBank real = ImpactSampleBank.Load(repo);
        Require(real.FileCount == 0, $"fichiers présents attendus : 0, {real.FileCount}");
    }

    private static string FindManifest()
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            string c = Path.Combine(d.FullName, "content", "audio", "impacts");
            if (File.Exists(Path.Combine(c, ImpactSampleBank.ManifestName))) return c;
        }
        throw new InvalidOperationException("content/audio/impacts/impacts.json introuvable");
    }
}
