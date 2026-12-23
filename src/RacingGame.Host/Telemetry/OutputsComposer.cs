using RacingGame.Audio;
using RacingGame.Audio.Fmod;
using RacingGame.Session;

namespace RacingGame.Host.Telemetry;

/// <summary>Compose les sorties de ressenti (<see cref="OutputSettings"/>) d'une partie : canal tactile et télémétrie sortante. Tout est éteint par défaut.</summary>
internal static class OutputsComposer
{
    /// <summary>Le canal tactile est demandé et le moteur audio est FMOD (seul à ouvrir un second périphérique).</summary>
    public static bool WantsHaptic(OutputSettings settings, HostAudio audio, bool customBackend) =>
        settings.Haptic && audio == HostAudio.Fmod && !customBackend;

    /// <summary>Ouvre le périphérique tactile et lui connecte la file des forces de suspension ; null (avec un avertissement) s'il manque.</summary>
    public static IHapticOutput? OpenHaptic(OutputSettings settings, CabinVibrationSpec? vehicleSpec, CabinVibrationQueue? queue, Action<string> warn)
    {
        if (queue is null)
        {
            warn("Canal tactile : la session ne fournit pas de forces de suspension ; canal désactivé.");
            return null;
        }
        FmodHapticOutput? output = FmodHapticOutput.TryOpen(settings.HapticDevice, vehicleSpec, settings.HapticGain, warn);
        output?.Attach(queue);
        return output;
    }

    /// <summary>Démarre le thread de télémétrie ; à appeler après le démarrage de la boucle, qui doit avoir reçu <see cref="RealtimePhysicsLoop.EnableTelemetryTap"/>.</summary>
    public static TelemetryOutputPump StartTelemetry(OutputSettings settings, RealtimePhysicsLoop loop, Func<HapticLevels> levels, bool levelsValid,
        string vehicleId, string stageId, Action<string> warn)
    {
        TelemetryOutputPump pump = new(settings, loop, levels, levelsValid, vehicleId, stageId, warn);
        pump.Start();
        return pump;
    }
}
