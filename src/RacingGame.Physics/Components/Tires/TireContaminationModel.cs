using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Per-wheel contamination, tracked by origin to preserve the dominant shed surface.</summary>
internal sealed class TireContaminationModel
{
    private readonly float[,] _amount = new float[4, 4];
    private readonly float[,] _shed = new float[4, 4];

    public void Reset() { Array.Clear(_amount); Array.Clear(_shed); }

    internal void Save(ref StateWriter w) { w.WriteMatrix(_amount); w.WriteMatrix(_shed); }

    internal void Load(ref StateReader r) { r.ReadMatrix(_amount); r.ReadMatrix(_shed); }

    public float Amount(int wheel) => _amount[wheel, 0] + _amount[wheel, 1] + _amount[wheel, 2] + _amount[wheel, 3];

    public void Step(int wheel, float grass, float gravel, float sand, float dirt, float hard,
        float distance, float slideDistance, float slideEnergy, in TireContaminationSpec spec)
    {
        float clean = MathF.Exp(-MathF.Log(10f) * (distance + spec.SlideCleaningGain * slideDistance) * hard / spec.CleanDistanceMeters);
        for (int i = 0; i < 4; i++)
        {
            float before = _amount[wheel, i];
            _amount[wheel, i] = before * clean;
            _shed[wheel, i] += before - _amount[wheel, i];
        }
        float available = MathF.Max(0f, 1f - Amount(wheel));
        float pickup = spec.PickupPerMeter * distance + spec.PickupPerJoule * slideEnergy;
        float totalWeight = grass + gravel * .5f + sand + dirt;
        float gained = MathF.Min(available, pickup * totalWeight);
        if (totalWeight <= 0f) return;
        _amount[wheel, 0] += gained * grass / totalWeight;
        _amount[wheel, 1] += gained * gravel * .5f / totalWeight;
        _amount[wheel, 2] += gained * sand / totalWeight;
        _amount[wheel, 3] += gained * dirt / totalWeight;
    }

    public float TakeShed(int wheel, out SurfaceType origin)
    {
        float sum = 0f, dominant = -1f;
        int index = 0;
        for (int i = 0; i < 4; i++)
        {
            float amount = _shed[wheel, i];
            sum += amount;
            if (amount > dominant) { dominant = amount; index = i; }
        }
        origin = (SurfaceType)((int)SurfaceType.Grass + index);
        float taken = MathF.Min(1f, sum);
        float remaining = sum > 0f ? (sum - taken) / sum : 0f;
        for (int i = 0; i < 4; i++) _shed[wheel, i] *= remaining;
        return taken;
    }
}
