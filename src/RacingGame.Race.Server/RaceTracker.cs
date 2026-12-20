using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>
/// Progression de chaque participant le long du circuit : progression cumulée P, tours finis, repères tous les 50 m pour les écarts, arrivée
/// et classement (contrat-directeur.md, « Progression et tours », « Repères et écarts », « Classement »). Tout est alloué à la construction ;
/// aucune allocation dans le pas.
/// </summary>
internal sealed class RaceTracker
{
    internal const double MarkSpacing = 50.0;
    private const int Max = ParticipantId.MaxParticipants;

    private readonly RoadAlignment _road;
    private readonly double _length, _origin;
    private readonly int _hz, _markCapacity;

    private readonly bool[] _active = new bool[Max], _finished = new bool[Max];
    private readonly double[] _station = new double[Max], _progress = new double[Max];
    private readonly int[] _laps = new int[Max], _order = new int[Max], _warnings = new int[Max], _penaltyMs = new int[Max], _markNext = new int[Max];
    private readonly long[] _finishStep = new long[Max];
    private readonly long[] _marks;
    private readonly int[] _rank = new int[Max];
    private int _rankCount;

    public RaceTracker(RoadAlignment road, float startStation, int hz, int laps)
    {
        _road = road;
        _length = road.Length;
        _origin = startStation;
        _hz = hz;
        _markCapacity = (int)Math.Ceiling(laps * _length / MarkSpacing) + 2;
        _marks = new long[Max * _markCapacity];
        Reset();
    }

    public int FinishedCount { get; private set; }

    public int RankCount => _rankCount;

    public int Rank(int position) => _rank[position];

    public bool IsActive(int participant) => _active[participant];

    public bool IsFinished(int participant) => _finished[participant];

    public int Laps(int participant) => _laps[participant];

    public double Progress(int participant) => _progress[participant];

    public long FinishStep(int participant) => _finishStep[participant];

    public void Reset()
    {
        Array.Clear(_active);
        Array.Clear(_finished);
        Array.Clear(_station);
        Array.Clear(_progress);
        Array.Clear(_laps);
        Array.Clear(_order);
        Array.Clear(_warnings);
        Array.Clear(_penaltyMs);
        Array.Clear(_markNext);
        Array.Fill(_finishStep, -1L);
        Array.Fill(_marks, -1L);
        FinishedCount = 0;
        _rankCount = 0;
    }

    public double WrapHalf(double d) => d - _length * Math.Round(d / _length);

    public double WrapPos(double d) => d - _length * Math.Floor(d / _length);

    /// <summary>Pose du participant à ce pas : la première fixe sa progression à l'origine, les suivantes l'avancent du plus court déplacement.</summary>
    public void Observe(int participant, Vector2 position)
    {
        double s = _road.Project(position).Station;
        if (!_active[participant])
        {
            _active[participant] = true;
            _progress[participant] = WrapHalf(s - _origin);
        }
        else _progress[participant] += WrapHalf(s - _station[participant]);
        _station[participant] = s;
    }

    /// <summary>Enregistre les repères atteints par le participant.</summary>
    public void UpdateMarks(int participant, long relativeStep)
    {
        double p = _progress[participant];
        if (p < 0) return;
        int next = _markNext[participant];
        while (next < _markCapacity && p >= next * MarkSpacing)
        {
            _marks[participant * _markCapacity + next] = relativeStep;
            next++;
        }
        _markNext[participant] = next;
    }

    /// <summary>Tours finis du participant s'ils ont augmenté depuis le dernier appel, sinon -1.</summary>
    public int RaiseLaps(int participant)
    {
        double p = _progress[participant];
        if (p < 0) return -1;
        int count = (int)Math.Floor(p / _length);
        if (count <= _laps[participant]) return -1;
        _laps[participant] = count;
        return count;
    }

    public int Finish(int participant, long relativeStep)
    {
        _finished[participant] = true;
        _finishStep[participant] = relativeStep;
        _order[participant] = ++FinishedCount;
        return FinishedCount;
    }

    public int ActiveCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Max; i++) if (_active[i]) n++;
            return n;
        }
    }

    public int Warnings(int participant) => _warnings[participant];

    public void AddWarning(int participant) => _warnings[participant]++;

    public int PenaltyMs(int participant) => _penaltyMs[participant];

    public void AddPenaltyMs(int participant, int ms) => _penaltyMs[participant] += ms;

    /// <summary>Trie les participants actifs par insertion dans l'ordre du mode ; égalité : identifiant croissant.</summary>
    public void Sort(bool racing, bool final)
    {
        int n = 0;
        for (int i = 0; i < Max; i++) if (_active[i]) _rank[n++] = i;
        _rankCount = n;
        for (int a = 1; a < n; a++)
        {
            int item = _rank[a];
            int b = a - 1;
            while (b >= 0 && Before(item, _rank[b], racing, final))
            {
                _rank[b + 1] = _rank[b];
                b--;
            }
            _rank[b + 1] = item;
        }
    }

    private bool Before(int x, int y, bool racing, bool final)
    {
        if (racing && _finished[x] != _finished[y]) return _finished[x];
        if (racing && _finished[x])
        {
            if (final)
            {
                if (_laps[x] != _laps[y]) return _laps[x] > _laps[y];
                long kx = _finishStep[x] * 1000L + _penaltyMs[x] * (long)_hz;
                long ky = _finishStep[y] * 1000L + _penaltyMs[y] * (long)_hz;
                return kx != ky && kx < ky;
            }
            return _finishStep[x] != _finishStep[y] && _finishStep[x] < _finishStep[y];
        }
        return _progress[x] > _progress[y];
    }

    /// <summary>Écart de <paramref name="i"/> à <paramref name="j"/> qui le précède : tours entiers ou millisecondes.</summary>
    public void Gap(int i, int j, out short laps, out int ms)
    {
        laps = 0;
        ms = 0;
        if (i == j) return;
        double diff = _progress[j] - _progress[i];
        if (diff >= _length)
        {
            laps = (short)Math.Floor(diff / _length);
            return;
        }
        if (_finished[i] && _finished[j])
        {
            ms = (int)((_finishStep[i] - _finishStep[j]) * 1000L / _hz);
            return;
        }
        double p = _progress[i];
        if (p < 0) return;
        int m = (int)Math.Floor(p / MarkSpacing);
        if (m >= _markCapacity) return;
        long ti = _marks[i * _markCapacity + m], tj = _marks[j * _markCapacity + m];
        if (ti >= 0 && tj >= 0) ms = (int)((ti - tj) * 1000L / _hz);
    }

    public float LapProgress01(int participant) => (float)(WrapPos(_station[participant] - _origin) / _length);

    /// <summary>Remplit le tableau trié par <see cref="Sort"/>.</summary>
    public void Fill(StandingsTable table)
    {
        int leader = _rankCount > 0 ? _rank[0] : 0;
        table.Count = (byte)_rankCount;
        for (int k = 0; k < _rankCount; k++)
        {
            int i = _rank[k];
            ref StandingsEntry entry = ref table.Entries[k];
            entry.Participant = (byte)i;
            entry.Position = (byte)(k + 1);
            entry.LapsCompleted = (short)_laps[i];
            entry.Finished = (byte)(_finished[i] ? 1 : 0);
            entry.Warnings = (byte)Math.Min(_warnings[i], 255);
            entry.PenaltyMs = _penaltyMs[i];
            entry.LapProgress01 = LapProgress01(i);
            if (k == 0)
            {
                entry.GapAheadLaps = 0; entry.GapAheadMs = 0; entry.GapLeaderLaps = 0; entry.GapLeaderMs = 0;
                continue;
            }
            Gap(i, _rank[k - 1], out entry.GapAheadLaps, out entry.GapAheadMs);
            Gap(i, leader, out entry.GapLeaderLaps, out entry.GapLeaderMs);
        }
    }
}
