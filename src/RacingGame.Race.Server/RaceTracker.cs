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
    private readonly int[] _roadHint = new int[Max]; // mémo de la projection, sans effet sur le résultat
    private readonly int[] _rank = new int[Max];
    // Règles (contrat-directeur.md, « Pénalités » et « Drapeaux ») : dernière pose, vitesse et part hors bitume, pose de départ, pas lents et hors piste consécutifs.
    private readonly Vector2[] _pose = new Vector2[Max], _startPose = new Vector2[Max];
    private readonly float[] _speed = new float[Max], _offRoad = new float[Max];
    private readonly int[] _slowSteps = new int[Max], _offSteps = new int[Max];
    private readonly bool[] _falseStart = new bool[Max], _removed = new bool[Max];
    // Participants dont les tours sont vérifiés (contrat-participants.md, section 5) : tiers du tour observés, tour souillé par une téléportation, tour de progression atteint.
    private readonly bool[] _verified = new bool[Max], _voided = new bool[Max], _unverified = new bool[Max];
    private readonly byte[] _thirds = new byte[Max];
    private readonly int[] _cursor = new int[Max];
    internal const float FalseStartMeters = 0.5f, OffRoadThreshold = 0.999f, SlowMps = 8f, YellowMeters = 300f, BlueMinMeters = 30f;
    internal const int PenaltyMsPerOffence = 5000, WarningsPerPenalty = 3;
    private int _rankCount;

    public RaceTracker(RoadAlignment road, double lapLength, float startStation, int hz, int laps)
    {
        _road = road;
        _length = lapLength;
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

    /// <summary>Participant déconnecté : il garde sa progression, mais ne compte plus ni pour les drapeaux, ni pour la fin de course, ni pour les règles.</summary>
    public bool IsRemoved(int participant) => _removed[participant];

    public void SetRemoved(int participant, bool removed) => _removed[participant] = removed;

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
        Array.Clear(_pose);
        Array.Clear(_startPose);
        Array.Clear(_speed);
        Array.Clear(_offRoad);
        Array.Clear(_slowSteps);
        Array.Clear(_offSteps);
        Array.Clear(_falseStart);
        Array.Clear(_removed);
        Array.Clear(_verified);
        Array.Clear(_voided);
        Array.Clear(_unverified);
        Array.Clear(_thirds);
        Array.Clear(_cursor);
        Array.Fill(_finishStep, -1L);
        Array.Fill(_marks, -1L);
        FinishedCount = 0;
        _rankCount = 0;
    }

    public double WrapHalf(double d) => d - _length * Math.Round(d / _length);

    public double WrapPos(double d) => d - _length * Math.Floor(d / _length);

    /// <summary>Pose du participant à ce pas : la première fixe sa progression à l'origine, les suivantes l'avancent du plus court déplacement.</summary>
    public void Observe(int participant, Vector2 position, float speedMps = 0f, float offRoadShare01 = 0f)
    {
        double s = _road.Project(position, ref _roadHint[participant]).Station;
        _pose[participant] = position;
        _speed[participant] = speedMps;
        _offRoad[participant] = offRoadShare01;
        if (!_active[participant])
        {
            _active[participant] = true;
            _startPose[participant] = position;
            _progress[participant] = WrapHalf(s - _origin);
        }
        else _progress[participant] += WrapHalf(s - _station[participant]);
        _station[participant] = s;
        if (_verified[participant])
        {
            double fraction = (_progress[participant] - _cursor[participant] * _length) / _length;
            if (fraction >= 0 && fraction < 1) _thirds[participant] |= (byte)(1 << (int)(fraction * 3));
        }
    }

    /// <summary>Les tours du participant ne comptent que s'il a été observé dans chacun des trois tiers du tour et sans téléportation.</summary>
    public void SetVerified(int participant) => _verified[participant] = true;

    /// <summary>Le tour en cours du participant ne comptera pas.</summary>
    public void VoidLap(int participant) => _voided[participant] = true;

    /// <summary>Annule rétroactivement <paramref name="count"/> tours déjà comptés (vérification par re-simulation) ; le classement final en tient compte.</summary>
    public void RevokeLaps(int participant, int count) => _laps[participant] = Math.Max(0, _laps[participant] - count);

    /// <summary>Les tours du participant n'ont pas pu être vérifiés : ils restent comptés et marqués.</summary>
    public void MarkUnverified(int participant) => _unverified[participant] = true;

    public bool IsUnverified(int participant) => _unverified[participant];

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
        if (_verified[participant])
        {
            int cursor = _cursor[participant];
            if (count <= cursor) return -1;
            bool valid = _thirds[participant] == 7 && !_voided[participant];
            _cursor[participant] = count;
            _thirds[participant] = 0;
            _voided[participant] = false;
            if (!valid) return -1;
            _laps[participant] += count - cursor;
            return _laps[participant];
        }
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
            for (int i = 0; i < Max; i++) if (_active[i] && !_removed[i]) n++;
            return n;
        }
    }

    public int Warnings(int participant) => _warnings[participant];

    public void AddWarning(int participant) => _warnings[participant]++;

    public int PenaltyMs(int participant) => _penaltyMs[participant];

    public void AddPenaltyMs(int participant, int ms) => _penaltyMs[participant] += ms;

    /// <summary>Départ anticipé : vrai une seule fois par voiture, quand elle s'est écartée de plus de 0,5 m de sa pose de départ ; la pénalité de 5 s est ajoutée.</summary>
    public bool CheckFalseStart(int participant)
    {
        if (_falseStart[participant] || Vector2.DistanceSquared(_pose[participant], _startPose[participant]) <= FalseStartMeters * FalseStartMeters) return false;
        _falseStart[participant] = true;
        _penaltyMs[participant] += PenaltyMsPerOffence;
        return true;
    }

    /// <summary>Le participant n'aura pas de pénalité de départ anticipé (il arrive en cours de course).</summary>
    public void ExemptFalseStart(int participant) => _falseStart[participant] = true;

    /// <summary>Limites de piste : compte les pas hors piste ; au retour sur la piste, rend le total d'avertissements si la sortie a duré au moins <paramref name="minSteps"/> pas, sinon 0.</summary>
    public int UpdateLimits(int participant, int minSteps)
    {
        if (_offRoad[participant] >= OffRoadThreshold)
        {
            _offSteps[participant]++;
            return 0;
        }
        int n = _offSteps[participant];
        _offSteps[participant] = 0;
        return n > 0 && n >= minSteps ? ++_warnings[participant] : 0;
    }

    /// <summary>Compteur de pas consécutifs sous 8 m/s.</summary>
    public void UpdateSlow(int participant)
    {
        if (_speed[participant] < SlowMps) _slowSteps[participant]++;
        else _slowSteps[participant] = 0;
    }

    /// <summary>Drapeaux du participant : vert, jaune (voiture lente devant, à 300 m au plus), bleu (voiture à plus d'un demi-tour de progression derrière, au plus à max(30 m, sa vitesse)) ; le damier est ajouté par le directeur. Le résultat du participant 0 est celui du joueur.</summary>
    public byte Flags(int participant, bool green)
    {
        if (!_active[participant] || _finished[participant]) return 0;
        byte flags = green ? (byte)RaceFlags.Green : (byte)0;
        double me = _station[participant];
        int slow = 2 * _hz;
        for (int j = 0; j < Max; j++)
        {
            if (j == participant || !_active[j] || _finished[j] || _removed[j]) continue;
            if ((flags & (byte)RaceFlags.Yellow) == 0 && _slowSteps[j] >= slow)
            {
                double ahead = WrapPos(_station[j] - me);
                if (ahead > 0 && ahead <= YellowMeters) flags |= (byte)RaceFlags.Yellow;
            }
            if ((flags & (byte)RaceFlags.Blue) == 0 && _progress[j] - _progress[participant] > _length / 2)
            {
                double behind = WrapPos(me - _station[j]);
                if (behind > 0 && behind <= Math.Max(BlueMinMeters, _speed[j])) flags |= (byte)RaceFlags.Blue;
            }
        }
        return flags;
    }

    public bool IsFinishedAt(int participant, long relativeStep) => _finished[participant] && _finishStep[participant] == relativeStep;

    /// <summary>Place du participant (1 = en tête) selon l'ordre de <see cref="Sort"/> ; 0 s'il n'est pas actif. Sans allocation, sans toucher au classement trié.</summary>
    public int PositionOf(int participant, bool racing, bool final)
    {
        if (!_active[participant]) return 0;
        int position = 1;
        for (int j = 0; j < Max; j++)
        {
            if (j == participant || !_active[j]) continue;
            if (Before(j, participant, racing, final) || (j < participant && !Before(participant, j, racing, final))) position++;
        }
        return position;
    }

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
