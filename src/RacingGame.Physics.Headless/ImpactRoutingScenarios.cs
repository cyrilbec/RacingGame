using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Routing of impacts and scrape from <see cref="AudioRuntime"/> to the backend: settings filter, material, gain, Studio silence.</summary>
internal static class ImpactRoutingScenarios
{
    private sealed class FixedLookup(ImpactMaterial material) : IImpactMaterialLookup
    {
        public ImpactMaterial MaterialAt(Vector3 worldPositionMeters) => material;
    }

    private static readonly AudioListener Listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);

    private static RecordingAudioBackend Run(AudioSettings settings, IImpactMaterialLookup? lookup, ImpactCause cause, bool scraping,
        SimulationAudioEventKind kind = SimulationAudioEventKind.Impact)
    {
        RecordingAudioBackend rec = new();
        AudioRuntime runtime = new(rec) { Settings = settings, MaterialLookup = lookup };
        SimulationAudioEventQueue q = new(8);
        ImpactDetail detail = new(DamageZone.Front, 255, cause, new Vector3(10f, 0f, 0f), 3f);
        q.TryWrite(new SimulationAudioEvent(1, 5, kind, .6f) { Detail = detail });
        PublishedStep step = new PublishedStep(1, 0, 0, default, default) with
        {
            Scrape = new ChassisScrapeState(scraping, 12f, 4000f, DamageZone.Left, new Vector3(10f, 1f, 0f))
        };
        runtime.Update(step, 1, q, in Listener, 1f / 60f);
        return rec;
    }

    public static void Verify()
    {
        AudioSettings on = AudioSettings.Default;
        RecordingAudioBackend a = Run(on, null, ImpactCause.Body, true);
        Require(a.EventCount == 1 && a.Events[0].Kind == AudioEventKind.Impact, "Un Impact doit passer par défaut.");
        Require(a.Events[0].Material == ImpactMaterial.Concrete && MathF.Abs(a.Events[0].Gain - 1f) < 1e-6f,
            "Sans lookup : Concrete, gain 1.");
        Require(a.LatestScrape.Active && a.ScrapeGain == 1f && a.ScrapeMaterial == ImpactMaterial.Concrete,
            "Le frottement doit être transmis avec gain 1.");

        RecordingAudioBackend w = Run(on, null, ImpactCause.BumpStop, false, SimulationAudioEventKind.WheelImpact);
        Require(w.EventCount == 1 && w.Events[0].Kind == AudioEventKind.WheelImpact, "WheelImpact ne doit jamais arriver comme Impact.");

        RecordingAudioBackend wOff = Run(on with { WheelImpactsEnabled = false }, null, ImpactCause.BumpStop, false, SimulationAudioEventKind.WheelImpact);
        Require(wOff.EventCount == 0, "WheelImpactsEnabled = false : aucun WheelImpact.");
        RecordingAudioBackend iPass = Run(on with { WheelImpactsEnabled = false }, null, ImpactCause.Body, false);
        Require(iPass.EventCount == 1, "WheelImpactsEnabled = false : les Impacts passent.");

        RecordingAudioBackend bOff = Run(on with { BodyImpactsEnabled = false }, null, ImpactCause.Body, true);
        Require(bOff.EventCount == 0 && bOff.ScrapeGain == 0f, "BodyImpactsEnabled = false : ni Impact ni gain de frottement.");
        RecordingAudioBackend bOffWheel = Run(on with { BodyImpactsEnabled = false }, null, ImpactCause.BumpStop, false, SimulationAudioEventKind.WheelImpact);
        Require(bOffWheel.EventCount == 1, "BodyImpactsEnabled = false : les chocs de roue passent.");

        RecordingAudioBackend vol = Run(on with { ImpactVolumeDb = -6f }, null, ImpactCause.Body, true);
        Require(MathF.Abs(vol.Events[0].Gain - .5012f) < 1e-4f && MathF.Abs(vol.ScrapeGain - .5012f) < 1e-4f,
            "impactVolumeDb = -6 : gain 0,5012.");

        FixedLookup armco = new(ImpactMaterial.Armco);
        RecordingAudioBackend m = Run(on, armco, ImpactCause.Body, true);
        Require(m.Events[0].Material == ImpactMaterial.Armco && m.ScrapeMaterial == ImpactMaterial.Armco, "Le lookup Armco doit donner Armco.");
        // Real lookup: an acoustic field whose cells are all Armco around the contact point (10, 0) and the scrape point (10, 1).
        string dir = AcousticFieldScenarios.Write(originX: 8f, originY: -4f,
            fill: d => Array.Fill(d, (byte)ImpactMaterial.Armco, 5 * AcousticFieldScenarios.W * AcousticFieldScenarios.H, AcousticFieldScenarios.W * AcousticFieldScenarios.H));
        try
        {
            AcousticField field = AcousticField.Load(dir, null) ?? throw new InvalidOperationException("champ acoustique de test illisible");
            RecordingAudioBackend viaField = Run(on, field, ImpactCause.Body, true);
            Require(viaField.Events[0].Material == ImpactMaterial.Armco && viaField.ScrapeMaterial == ImpactMaterial.Armco,
                "Le champ acoustique comme lookup donne Armco aux chocs et au frottement.");
            AudioRuntime runtime = new(new RecordingAudioBackend());
            Require(runtime.MaterialLookup is null, "Sans champ : lookup nul (Concrete).");
        }
        finally { Directory.Delete(dir, true); }
        RecordingAudioBackend g = Run(on, armco, ImpactCause.Ground, false);
        Require(g.Events[0].Material == ImpactMaterial.Ground, "La cause Ground donne Ground.");

        RecordingAudioBackend off = Run(on, null, ImpactCause.Body, false);
        Require(!off.LatestScrape.Active, "Sans frottement, l'état transmis est inactif.");

        StudioAudioMapper mapper = new(new AudioProfile());
        Require(!mapper.TryMap(new AudioDiscreteEvent(1, 2, AudioEventKind.Impact, 1f), out _) &&
                !mapper.TryMap(new AudioDiscreteEvent(1, 3, AudioEventKind.WheelImpact, 1f), out _),
            "Ni Impact ni WheelImpact n'ont d'événement Studio.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
