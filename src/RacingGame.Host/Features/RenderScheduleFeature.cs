namespace RacingGame.Host.Features;

/// <summary>
/// Écrit <see cref="FrameView.RenderSchedule"/> (version 26) : image après image, quels rétroviseurs et quelle sonde de carrosserie
/// se redessinent. Cadence lue au départ de la séance ; la sonde (propre à Godot) est décalée d'une image des rétroviseurs
/// quand les deux alternent, pour que le coût ne s'additionne pas. Aucune allocation.
/// </summary>
internal sealed class RenderScheduleFeature : IHostFeature, IResettableFeature
{
    private readonly uint _cadence;
    private readonly uint _probe;
    private readonly uint _phase;
    private readonly bool _godot;
    private uint _frame;

    /// <param name="mirrorCadence">Valeur effective de <c>MirrorCadence</c> ; <c>Auto</c> = 1, bornée à 1..3.</param>
    /// <param name="probeRefresh">Valeur effective de <c>GodotBodyReflectionRefresh</c> ; <c>Auto</c> = 2, 0 = sonde figée.</param>
    public RenderScheduleFeature(int mirrorCadence, int probeRefresh, HostEngine engine)
    {
        _cadence = (uint)(mirrorCadence == HostRenderSettingValues.Auto ? 1 : Math.Clamp(mirrorCadence, 1, 3));
        _godot = engine == HostEngine.Godot;
        _probe = _godot ? (uint)(probeRefresh == HostRenderSettingValues.Auto ? 2 : Math.Max(0, probeRefresh)) : 0u;
        _phase = _cadence > 1 && _probe > 1 ? 1u : 0u;
    }

    public string Name => "render-schedule";

    public void Publish(in FrameContext context, ref FrameView view)
    {
        uint f = _frame;
        ref RenderScheduleView schedule = ref view.RenderSchedule;
        schedule.MirrorsDue = (byte)(f % _cadence == 0 ? 1 : 0);
        schedule.ProbeDue = (byte)(_godot && (f == 0 || (_probe > 0 && f % _probe == _phase)) ? 1 : 0);
        schedule.Frame = f;
        _frame = f + 1;
    }

    public void Reset() => _frame = 0;
}
