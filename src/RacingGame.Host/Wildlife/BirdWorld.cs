using System.Numerics;
using RacingGame.Frontend.Wildlife;
using RacingGame.Session;

namespace RacingGame.Host.Wildlife;

/// <summary>État d'un groupe d'oiseaux.</summary>
internal enum BirdGroupState : byte { Calm, Alert, Airborne, Landing }

/// <summary>Pose d'un oiseau, repère ISO 8855 ; <c>Mesh</c> : 0 posé, 1 en vol ; <c>Species</c> : indice de <see cref="BirdWorldDefinition.Species"/>.</summary>
internal readonly record struct BirdPose(Vector3 PositionMeters, float YawRad, float PitchRad, float RollRad, float Scale,
    float FlapPhase01, float FlapAmplitude01, float Head01, byte Species, byte Mesh);

/// <summary>
/// Comportement des oiseaux (plan 64, <c>contrat-comportement.md</c>) : fonction des seuls échantillons de trafic et du temps, sans horloge ni
/// <c>System.Random</c>. <c>Step</c> décide (menace, plans de vol) aux temps des échantillons ; <c>Evaluate</c> est une fonction pure du temps
/// d'après les plans en cours. Aucune allocation après le constructeur.
/// </summary>
internal sealed partial class BirdWorld
{
    private const float OrbitRadius = 40f;
    private const float Gravity = 9.81f;
    private const double TimeEpsilon = 1e-6;

    private readonly BirdWorldDefinition _definition;
    private readonly HostBirdDensity _density;
    private readonly int _groupCount;
    private readonly int _unitCount;
    private readonly int _birdCount;
    private readonly BirdConst[] _birds;
    private readonly Plan[] _plans;
    private readonly bool[] _present;
    private readonly UnitInfo[] _units;
    private readonly GroupRun[] _groups;
    private readonly Vector3[] _spotPos;
    private readonly float[] _spotYaw;
    private readonly Vector3[] _siteCenter;
    private readonly float[] _siteRho;
    private readonly int[] _order;
    private readonly float[] _orderDistance;
    private double _lastStep;
    private bool _haveStep;

    public BirdWorld(BirdWorldDefinition definition, HostBirdDensity density)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _definition = definition;
        _density = density;
        _groupCount = definition.Groups.Count;
        _unitCount = _groupCount + definition.Soar.Count;
        int total = 0;
        foreach (BirdGroup group in definition.Groups) total += group.Home.Spots.Count;
        foreach (SoarArea area in definition.Soar) total += Math.Max(0, area.Count);
        _birdCount = total;
        _birds = new BirdConst[total];
        _plans = new Plan[total];
        _present = new bool[total];
        _units = new UnitInfo[_unitCount];
        _groups = new GroupRun[_groupCount];
        _spotPos = new Vector3[total * 2];
        _spotYaw = new float[total * 2];
        _siteCenter = new Vector3[_groupCount * 2];
        _siteRho = new float[_groupCount * 2];
        _order = new int[_unitCount];
        _orderDistance = new float[_unitCount];
        Build();
        Reset(0f);
    }

    /// <summary>Nouvel essai ; la densité d'abri de pluie est fixée ici.</summary>
    public void Reset(float rainPercent)
    {
        _haveStep = false;
        _lastStep = 0;
        ResetState();
        ComputePresence(rainPercent);
    }

    public BirdGroupState State(int group) => _groups[group].State;

    public int FlushCount(int group) => _groups[group].FlushCount;

    public float Habituation(int group) => _groups[group].Habituation;

    private void ResetState()
    {
        for (int g = 0; g < _groupCount; g++) _groups[g] = default;
        for (int b = 0; b < _birdCount; b++) _plans[b] = default;
    }

    private bool UnitActive(int unit) => _density switch
    {
        HostBirdDensity.None => false,
        HostBirdDensity.Few => unit >= _groupCount || (unit & 1) == 0,
        _ => true,
    };

    private void ComputePresence(float rain)
    {
        for (int u = 0; u < _unitCount; u++)
        {
            UnitInfo unit = _units[u];
            bool sheltered = rain > _definition.Species[unit.Species].RainShelterPercent;
            bool active = UnitActive(u);
            int count = unit.Count;
            int visible = count;
            if (u >= _groupCount && _density == HostBirdDensity.Few) visible = (count + 1) / 2;
            if (sheltered) visible = u >= _groupCount ? 0 : Math.Min(count, Math.Max(1, (int)MathF.Ceiling(count * .3f)));
            for (int j = 0; j < count; j++)
            {
                int b = unit.First + j;
                bool keep;
                if (!active) keep = false;
                else if (u >= _groupCount) keep = j < visible;
                else if (sheltered)
                {
                    int rank = 0;
                    ulong mine = _birds[b].ShelterKey;
                    for (int k = 0; k < count; k++)
                    {
                        ulong other = _birds[unit.First + k].ShelterKey;
                        if (other < mine || (other == mine && k < j)) rank++;
                    }
                    keep = rank < visible;
                }
                else keep = true;
                _present[b] = keep;
            }
        }
    }
}
