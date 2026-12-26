using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Host.Workshop;

/// <summary>Le traitement physique du jeu, dont le poids, la mécanique et les gains suivent le réglage qui roule sans jamais couper la force.</summary>
internal sealed class WorkshopSteering(ForceFeedbackProcessor inner, ForceFeedbackSettings settings, Func<WorkshopCar?> car) : IForceFeedbackProcessor
{
    private const float BlendSeconds = .04f;
    private WorkshopTuning? _applied;
    private float _ratio = 1f;
    private long _last;

    public int GlobalGainPercent { get => inner.GlobalGainPercent; set => inner.GlobalGainPercent = value; }

    public ForceFeedbackTelemetry Update(SteeringTorqueSample? candidate, long attempt, bool running, long now, IForceFeedbackOutput output,
        bool focused = true, Func<long, bool>? permitSend = null)
    {
        WorkshopCar? workshop = car();
        if (workshop is not null) Follow(workshop.Tuning, now);
        _last = now;
        ForceFeedbackTelemetry point = inner.Update(candidate, attempt, running, now, output, focused, permitSend);
        if (workshop is not null) workshop.OutputNm = point.ProcessedTorqueNm.GetValueOrDefault() * settings.Sign;
        return point;
    }

    public ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output) => inner.Stop(now, output);

    private void Follow(WorkshopTuning tuning, long now)
    {
        if (ReferenceEquals(tuning, _applied) && _ratio == tuning.WeightRatio) return;
        float elapsed = _last == 0 ? 1f : Math.Clamp((now - _last) / (float)Stopwatch.Frequency, 0f, 1f);
        _ratio += (tuning.WeightRatio - _ratio) * (1f - MathF.Exp(-elapsed / BlendSeconds));
        if (MathF.Abs(tuning.WeightRatio - _ratio) < 1e-3f) _ratio = tuning.WeightRatio;
        _applied = tuning;
        WorkshopMix mix = tuning.Mix ?? new WorkshopMix();
        inner.Retune(settings with
        {
            NominalGain = settings.NominalGain * _ratio,
            LateralGain = mix.Lateral ?? settings.LateralGain, VerticalGain = mix.Vertical ?? settings.VerticalGain,
            LongitudinalGain = mix.Longitudinal ?? settings.LongitudinalGain, DetailGain = mix.Detail ?? settings.DetailGain,
            DetailCutoffHertz = mix.DetailCutoffHertz ?? settings.DetailCutoffHertz, SteeringSystemGain = mix.SteeringSystem ?? settings.SteeringSystemGain,
            FilterHertz = mix.FilterHertz ?? settings.FilterHertz
        }, tuning.System);
    }
}
