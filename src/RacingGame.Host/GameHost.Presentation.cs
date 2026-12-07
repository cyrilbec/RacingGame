using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Host;

// Lectures de présentation tirées des commandes : transmission, cadences FFB, diagnostic de boîte, télémétrie FFB.
public sealed partial class GameHost
{
    private readonly ForceFeedbackTelemetry[] _telemetryScratch = new ForceFeedbackTelemetry[HostBuffers.FfbTelemetryCapacity];
    private long _telemetryNext;

    /// <summary>Le HUD de télémétrie FFB est affiché (basculé par la seule touche de télémétrie, publié dans <see cref="FrameView.TelemetryPanelVisible"/>).</summary>
    internal bool TelemetryVisible { get; set; }

    private void FillControlsPresentation(ref FrameView view)
    {
        view.TelemetryPanelVisible = TelemetryVisible ? (byte)1 : (byte)0;
        if (_controls is not { } controls) return;
        view.Transmission = (byte)controls.ActiveProfile.Transmission;
        view.GearDiagnostic = Utf8Text128.From(controls.GearDiagnostic);
        ref FfbView ffb = ref view.Ffb;
        ffb.SimulationHz = controls.SimulationRate.FrequencyHz;
        ffb.FeedbackHz = controls.ForceFeedbackRate.FrequencyHz;
        ffb.EffectiveFeedbackHz = controls.ForceFeedbackRate.EffectiveFrequencyHz(controls.SimulationRate);
        if (controls.LoopMetrics is { } m)
        {
            ffb.LoopState = (byte)(m.WindowComplete ? 2 : 1);
            ffb.RequestedHz = m.RequestedHz;
            ffb.AchievedHz = (float)m.AchievedHz;
            ffb.AchievedBatchHz = (float)m.AchievedBatchHz;
            ffb.AverageCalculationMs = (float)m.AverageCalculationMs;
            ffb.MaxCalculationMs = (float)m.MaxCalculationMs;
            ffb.AverageLatenessMs = (float)m.AverageLatenessMs;
            ffb.MaxLatenessMs = (float)m.MaxLatenessMs;
            ffb.PublishToSendAverageMs = (float)m.PublishToSendAverageMs;
            ffb.PublishToSendMaxMs = (float)m.PublishToSendMaxMs;
            ffb.OverBudgetBatches = (int)Math.Min(m.OverBudgetBatches, int.MaxValue);
            ffb.CatchUpBatches = (int)Math.Min(m.CatchUpBatches, int.MaxValue);
            ffb.DroppedBatches = (int)Math.Min(m.DroppedBatches, int.MaxValue);
        }
        else ffb.LoopState = 0;

        _buffers.GearDiagnostic = controls.GearDiagnostic;
        _buffers.FfbStatus = controls.FeedbackStatus;
        if (!TelemetryVisible)
        {
            _buffers.CommitFfb(0);
            return;
        }
        // Cadence de 20 Hz sur l'horloge de la boucle (Stopwatch en jeu).
        TimeProvider clock = _loop?.Clock ?? TimeProvider.System;
        long now = clock.GetTimestamp();
        if (now < _telemetryNext) return;
        _telemetryNext = now + clock.TimestampFrequency / 20;
        ForceFeedbackTelemetry[] scratch = _telemetryScratch;
        int count = controls.Feedback.History.CopyLatest(scratch);
        Span<HostFfbPoint> area = _buffers.FfbWriteArea;
        for (int i = 0; i < count; i++) area[i] = ToPoint(in scratch[i]);
        _buffers.CommitFfb(count);
    }

    /// <summary>Horloge des horodatages de <see cref="HostFfbPoint.Timestamp"/> (celle du retour de force, Stopwatch) : instant courant.</summary>
    public static long FfbTimestamp() => System.Diagnostics.Stopwatch.GetTimestamp();

    /// <summary>Fréquence de <see cref="FfbTimestamp"/>, en ticks par seconde.</summary>
    public static double FfbTimestampFrequency => System.Diagnostics.Stopwatch.Frequency;

    private static HostFfbPoint ToPoint(in ForceFeedbackTelemetry p) => new(p.Timestamp, p.Attempt, p.Tick,
        p.RawTorqueNm ?? float.NaN, p.FilteredTorqueNm ?? float.NaN, p.BeforeLimitNm ?? float.NaN, p.ProcessedTorqueNm ?? float.NaN,
        p.SentNormalized ?? float.NaN, p.GlobalGain, p.SampleAgeMs ?? float.NaN, p.MeasuredTorqueNm ?? float.NaN,
        p.SteeringSystemNm ?? float.NaN, p.LateralNm ?? float.NaN, p.VerticalNm ?? float.NaN, p.LongitudinalNm ?? float.NaN,
        p.WheelSpeedRadPerSecond ?? float.NaN, p.Saturated, (byte)p.Status, p.MissedSamples);
}
