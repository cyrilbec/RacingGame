using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Re-simulation de la copie fantôme (contrat-rollback.md, section 4), un seul code pour l'immédiat (thread de simulation) et l'étalé (thread de travail) :
/// <see cref="Begin"/> charge l'état de l'entrée de départ, <see cref="Step"/> rejoue un pas avec les corrections et réécrit l'entrée sur la ligne corrigée.
/// La copie ne fait pas avancer la piste ; ses journaux de gomme et d'eau sont jetables, vidés à chaque pas.
/// </summary>
internal sealed class ShadowRun(VehicleSimulator shadow, PlayerHistory history, CorrectionList list, int hz, float dt)
{
    private const int JournalCapacity = 256;

    private readonly RubberDepositJournal _rubberJournal = new(JournalCapacity);
    private readonly WheelVolumeJournal _waterJournal = new(JournalCapacity);
    private long _passStart;

    /// <summary>Pose de la copie à la fin du dernier pas rejoué (celle de la ligne corrigée, au pas qui précède la bascule).</summary>
    public Vector3 LastPosition { get; private set; }
    public Quaternion LastOrientation { get; private set; } = Quaternion.Identity;

    /// <summary>Météo des pneus : ces deux valeurs ne sont pas dans l'état du solveur.</summary>
    public WeatherTimeline? TireWeather { get; set; }

    /// <summary>Lie les journaux jetables au thread courant ; renvoie les précédents à rendre à <see cref="Unbind"/>.</summary>
    public (RubberDepositJournal? Rubber, WheelVolumeJournal? Water) Bind()
    {
        var before = (TrackRubberState.JournalOnThisThread, TrackWaterState.JournalOnThisThread);
        TrackRubberState.JournalOnThisThread = _rubberJournal;
        TrackWaterState.JournalOnThisThread = _waterJournal;
        return before;
    }

    public static void Unbind((RubberDepositJournal? Rubber, WheelVolumeJournal? Water) before)
    {
        TrackRubberState.JournalOnThisThread = before.Rubber;
        TrackWaterState.JournalOnThisThread = before.Water;
    }

    public void Begin(long start)
    {
        _passStart = start;
        shadow.LoadState(history.StateOf(start));
    }

    /// <summary>Pas <paramref name="step"/> : contact en attente corrigé, état de l'entrée réécrit, puis le pas de la copie.</summary>
    public void Step(long step)
    {
        if (step == _passStart || (step & 63) == 1) SetAmbient(step);
        PendingContactState pending = list.Apply(step, history.PendingOf(step));
        shadow.WritePendingContact(in pending);
        history.PendingOf(step) = pending;
        shadow.SaveState(history.StateOf(step));
        VehicleStepResult result = shadow.Advance(dt, in history.InputsOf(step));
        // Pose de la fin du pas, lue par le thread de simulation après l'accusé du thread de travail (CompletedStep, Volatile).
        LastPosition = result.State.PositionMeters;
        LastOrientation = result.State.Orientation;
        _rubberJournal.Clear();
        _waterJournal.Clear();
    }

    /// <summary>État de la copie : celui du début du pas qui suit le dernier pas rejoué.</summary>
    public void CopyState(Span<byte> destination) => shadow.SaveState(destination);

    private void SetAmbient(long step)
    {
        if (TireWeather is not { } weather) return;
        long tick = ((step - 1) & ~63L) + 1;
        double seconds = tick / (double)hz;
        WeatherSample sample = weather.Evaluate(seconds);
        shadow.SetTireAmbient(sample.AirTemperatureC, weather.RoadTemperatureAt(seconds));
    }
}
