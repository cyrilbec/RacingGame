using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using Xunit;

namespace RacingGame.Physics.Tests.Piste;

/// <summary>Plan 136, prompt 06 : les journaux différés de gomme et d'eau rejouent les écritures directes au bit près (contrat-piste.md).</summary>
public sealed class TrackEffectsJournalTests
{
    private const float Length = 1000f, HalfWidth = 6f;

    private static TrackRubberState NewRubber()
    {
        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(Length, new Vector3(2f, 0f, 0f), Vector2.UnitX, 0, 0)], []);
        RubberGrid grid = new(Length, HalfWidth);
        Random random = new(7);
        for (int i = 0; i < grid.Rubber.Length; i += 3) { grid.Rubber[i] = random.NextSingle(); grid.Marbles[i] = random.NextSingle(); grid.Debris[i] = random.NextSingle(); }
        return new TrackRubberState(road, grid, new RubberSettings());
    }

    private static TrackWaterState NewWater()
    {
        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(Length, new Vector3(2f, 0f, 0f), Vector2.UnitX, 0, 0)], []);
        TrackWaterState water = new(road, TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(Length, HalfWidth), .02f), new TrackWaterSettings(), WeatherTimeline.Dry);
        water.Reset(InitialTrackWater.Soaked);
        return water;
    }

    private static byte[] Save(RacingGame.Physics.Contracts.ISimulationStateStore store)
    {
        byte[] bytes = new byte[store.StateSizeBytes];
        store.SaveState(bytes);
        return bytes;
    }

    private readonly record struct Op(int Kind, float Station, float Offset, float Sign, float Power, float Load, float Rolled, float Dt, float Width, bool Wet);

    private static Op[] Operations(int count)
    {
        Random random = new(11);
        Op[] ops = new Op[count];
        for (int i = 0; i < count; i++)
        {
            // Stations concentrées sur 40 m : les écritures se recouvrent, l'ordre compte.
            float station = 100f + random.NextSingle() * 40f, offset = (random.NextSingle() * 2f - 1f) * (HalfWidth + .3f);
            ops[i] = new Op(i % 4, station, offset, random.NextSingle() < .5f ? -1f : 1f, random.NextSingle() * 60_000f, 1000f + random.NextSingle() * 4000f,
                random.NextSingle(), .001f, .2f + random.NextSingle() * .15f, random.NextSingle() < .3f);
        }
        return ops;
    }

    private static void Apply(Op op, TrackRubberState rubber, TrackWaterState water)
    {
        switch (op.Kind)
        {
            case 0: rubber.DepositFromWheel(op.Station, op.Offset, op.Sign, op.Power, op.Load, op.Rolled, op.Dt, op.Width, op.Wet); break;
            case 1: rubber.DepositDebris(op.Station, op.Offset, op.Rolled * 3f); break;
            case 2: rubber.ThrowDebris(op.Station, op.Offset, op.Power); break;
            default: water.ApplyWheelPass(op.Station, op.Offset, op.Width, 5f + op.Rolled * 40f, op.Dt); break;
        }
    }

    [Fact(DisplayName = "journaux de piste : dépôts et passes différés puis rejoués identiques au bit près aux écritures directes, à ordre égal")]
    public void Journal_DeferredThenReplayedEqualsDirect()
    {
        Op[] ops = Operations(4000);
        TrackRubberState directRubber = NewRubber(), deferredRubber = NewRubber();
        TrackWaterState directWater = NewWater(), deferredWater = NewWater();
        foreach (Op op in ops) Apply(op, directRubber, directWater);

        RubberDepositJournal rubberJournal = new(ops.Length);
        WheelVolumeJournal waterJournal = new(ops.Length);
        byte[] rubberBefore = Save(deferredRubber), waterBefore = Save(deferredWater);
        TrackRubberState.JournalOnThisThread = rubberJournal;
        TrackWaterState.JournalOnThisThread = waterJournal;
        try { foreach (Op op in ops) Apply(op, deferredRubber, deferredWater); }
        finally { TrackRubberState.JournalOnThisThread = null; TrackWaterState.JournalOnThisThread = null; }
        Assert.Equal(rubberBefore, Save(deferredRubber));
        Assert.Equal(waterBefore, Save(deferredWater));
        Assert.True(rubberJournal.Count > 0 && waterJournal.PassCount > 0);

        TouchedCells rubberTouched = new(deferredRubber.CellCount, 1 << 20), waterTouched = new(deferredWater.CellCount, 1 << 20);
        float[] rubberCopy = deferredRubber.Grid.Rubber.ToArray(), marblesCopy = deferredRubber.Grid.Marbles.ToArray(), debrisCopy = deferredRubber.Grid.Debris.ToArray();
        float[] depthCopy = deferredWater.Depths.ToArray();
        deferredWater.ReplayJournal(waterJournal, waterTouched);
        deferredRubber.ReplayJournal(rubberJournal, rubberTouched);
        Assert.Equal(0, rubberJournal.Count + waterJournal.PassCount);

        Assert.Equal(Save(directRubber), Save(deferredRubber));
        Assert.Equal(Save(directWater), Save(deferredWater));
        Assert.Equal(directWater.Budget, deferredWater.Budget);

        // Toute cellule qui a changé est annoncée, sans doublon.
        HashSet<int> rubberSeen = [.. rubberTouched.Cells.ToArray()], waterSeen = [.. waterTouched.Cells.ToArray()];
        Assert.Equal(rubberTouched.Count, rubberSeen.Count);
        Assert.Equal(waterTouched.Count, waterSeen.Count);
        int changedRubber = 0, changedWater = 0;
        for (int i = 0; i < rubberCopy.Length; i++)
        {
            bool changed = rubberCopy[i] != deferredRubber.Grid.Rubber[i] || marblesCopy[i] != deferredRubber.Grid.Marbles[i] || debrisCopy[i] != deferredRubber.Grid.Debris[i];
            if (!changed) continue;
            changedRubber++;
            Assert.Contains(i, rubberSeen);
        }
        for (int i = 0; i < depthCopy.Length; i++)
        {
            if (depthCopy[i] == deferredWater.Depths[i]) continue;
            changedWater++;
            Assert.Contains(i, waterSeen);
        }
        Assert.True(changedRubber > 0 && changedWater > 0);
        Assert.Equal(0, rubberTouched.Overflow + waterTouched.Overflow);
    }

    [Fact(DisplayName = "journaux de piste : un journal plein compte le débordement et ignore l'entrée")]
    public void Journal_OverflowIsCounted()
    {
        RubberDepositJournal rubber = new(2);
        for (int i = 0; i < 5; i++) rubber.AddWheel(1f, 0f, 1f, 1f, 1f, 1f, .001f, .3f, false);
        Assert.Equal(2, rubber.Count);
        Assert.Equal(3, rubber.Overflow);
        WheelVolumeJournal water = new(3);
        for (int i = 0; i < 5; i++) water.AddPass(1f, 0f, .3f, 10f, .001f);
        Assert.Equal(3, water.PassCount);
        Assert.Equal(2, water.Overflow);
    }

    [Fact(DisplayName = "journaux de piste : ReadCell puis WriteCells des cellules touchées laissent l'état identique au bit près")]
    public void Cells_ReadThenWriteIsIdentity()
    {
        Op[] ops = Operations(2000);
        TrackRubberState rubber = NewRubber();
        TrackWaterState water = NewWater();
        RubberDepositJournal rubberJournal = new(ops.Length);
        WheelVolumeJournal waterJournal = new(ops.Length);
        TrackRubberState.JournalOnThisThread = rubberJournal;
        TrackWaterState.JournalOnThisThread = waterJournal;
        try { foreach (Op op in ops) Apply(op, rubber, water); }
        finally { TrackRubberState.JournalOnThisThread = null; TrackWaterState.JournalOnThisThread = null; }
        TrackRubberState start = NewRubber();
        TrackWaterState startWater = NewWater();
        TouchedCells rubberTouched = new(rubber.CellCount, 1 << 20), waterTouched = new(water.CellCount, 1 << 20);
        water.ReplayJournal(waterJournal, waterTouched);
        rubber.ReplayJournal(rubberJournal, rubberTouched);

        RubberCell[] rubberCells = new RubberCell[rubberTouched.Count];
        for (int i = 0; i < rubberCells.Length; i++) rubberCells[i] = rubber.ReadCell(rubberTouched.Cells[i]);
        WaterCell[] waterCells = new WaterCell[waterTouched.Count];
        for (int i = 0; i < waterCells.Length; i++) waterCells[i] = water.ReadCell(waterTouched.Cells[i]);

        byte[] rubberBytes = Save(rubber), waterBytes = Save(water);
        rubber.WriteCells(rubberTouched.Cells, rubberCells);
        water.WriteCells(waterTouched.Cells, waterCells);
        Assert.Equal(rubberBytes, Save(rubber));
        Assert.Equal(waterBytes, Save(water));

        // Du départ aux mêmes cellules : le même état.
        start.WriteCells(rubberTouched.Cells, rubberCells);
        startWater.WriteCells(waterTouched.Cells, waterCells);
        Assert.Equal(rubberBytes, Save(start));
        Assert.Equal(water.ContentHash(), startWater.ContentHash());
    }
}
