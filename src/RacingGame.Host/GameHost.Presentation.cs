using RacingGame.ForceFeedback;
using RacingGame.Frontend;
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
        if (_loop?.Latency is { } latency)
        {
            LatencyStats physics = latency.Read(LatencyStage.WheelToPhysics), torque = latency.Read(LatencyStage.WheelToTorque), image = latency.Read(LatencyStage.WheelToImage);
            ffb.WheelToPhysicsAverageMs = physics.AverageMs; ffb.WheelToPhysicsP99Ms = physics.P99Ms; ffb.WheelToPhysicsMaxMs = physics.MaxMs;
            ffb.WheelToTorqueAverageMs = torque.AverageMs; ffb.WheelToTorqueP99Ms = torque.P99Ms; ffb.WheelToTorqueMaxMs = torque.MaxMs;
            ffb.WheelToImageAverageMs = image.AverageMs; ffb.WheelToImageP99Ms = image.P99Ms; ffb.WheelToImageMaxMs = image.MaxMs;
        }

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

    /// <summary>
    /// Journal de performance, à l'arrêt : latence logicielle du volant sur toute la session (moyenne / 99e centile / maximum). L'écran et
    /// l'actionneur du volant ne sont pas compris. Rien n'est écrit sans mesure (rejeu, session sans volant ni capture).
    /// </summary>
    private void ReportLatency(RealtimePhysicsLoop loop)
    {
        LatencyStats physics = loop.Latency.ReadSession(LatencyStage.WheelToPhysics), torque = loop.Latency.ReadSession(LatencyStage.WheelToTorque),
            image = loop.Latency.ReadSession(LatencyStage.WheelToImage);
        if (physics.Samples == 0 && torque.Samples == 0 && image.Samples == 0) return;
        Report(HostLogLevel.Info, $"Latence logicielle du volant, moyenne / p99 / max en ms (écran et actionneur non compris) : "
            + $"volant→physique {physics.AverageMs:0.00} / {physics.P99Ms:0.0} / {physics.MaxMs:0.0} ({physics.Samples} pas) ; "
            + $"volant→couple envoyé {torque.AverageMs:0.00} / {torque.P99Ms:0.0} / {torque.MaxMs:0.0} ({torque.Samples} envois) ; "
            + $"volant→image construite {image.AverageMs:0.00} / {image.P99Ms:0.0} / {image.MaxMs:0.0} ({image.Samples} images).");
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

    // Fixtures de l'état de piste (gomme, eau) des scènes de vérification des clients : le travail est dans TrackFixtures.
    public RubberFixture? PaintRubberFixture(Func<float, (float Rubber, float Marbles, float Debris)> byLateralOffset) =>
        PaintRubberFixture(offset => { (float r, float m, float d) = byLateralOffset(offset); return new RubberSample(r, m, d); });

    /// <inheritdoc cref="IGameSession.PaintRubberFixture"/>
    public RubberFixture? PaintRubberFixture(RubberByLateralOffset byLateralOffset) => Presentation.TrackFixtures.PaintRubber(Composed, byLateralOffset);

    /// <inheritdoc cref="IGameSession.PublishWaterFixture"/>
    public WaterFixture? PublishWaterFixture() => Presentation.TrackFixtures.PublishWater(Composed);
}
