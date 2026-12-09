using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Session;

internal sealed class StageScenarios(StageCourse course)
{
    private const double StepSeconds = 1.0 / 400.0;

    public void CrossingsAndReset()
    {
        var timing = new StageTiming(course);
        StageStatus initial = timing.Reset(OnRoad(course.SpawnStation, 0));
        Require(!initial.IsRunning && initial.ElapsedSeconds == 0 && initial.CheckpointCount == course.CheckpointStations.Length,
            "la spéciale doit attendre le départ après une réinitialisation");

        StageStatus finish = CompleteStage(timing, out double elapsed);
        Require(finish.IsFinished && !finish.IsRunning && finish.CheckpointsPassed == finish.CheckpointCount &&
                finish.Progress == 1 && finish.BestSeconds == finish.ElapsedSeconds,
            "la fin de spéciale doit arrêter le chrono et enregistrer le meilleur temps");
        RequireNear(finish.ElapsedSeconds, elapsed, "chronométrage aux intersections de départ et d’arrivée");
        Require(timing.Advance(OnRoad(course.FinishStation + 2, 100)) == finish,
            "l’arrivée doit figer le temps et la progression");

        StageStatus reset = timing.Reset(OnRoad(course.SpawnStation, 0));
        Require(reset.BestSeconds == finish.ElapsedSeconds && !reset.IsFinished && !reset.IsRunning &&
                reset.CheckpointsPassed == 0 && reset.Progress == 0,
            "le nouvel essai doit conserver seulement le meilleur temps");
        StageStatus slower = CompleteStage(timing, out double slowerElapsed, delayAfterStart: 10);
        RequireNear(slower.ElapsedSeconds, slowerElapsed, "le délai après le départ doit compter");
        Require(slower.BestSeconds == finish.ElapsedSeconds, "un temps plus lent ne doit pas remplacer le meilleur");

        timing.Reset(AtGate(course.StartStation, -1, 0, 0));
        StageStatus running = timing.Advance(OnRoad(course.StartStation, 1));
        Require(running.IsRunning && running.ElapsedSeconds == 0, "le plan exact constitue un passage à la fin du pas");
        StageStatus restarted = timing.Reset(OnRoad(course.SpawnStation, 0));
        Require(!restarted.IsRunning && restarted.BestSeconds == finish.ElapsedSeconds,
            "une réinitialisation en cours doit interrompre le chrono sans perdre le record");
    }

    public void CorridorAndCheckpointOrder()
    {
        var timing = new StageTiming(course);
        float start = course.StartStation;
        // Distances latérales proportionnelles à la demi-largeur de porte (7,5 m : 20 m, ±10 m), pour tout circuit.
        float outside = course.GateHalfWidth * 8f / 3f, inside = course.GateHalfWidth * 4f / 3f;
        timing.Reset(AtGate(start, 0, 0, 0));
        Require(!timing.Advance(AtGate(start, 1, 0, 1)).IsRunning,
            "une position initiale sur le plan ne compte pas comme un franchissement");
        Require(!timing.Advance(AtGate(start, -1, outside, 2)).IsRunning,
            "un passage en sens inverse ne doit pas déclencher le départ");
        Require(!timing.Advance(AtGate(start, 1, 0, 3)).IsRunning,
            "une extrémité sur la route ne valide pas une intersection hors corridor");

        timing.Advance(AtGate(start, -1, -inside, 4));
        StageStatus status = timing.Advance(AtGate(start, 1, inside, 5));
        Require(status.IsRunning, "une intersection dans le corridor doit être validée");
        RequireNear(status.ElapsedSeconds, StepSeconds * .5, "départ interpolé au milieu du pas");

        float first = course.CheckpointStations[0], second = course.CheckpointStations[1];
        timing.Advance(AtGate(second, -1, 0, 6));
        StageStatus skipped = timing.Advance(AtGate(second, 1, 0, 7));
        Require(skipped.CheckpointsPassed == 0, "un checkpoint manqué ne doit pas être compensé par le suivant");

        timing.Advance(AtGate(first, 1, 0, 8));
        StageStatus reversed = timing.Advance(AtGate(first, -1, 0, 9));
        Require(reversed.CheckpointsPassed == 0, "le retour en arrière ne valide aucun checkpoint");
        Require(timing.Advance(AtGate(first, 1, 0, 10)).CheckpointsPassed == 1, "le virage se valide dans son axe local");
        timing.Advance(AtGate(second, -1, 0, 11));
        Require(timing.Advance(AtGate(second, 1, 0, 12)).CheckpointsPassed == 2, "les intersections doivent être traitées dans l’ordre");
        Require(timing.Advance(AtGate(first, -1, 0, 13)).CheckpointsPassed == 2, "le retour conserve les passages validés");
    }

    private StageStatus CompleteStage(StageTiming timing, out double elapsed, int delayAfterStart = 0)
    {
        timing.Advance(AtGate(course.StartStation, -1, 0, 1));
        StageStatus start = timing.Advance(AtGate(course.StartStation, 3, 0, 2));
        Require(start.IsRunning, "le franchissement doit lancer le chrono");
        RequireNear(start.ElapsedSeconds, StepSeconds * .75, "départ au premier quart du pas");

        int tick = 2 + delayAfterStart;
        foreach (float station in course.CheckpointStations)
        {
            timing.Advance(AtGate(station, -1, 0, ++tick));
            timing.Advance(AtGate(station, 1, 0, ++tick));
        }

        timing.Advance(AtGate(course.FinishStation, -3, 0, ++tick));
        StageStatus finish = timing.Advance(AtGate(course.FinishStation, 1, 0, ++tick));
        elapsed = (tick - .25 - 1.25) * StepSeconds;
        return finish;
    }

    private StageSample OnRoad(float station, int tick) => new(course.Road.At(station).Center, tick * StepSeconds);

    private StageSample AtGate(float station, float longitudinal, float lateral, int tick)
    {
        RoadFrame frame = course.Road.At(station);
        Vector3 point = frame.AtOffset(lateral) + new Vector3(frame.Forward * longitudinal, 0);
        return new(point, tick * StepSeconds);
    }

    private static void RequireNear(double actual, double expected, string message) =>
        Require(Math.Abs(actual - expected) <= 1e-7, $"{message} ({actual:R} au lieu de {expected:R})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
