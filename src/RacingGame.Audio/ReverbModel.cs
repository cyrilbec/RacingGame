using System.Text.Json;

namespace RacingGame.Audio;

/// <summary>Parameters of the master reverb (SFXREVERB units: dB, ms, %, Hz).</summary>
public readonly record struct ReverbParams(float WetDb, float DecayMs, float EarlyDelayMs, float LateDelayMs,
    float HfDecayRatioPct, float DiffusionPct, float DensityPct, float HighCutHz, float EarlyLateMixPct)
{
    /// <summary>Silent reverb of an open field.</summary>
    public static ReverbParams Dry { get; } = ReverbModel.Target(AcousticSample.Open, 0f, new ReverbTuning());
}

/// <summary>Tuning of <see cref="ReverbModel"/> (<c>content/audio/acoustics-tuning.json</c>).</summary>
public sealed record ReverbTuning(float WetMinDb = -30f, float WetMaxDb = -9f, float InteriorWetOffsetDb = -6f,
    float DecayMinMs = 300f, float DecayMaxMs = 1600f, float SmoothingSeconds = 0.5f)
{
    public const string FileName = "acoustics-tuning.json";

    /// <summary>Absent: defaults. A value out of range or unreadable: its default and a message.</summary>
    public static ReverbTuning Load(string path, Action<string>? log)
    {
        ReverbTuning d = new();
        if (!File.Exists(path)) return d;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement r = doc.RootElement;
            float Read(string name, float fallback, float min, float max)
            {
                if (!r.TryGetProperty(name, out JsonElement e)) return fallback;
                if (e.ValueKind == JsonValueKind.Number && e.TryGetSingle(out float v) && float.IsFinite(v) && v >= min && v <= max) return v;
                log?.Invoke($"Reverb tuning: '{name}' invalid or out of [{min}, {max}], default {fallback} used.");
                return fallback;
            }
            ReverbTuning t = new(Read("wetMinDb", d.WetMinDb, -80f, 0f), Read("wetMaxDb", d.WetMaxDb, -80f, 0f),
                Read("interiorWetOffsetDb", d.InteriorWetOffsetDb, -40f, 0f), Read("decayMinMs", d.DecayMinMs, 100f, 20000f),
                Read("decayMaxMs", d.DecayMaxMs, 100f, 20000f), Read("smoothingSeconds", d.SmoothingSeconds, 0.01f, 10f));
            if (t.WetMinDb > t.WetMaxDb || t.DecayMinMs > t.DecayMaxMs)
            {
                log?.Invoke("Reverb tuning: min above max, defaults used.");
                return d;
            }
            return t;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            log?.Invoke($"Reverb tuning: unreadable ({e.Message}), defaults used.");
            return d;
        }
    }
}

/// <summary>Pure acoustic-field-to-reverb mapping (plan 88, contrat-reverb).</summary>
public static class ReverbModel
{
    public static ReverbParams Target(in AcousticSample a, float interior01, in ReverbTuning t)
    {
        interior01 = float.IsFinite(interior01) ? Math.Clamp(interior01, 0f, 1f) : 0f;
        float e = 1f - a.Open01;
        float hw = Math.Clamp((a.MeanHeightMeters - 0.5f) / 3f, 0f, 1f);
        float near = Math.Clamp(1f - (a.MeanDistMeters - 3f) / 27f, 0f, 1f);
        float wall = e * hw * (0.4f + 0.6f * near);
        float cov = a.Cover01 * Math.Clamp(1f - (a.CoverHeightMeters - 4f) / 16f, 0.3f, 1f);
        float amount = Math.Clamp(wall + 1.2f * cov, 0f, 1f);
        float wet = amount <= 0.02f ? -80f : Lerp(t.WetMinDb, t.WetMaxDb, amount) + interior01 * t.InteriorWetOffsetDb;
        float decay = Lerp(t.DecayMinMs, t.DecayMaxMs, Math.Clamp(0.5f * wall + cov, 0f, 1f));
        float early = Math.Clamp(2f * a.MeanDistMeters / 343f * 1000f, 5f, 100f);
        float late = Math.Clamp(0.6f * early + 8f, 8f, 100f);
        return new ReverbParams(wet, decay, early, late, 50f, Lerp(80f, 100f, cov), 90f, Lerp(8000f, 3500f, interior01), Lerp(70f, 40f, cov));
    }

    internal static float Lerp(float a, float b, float t) => a + (b - a) * t;
}

/// <summary>One-pole smoothing of the reverb parameters; the wet level is smoothed in amplitude.</summary>
public sealed class ReverbSmoother
{
    private ReverbParams _y = ReverbParams.Dry;
    private float _wetAmp = 1e-4f;

    public ReverbSmoother() => Reset(ReverbParams.Dry);

    public ReverbParams Current => _y;

    /// <summary>Jumps to the target (new attempt).</summary>
    public void Reset(in ReverbParams target)
    {
        _y = target;
        _wetAmp = DbToAmp(target.WetDb);
    }

    public ReverbParams Step(in ReverbParams target, float dt, float tau)
    {
        float k = tau > 0f && dt > 0f ? 1f - MathF.Exp(-dt / tau) : 1f;
        _wetAmp += k * (DbToAmp(target.WetDb) - _wetAmp);
        float wetDb = 20f * MathF.Log10(Math.Max(_wetAmp, 1e-4f));
        ReverbParams y = _y;
        _y = new ReverbParams(wetDb, P(y.DecayMs, target.DecayMs), P(y.EarlyDelayMs, target.EarlyDelayMs), P(y.LateDelayMs, target.LateDelayMs),
            P(y.HfDecayRatioPct, target.HfDecayRatioPct), P(y.DiffusionPct, target.DiffusionPct), P(y.DensityPct, target.DensityPct),
            P(y.HighCutHz, target.HighCutHz), P(y.EarlyLateMixPct, target.EarlyLateMixPct));
        return _y;
        float P(float cur, float x) => cur + k * (x - cur);
    }

    private static float DbToAmp(float db) => MathF.Max(MathF.Pow(10f, db / 20f), 1e-4f);
}
