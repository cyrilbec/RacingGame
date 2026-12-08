using System.Text.Json;

namespace RacingGame.Audio;

/// <summary>Strength tier of a body impact sample: light under 0.35, medium under 0.7, heavy above.</summary>
public enum ImpactTier : byte { Light, Medium, Heavy }

/// <summary>
/// Manifest and selection of the body-impact sample layer (<c>content/audio/impacts/impacts.json</c>). Pure managed code, no FMOD:
/// files listed but absent are dropped with one message, an absent manifest gives an empty bank. Main thread only.
/// </summary>
public sealed class ImpactSampleBank
{
    public const string ManifestName = "impacts.json";
    public const float MediumFrom = .35f, HeavyFrom = .7f;

    public sealed record SampleSet(ImpactMaterial? Material, ImpactTier Tier, string[] Files);

    private readonly SampleSet[] _sets;
    private readonly int[] _last;

    public static ImpactSampleBank Empty { get; } = new([]);

    private ImpactSampleBank(SampleSet[] sets)
    {
        _sets = sets;
        _last = new int[sets.Length];
        Array.Fill(_last, -1);
    }

    public IReadOnlyList<SampleSet> Sets => _sets;
    public bool IsEmpty => _sets.Length == 0;
    public int FileCount => _sets.Sum(s => s.Files.Length);

    public static ImpactTier TierOf(float strength) => strength >= HeavyFrom ? ImpactTier.Heavy : strength >= MediumFrom ? ImpactTier.Medium : ImpactTier.Light;

    /// <summary>Loads the manifest of <paramref name="directory"/>; never throws.</summary>
    public static ImpactSampleBank Load(string? directory, Action<string>? log = null)
    {
        if (string.IsNullOrEmpty(directory)) return Empty;
        string manifest = Path.Combine(directory, ManifestName);
        if (!File.Exists(manifest))
        {
            log?.Invoke($"Impact samples: no manifest at '{manifest}', sample layer disabled.");
            return Empty;
        }
        try
        {
            return Parse(File.ReadAllText(manifest), name => File.Exists(Path.Combine(directory, name)), log, directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log?.Invoke($"Impact samples: manifest unreadable ({e.Message}), sample layer disabled.");
            return Empty;
        }
    }

    /// <summary>Parses a manifest; <paramref name="exists"/> tests a listed file name. Paths are prefixed by <paramref name="directory"/> when given.</summary>
    public static ImpactSampleBank Parse(string json, Func<string, bool> exists, Action<string>? log = null, string? directory = null)
    {
        List<SampleSet> sets = [];
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("sets", out JsonElement setsElement) && setsElement.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in setsElement.EnumerateArray())
                {
                    ImpactMaterial? material = ParseMaterial(e.TryGetProperty("material", out JsonElement m) ? m.GetString() : null);
                    if (material is null) { log?.Invoke("Impact samples: unknown material in manifest, entry ignored."); continue; }
                    Add(sets, material, e, exists, log, directory);
                }
            if (doc.RootElement.TryGetProperty("body", out JsonElement body) && body.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in body.EnumerateArray()) Add(sets, null, e, exists, log, directory);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            log?.Invoke($"Impact samples: manifest invalid ({e.Message}), sample layer disabled.");
            return Empty;
        }
        return new ImpactSampleBank([.. sets]);
    }

    private static void Add(List<SampleSet> sets, ImpactMaterial? material, JsonElement e, Func<string, bool> exists, Action<string>? log, string? directory)
    {
        string? tierName = e.TryGetProperty("tier", out JsonElement t) ? t.GetString() : null;
        if (!Enum.TryParse(tierName, true, out ImpactTier tier) || !e.TryGetProperty("files", out JsonElement files) || files.ValueKind != JsonValueKind.Array) return;
        List<string> kept = [];
        foreach (JsonElement f in files.EnumerateArray())
        {
            string? name = f.GetString();
            if (string.IsNullOrEmpty(name)) continue;
            if (exists(name)) kept.Add(directory is null ? name : Path.Combine(directory, name));
            else log?.Invoke($"Impact samples: file '{name}' listed but absent, ignored.");
        }
        if (kept.Count > 0) sets.Add(new SampleSet(material, tier, [.. kept]));
    }

    private static ImpactMaterial? ParseMaterial(string? name) => name?.ToLowerInvariant() switch
    {
        "concrete" or "building" or "grandstand" or "none" => ImpactMaterial.Concrete,
        "armco" => ImpactMaterial.Armco,
        "tyres" => ImpactMaterial.Tyres,
        "fence" => ImpactMaterial.Fence,
        "ground" => ImpactMaterial.Ground,
        _ => null,
    };

    private static ImpactMaterial Canonical(ImpactMaterial m) => m is ImpactMaterial.Building or ImpactMaterial.Grandstand or ImpactMaterial.None ? ImpactMaterial.Concrete : m;

    /// <summary>Set and file for a hit, or (-1, -1) when the material has no sample. Absent tier: nearest available. Round robin, never the same file twice in a row.</summary>
    public (int SetIndex, int FileIndex) Select(ImpactMaterial material, float strength, uint seed) =>
        Pick(Canonical(material), TierOf(float.IsFinite(strength) ? strength : 0f), seed);

    /// <summary>Hull crumple layer: medium and heavy hits only; (-1, -1) otherwise.</summary>
    public (int SetIndex, int FileIndex) SelectBody(float strength, uint seed)
    {
        ImpactTier tier = TierOf(float.IsFinite(strength) ? strength : 0f);
        return tier == ImpactTier.Light ? (-1, -1) : Pick(null, tier, seed);
    }

    private (int, int) Pick(ImpactMaterial? material, ImpactTier tier, uint seed)
    {
        int best = -1, bestDistance = int.MaxValue;
        for (int i = 0; i < _sets.Length; i++)
        {
            if (_sets[i].Material != material) continue;
            int d = Math.Abs(_sets[i].Tier - tier);
            if (d < bestDistance) { best = i; bestDistance = d; }
        }
        if (best < 0) return (-1, -1);
        int n = _sets[best].Files.Length;
        int file = (int)(seed % (uint)n);
        if (n > 1 && file == _last[best]) file = (file + 1) % n;
        _last[best] = file;
        return (best, file);
    }
}
