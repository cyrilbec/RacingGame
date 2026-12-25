using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Audio.Tests;

/// <summary>Chocs annoncés par la session : le canal tactile les suit selon les réglages, le son vient des seuls contacts calculés.</summary>
internal static class ImpactRoutingScenarios
{
    private static readonly AudioListener Listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);

    private static (RecordingAudioBackend Backend, float Haptic) Run(AudioSettings settings, SimulationAudioEventKind kind)
    {
        RecordingAudioBackend rec = new();
        AudioRuntime runtime = new(rec) { Settings = settings, HapticLevelsEnabled = true };
        SimulationAudioEventQueue q = new(8);
        q.TryWrite(new SimulationAudioEvent(1, 5, kind, .6f) { Detail = new ImpactDetail(DamageZone.Front, 255, ImpactCause.Body, new Vector3(10f, 0f, 0f), 3f) });
        PublishedStep step = new(1, 0, 0, default, default);
        runtime.Update(step, 1, q, in Listener, 1f / 60f);
        // L'événement est lu après le calcul des niveaux : il paraît à l'image suivante.
        runtime.Update(step, 1, q, in Listener, 1f / 60f);
        return (rec, runtime.HapticLevels.Impact);
    }

    public static void Verify()
    {
        AudioSettings on = AudioSettings.Default;
        foreach (SimulationAudioEventKind kind in new[] { SimulationAudioEventKind.Impact, SimulationAudioEventKind.WheelImpact })
        {
            var (backend, haptic) = Run(on, kind);
            Require(backend.EventCount == 0, $"{kind} : le son vient des contacts calculés, jamais d'un événement.");
            Require(haptic > .3f, $"{kind} : le canal tactile doit suivre le choc ({haptic}).");
            Require(backend.ContactGains == new ContactGains(1f, 1f, 1f), "Réglages par défaut : trois gains à 1.");
        }
        var wheelsOff = on with { WheelImpactsEnabled = false };
        Require(Run(wheelsOff, SimulationAudioEventKind.WheelImpact).Haptic == 0f && Run(wheelsOff, SimulationAudioEventKind.Impact).Haptic > .3f,
            "WheelImpactsEnabled = false : seuls les chocs de roue se taisent.");
        Require(Run(wheelsOff, SimulationAudioEventKind.Impact).Backend.ContactGains is { Bumps: 0f, Body: 1f }, "WheelImpactsEnabled = false : gain des roues nul.");
        var bodyOff = on with { BodyImpactsEnabled = false };
        Require(Run(bodyOff, SimulationAudioEventKind.Impact).Haptic == 0f && Run(bodyOff, SimulationAudioEventKind.WheelImpact).Haptic > .3f,
            "BodyImpactsEnabled = false : seuls les chocs de carrosserie se taisent.");
        ContactGains quiet = Run(on with { BodyImpactsEnabled = false, ImpactVolumeDb = -6f }, SimulationAudioEventKind.Impact).Backend.ContactGains;
        Require(quiet.Body == 0f && MathF.Abs(quiet.Bumps - .5012f) < 1e-4f, "impactVolumeDb = -6 : gain 0,5012 sur les roues, carrosserie muette.");
        var (shifted, _) = Run(on, SimulationAudioEventKind.GearShift);
        Require(shifted.EventCount == 1 && shifted.Events[0].Kind == AudioEventKind.GearShift, "Un passage de rapport reste un événement.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
