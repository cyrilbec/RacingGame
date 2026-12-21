using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session.Race;

namespace RacingGame.Harness;

/// <summary>
/// Piste du serveur et cellules qui font foi, sous pluie et gomme (plan 139, contrat-piste.md, section 6) : Sebring, Porsche 992 GT3 R, 2 humains et
/// 4 IA, 1 000 Hz, conditions de référence, 60 s vraies. Mesure : (a) la gomme que le client d'un humain voit sur les cellules où seule la voiture de
/// l'autre est passée ; (b) l'écart des cellules de gomme envoyées, 0,1 s après leur livraison, entre le client et le serveur, loin de toute voiture ;
/// (b') l'écart d'eau client-serveur sur toute la grille à la fin des 60 s (l'eau n'est pas balayée) ; (c) les octets de charge utile reçus par client.
/// </summary>
public static class PisteReseauScenarios
{
    public const int AiCount = 4, HumanCount = 2, Hz = 1000;
    public const double Seconds = 60, SnapshotSeconds = 25, CheckDelaySeconds = .1;

    /// <summary>Distance (m, le long de la piste) en dessous de laquelle une cellule est trop près d'une voiture pour être comparée.</summary>
    public const float FreshMeters = 10f;

    public static readonly float RubberEpsilon = ServerTrack.RubberEpsilon;

    /// <param name="OnlyCells">Cellules de gomme où seule la voiture de l'autre humain était passée à <see cref="SnapshotSeconds"/> (par client).</param>
    /// <param name="OtherRubber">Somme de <c>Rubber</c> du client sur ces cellules (par client).</param>
    /// <param name="RubberGap">Plus grand écart client-serveur des cellules de gomme envoyées, 0,1 s après livraison (par client).</param>
    /// <param name="WaterP999Meters">99,9e centile de l'écart d'eau client-serveur à la fin, en mètres, sur les cellules loin des voitures et des cuvettes profondes (par client).</param>
    /// <param name="WaterOver02">Cellules d'eau comparées dont l'écart dépasse 0,2 mm (par client).</param>
    /// <param name="RubberChecked">Cellules de gomme comparées ; <paramref name="WaterChecked"/> : cellules d'eau comparées (par client).</param>
    /// <param name="Dropped">Messages ignorés : serveur, puis chaque client.</param>
    /// <param name="AllocatedBytes">Octets alloués par les pas après 5 s : serveur, puis chaque client.</param>
    /// <param name="PayloadBytesPerSecond">Octets de charge utile reçus par client et par seconde ; journaux et cellules à part.</param>
    public sealed record Result(long[] OnlyCells, double[] OtherRubber, float[] RubberGap, float[] WaterP999Meters, long[] WaterOver02, long[] RubberChecked, long[] WaterChecked,
        long[] Dropped, long[] AllocatedBytes, double[] PayloadBytesPerSecond, double[] JournalBytesPerSecond, double[] CellBytesPerSecond,
        long[] Steps, long ServerSteps, long ServerJournalBytes, long ServerCellBytes, long ServerCellMessages, long CellBacklogSteps, long Rejected, long Overflow,
        long CellsSent, int RubberCells, int WaterCells);

    // The cells a client received, waiting for their check 0.1 s later. Preallocated: the observer runs inside the steps, which must not allocate.
    private sealed class Pending(int cellCapacity, int recordCapacity)
    {
        public readonly double[] Time = new double[recordCapacity];
        public readonly int[] Start = new int[recordCapacity], Count = new int[recordCapacity];
        public readonly int[] Cells = new int[cellCapacity];
        public int Head, Tail, Used, Lost;

        public void Add(double time, ReadOnlySpan<int> cells)
        {
            int next = (Tail + 1) % Time.Length;
            if (next == Head || Used + cells.Length > Cells.Length) { Lost++; return; }
            Time[Tail] = time; Start[Tail] = Used; Count[Tail] = cells.Length;
            cells.CopyTo(Cells.AsSpan(Used));
            Used += cells.Length;
            Tail = next;
        }

        public void Pop()
        {
            Head = (Head + 1) % Time.Length;
            if (Head == Tail) { Used = 0; }
        }

        public bool IsEmpty => Head == Tail;
    }

    private sealed class CellWatcher(NetworkRig rig, RigClient client, Pending pending) : ITrackEffectsObserver
    {
        private long _seen;

        public void OnApplied(long step, ReadOnlySpan<int> rubberCells, ReadOnlySpan<int> waterCells)
        {
            long cells = client.Session.TrackEffects!.CellPayloads;
            if (cells == _seen) return;
            _seen = cells;
            if (rubberCells.Length > 0) pending.Add(rig.TrueSeconds, rubberCells);
        }
    }

    public static Result Run() => Run(Seconds);

    public static Result Run(double seconds) => Run(seconds, RigTransport.Simulated);

    public static Result Run(double seconds, RigTransport transport)
    {
        NetworkRigSetup setup = new("sebring", HarnessLoader.ReferenceVehicle, Hz, AiCount, HumanCount, NetworkConditions.Reference, new double[HumanCount],
            ComposeNetwork: true, Wet: true, Rubber: true, Transport: transport);
        using NetworkRig rig = new(setup);
        ServerTrack track = rig.RaceServer.Track ?? throw new InvalidOperationException("Le serveur n'a pas de piste.");
        TrackRubberState serverRubber = track.Rubber ?? throw new InvalidOperationException("Pas de gomme.");
        TrackWaterState serverWater = track.Water ?? throw new InvalidOperationException("Pas d'eau.");
        int cars = AiCount + HumanCount;

        // Cells each car's effects wrote at the server: bit i = the participant i (humans 0 and AiCount + 1, the AIs 1 to AiCount).
        byte[] passed = new byte[serverRubber.CellCount];
        track.ObservePassages((car, cells) =>
        {
            byte bit = (byte)(1 << car);
            foreach (int cell in cells) passed[cell] |= bit;
        });

        Pending[] pending = new Pending[HumanCount];
        float[] rubberGap = new float[HumanCount];
        long[] rubberChecked = new long[HumanCount];
        for (int h = 0; h < HumanCount; h++)
        {
            pending[h] = new Pending(1 << 20, 1 << 12);
            rig.Clients[h].Session.TrackEffects!.Observer = new CellWatcher(rig, rig.Clients[h], pending[h]);
        }
        float[] carStations = new float[cars];
        float rubberStep = serverRubber.Grid.LengthMeters / serverRubber.Grid.StationCells;
        float lengthMeters = serverRubber.Grid.LengthMeters;
        bool loop = Vector2.Distance(serverRubber.Road.Frames[0].XY, serverRubber.Road.Frames[^1].XY) < 10f;

        rig.AfterClientStep = who =>
        {
            int h = who.Id == ParticipantId.Local ? 0 : 1;
            Pending queue = pending[h];
            double now = rig.TrueSeconds;
            if (queue.IsEmpty || queue.Time[queue.Head] + CheckDelaySeconds > now) return;
            // Car stations along the road, once for the record.
            int car = 0;
            for (int i = 0; i < AiCount; i++)
                carStations[car++] = Station(serverRubber, rig.RaceServer.World!.Result(i).State.PositionMeters);
            foreach (RigClient client in rig.Clients)
                carStations[car++] = Station(serverRubber, ((IVehicleStepSource)client.Solver!).ReadFrame().State.PositionMeters);
            int head = queue.Head;
            ReadOnlySpan<int> cells = queue.Cells.AsSpan(queue.Start[head], queue.Count[head]);
            int laterals = serverRubber.Grid.LateralCells;
            foreach (int cell in cells)
            {
                if (Near(cell / laterals * rubberStep, carStations, lengthMeters, loop)) continue;
                RubberCell mine = who.Rubber!.ReadCell(cell), theirs = serverRubber.ReadCell(cell);
                float gap = MathF.Max(MathF.Abs(mine.Rubber - theirs.Rubber), MathF.Max(MathF.Abs(mine.Marbles - theirs.Marbles), MathF.Abs(mine.Debris - theirs.Debris)));
                rubberChecked[h]++;
                if (gap > rubberGap[h]) rubberGap[h] = gap;
            }
            queue.Pop();
        };

        rig.RunFor(Math.Min(SnapshotSeconds, seconds));
        long[] onlyCells = new long[HumanCount];
        double[] otherRubber = new double[HumanCount];
        // Human h sees the rubber of the other human: the cells where only the other's car had passed.
        int[] bits = [0, AiCount + 1];
        for (int h = 0; h < HumanCount; h++)
        {
            byte only = (byte)(1 << bits[1 - h]);
            Span<float> rubber = rig.Clients[h].Rubber!.Grid.Rubber;
            for (int cell = 0; cell < passed.Length; cell++)
            {
                if (passed[cell] != only) continue;
                onlyCells[h]++;
                otherRubber[h] += rubber[cell];
            }
        }
        if (seconds > SnapshotSeconds) rig.RunFor(seconds - SnapshotSeconds);

        // (b'): the whole water grid at the end, after the last step (so outside the allocation count): cells away from every car and from any cell
        // deeper than the basin capacity within 2 cells (the pre-existing unbounded shoulder cells of Sebring).
        float waterStep = serverWater.Layout.LengthMeters / serverWater.Layout.StationCells;
        int car = 0;
        for (int i = 0; i < AiCount; i++) carStations[car++] = Station(serverRubber, rig.RaceServer.World!.Result(i).State.PositionMeters);
        foreach (RigClient client in rig.Clients) carStations[car++] = Station(serverRubber, ((IVehicleStepSource)client.Solver!).ReadFrame().State.PositionMeters);
        int waterLaterals = serverWater.Layout.LateralCells;
        float[] waterP999 = new float[HumanCount];
        long[] waterOver02 = new long[HumanCount], waterChecked = new long[HumanCount];
        for (int h = 0; h < HumanCount; h++)
        {
            List<float> gaps = new(serverWater.CellCount);
            for (int cell = 0; cell < serverWater.CellCount; cell++)
            {
                if (Near(cell / waterLaterals * waterStep, carStations, lengthMeters, loop) || !Clean(serverWater, cell, waterLaterals)) continue;
                float gap = MathF.Abs(rig.Clients[h].Water!.ReadCell(cell).DepthMeters - serverWater.ReadCell(cell).DepthMeters);
                gaps.Add(gap);
                if (gap > 2e-4f) waterOver02[h]++;
            }
            gaps.Sort();
            waterChecked[h] = gaps.Count;
            waterP999[h] = gaps.Count == 0 ? 0 : gaps[Math.Min(gaps.Count - 1, (int)Math.Ceiling(gaps.Count * .999) - 1)];
        }
        RigClient[] clients = [.. rig.Clients];
        return new Result(onlyCells, otherRubber, rubberGap, waterP999, waterOver02, rubberChecked, waterChecked,
            [rig.Server.Dropped, .. clients.Select(c => c.Dropped)], [rig.Server.AllocatedBytes, .. clients.Select(c => c.AllocatedBytes)],
            [.. clients.Select(c => c.Link.PayloadBytes / seconds)], [.. clients.Select(c => c.Link.JournalBytes / seconds)], [.. clients.Select(c => c.Link.CellBytes / seconds)],
            [.. clients.Select(c => c.Steps)], rig.Server.Steps, rig.RaceServer.JournalBytes, track.CellBytes, track.CellMessages, track.CellBacklogSteps,
            clients.Sum(c => c.Session.TrackEffects!.PayloadsRejected), clients.Sum(c => c.Session.TrackJournalOverflow) + rig.RaceServer.TrackOverflow,
            track.CellsSent, serverRubber.CellCount, serverWater.CellCount);
    }

    // No cell deeper than the basin capacity within 2 cells.
    private static bool Clean(TrackWaterState water, int cell, int laterals)
    {
        int rows = water.CellCount / laterals, r0 = cell / laterals, l0 = cell % laterals;
        for (int dr = -2; dr <= 2; dr++)
            for (int dl = -2; dl <= 2; dl++)
            {
                int r = ((r0 + dr) % rows + rows) % rows, l = l0 + dl;
                if (l < 0 || l >= laterals) continue;
                if (water.ReadCell(r * laterals + l).DepthMeters > TrackDrainageMap.MaxCapacityMeters) return false;
            }
        return true;
    }

    private static float Station(TrackRubberState rubber, Vector3 position) => rubber.Road.Project(new Vector2(position.X, position.Y)).Station;

    private static bool Near(float cellStation, float[] cars, float length, bool loop)
    {
        foreach (float car in cars)
        {
            float d = MathF.Abs(cellStation - car);
            if (loop) d = MathF.Min(d, length - d);
            if (d <= FreshMeters) return true;
        }
        return false;
    }
}
