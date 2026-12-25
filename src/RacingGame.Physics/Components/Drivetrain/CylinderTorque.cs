using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>
/// Couple du vilebrequin cylindre par cylindre. Le modèle moyen donne le couple indiqué du cycle ; chaque allumage le fige pour son
/// cylindre, avec sa dispersion, et la détente le rend selon l'angle. S'y ajoute la compression des gaz, de travail nul sur un cycle.
/// La moyenne d'un pas vient du travail cumulé entre deux angles : elle est exacte quel que soit le pas.
/// </summary>
internal sealed partial class CylinderTorque
{
    private const int CycleDeg = 720;
    /// <summary>Angle entre l'allumage, origine du cycle d'un cylindre, et le point mort haut de combustion.</summary>
    private const int SparkAdvanceDeg = 30;
    private const int ExhaustOpeningDeg = SparkAdvanceDeg + 130;
    private const float Polytropic = 1.32f, CrankToRod = 0.29f, ClosedThrottlePressure = 0.3f;
    private const float RadPerDeg = MathF.PI / 180f, MinimumStepDeg = 0.5f;
    private const uint Seed = 0x9E3779B9u;

    private readonly EngineCylindersSpecs _specs;
    private readonly float _cylinderVolumeM3;
    private readonly float[] _offsetDeg, _spread, _firedNm, _strength;
    /// <summary>Travail cumulé depuis l'allumage : combustion (1 par cycle) et compression (N·m par pascal d'admission et par m³).</summary>
    private readonly float[] _combustionWork = new float[CycleDeg + 1], _compressionWork = new float[CycleDeg + 1];
    private float _crankDeg;
    private uint _random = Seed;

    public CylinderTorque(EngineCylindersSpecs specs, float displacementLiters)
    {
        _specs = specs;
        int count = specs.Count;
        _cylinderVolumeM3 = displacementLiters * 1e-3f / count;
        (_offsetDeg, _spread, _firedNm, _strength) = (new float[count], new float[count], new float[count], new float[count]);
        (_burnLagDeg, _drift, _wasBurning) = (new float[count], new float[count], new float[count]);
        float mean = 0f;
        for (int c = 0; c < count; c++)
        {
            _offsetDeg[c] = specs.FiringAnglesDeg is { } angles ? angles[c] : (float)CycleDeg * c / count;
            _spread[c] = MathF.Sin(2.399963f * (c + 1));
            mean += _spread[c] / count;
        }
        // Dispersion fixe d'un cylindre à l'autre, de moyenne nulle : elle ne change pas le couple du moteur.
        for (int c = 0; c < count; c++) _spread[c] = (_spread[c] - mean) * specs.CylinderSpreadFraction;
        BuildWork(specs.CompressionRatio);
        Reset();
    }

    /// <summary>Angle du vilebrequin dans le cycle (degrés, 0 à 720), 0 à l'allumage du premier cylindre.</summary>
    public float CrankDeg => _crankDeg;

    /// <summary>Force du dernier allumage de chaque cylindre, dans l'ordre d'allumage : 1 = couple moyen demandé, 0 = coupé.</summary>
    public ReadOnlySpan<float> Strength => _strength;

    public void Reset()
    {
        (_crankDeg, _random) = (0f, Seed);
        Array.Clear(_firedNm);
        Array.Clear(_strength);
        ResetIrregularity();
    }

    /// <summary>
    /// Avance le vilebrequin d'un pas et renvoie le couple moyen des gaz sur ce pas (N·m). <paramref name="indicatedNm"/> est le couple
    /// indiqué moyen demandé, <paramref name="burning"/> sa part après coupure ; <paramref name="turning"/> éteint la compression à l'arrêt.
    /// </summary>
    public float Step(float indicatedNm, float burning, float load, float boostAbsoluteBar, float rpm, float turning, float dt)
    {
        float advance = MathF.Min(rpm * 6f * dt, CycleDeg), window = MathF.Max(advance, MinimumStepDeg);
        float cycleWork = 4f * MathF.PI / _firedNm.Length, combustion = 0f, compression = 0f;
        if (_specs.Irregularity is not null) FollowFilm(load, dt);
        for (int c = 0; c < _firedNm.Length; c++)
        {
            float from = Wrap(_crankDeg - _offsetDeg[c]), to = from + window;
            compression += Work(_compressionWork, to) - Work(_compressionWork, from);
            if (from + advance < CycleDeg)
            {
                combustion += _firedNm[c] * (Burnt(c, to) - Burnt(c, from));
                continue;
            }
            combustion += _firedNm[c] * (1f - Burnt(c, from));
            _strength[c] = burning * MathF.Max(0f, 1f + _spread[c] + CycleNoise() * float.Lerp(_specs.IdleVariabilityFraction, _specs.FullLoadVariabilityFraction, load));
            if (_specs.Irregularity is { } defects) Spoil(c, defects, burning, load, rpm);
            _firedNm[c] = indicatedNm * _strength[c];
            combustion += _firedNm[c] * Burnt(c, to - CycleDeg);
        }
        _crankDeg = Wrap(_crankDeg + advance);
        float intakePascals = 1e5f * boostAbsoluteBar * float.Lerp(ClosedThrottlePressure, 1f, load);
        return (combustion * cycleWork + compression * intakePascals * _cylinderVolumeM3 * turning) / (window * RadPerDeg);
    }

    internal void Save(ref StateWriter w)
    {
        w.Write(_crankDeg); w.Write((int)_random);
        w.WriteArray(_firedNm); w.WriteArray(_strength);
        if (_specs.Irregularity is null) return;
        w.WriteArray(_burnLagDeg); w.WriteArray(_drift); w.WriteArray(_wasBurning); w.Write(_film); w.Write((int)_chance);
    }

    internal void Load(ref StateReader r)
    {
        _crankDeg = r.ReadSingle(); _random = (uint)r.ReadInt32();
        r.ReadArray(_firedNm); r.ReadArray(_strength);
        if (_specs.Irregularity is null) return;
        r.ReadArray(_burnLagDeg); r.ReadArray(_drift); r.ReadArray(_wasBurning); (_film, _chance) = (r.ReadSingle(), (uint)r.ReadInt32());
    }

    /// <summary>Bruit centré, d'écart type 1 : somme de deux tirages uniformes d'un générateur déterministe, sauvé avec l'état.</summary>
    private float CycleNoise() => (Uniform() + Uniform() - 1f) * 2.4494897f;

    private float Uniform()
    {
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        return (_random >> 8) * (1f / (1 << 24));
    }

    /// <summary>Intègre un cycle fermé idéal : compression et détente polytropiques, dégagement de chaleur en S sur 60°.</summary>
    private void BuildWork(float compressionRatio)
    {
        double clearance = 1d / (compressionRatio - 1d), heatPressure = 0d, combustion = 0d, compression = 0d;
        for (int deg = 0; deg < CycleDeg; deg++)
        {
            double v0 = Volume(deg, clearance), v1 = Volume(deg + 1, clearance), dv = v1 - v0, v = .5d * (v0 + v1);
            if (deg < ExhaustOpeningDeg)
            {
                double before = heatPressure;
                heatPressure = heatPressure * Math.Pow(v0 / v1, Polytropic) + (Burnt(deg + 1) - Burnt(deg)) / v;
                combustion += .5d * (before + heatPressure) * dv;
            }
            _combustionWork[deg + 1] = (float)combustion;
            // Soupapes fermées du point mort bas au point mort bas : la détente rend le travail de la compression.
            if (deg is < SparkAdvanceDeg + 180 or >= CycleDeg + SparkAdvanceDeg - 180)
                compression += Math.Pow((1d + clearance) / v, Polytropic) * dv;
            _compressionWork[deg + 1] = (float)compression;
        }
        float total = _combustionWork[CycleDeg], drift = _compressionWork[CycleDeg];
        for (int deg = 0; deg <= CycleDeg; deg++)
        {
            _combustionWork[deg] /= total;
            _compressionWork[deg] -= drift * deg / CycleDeg;
        }
    }

    private static double Burnt(int deg)
    {
        double x = Math.Clamp((deg - 10d) / 60d, 0d, 1d);
        return 1d - Math.Exp(-5d * x * x * x);
    }

    /// <summary>Volume du cylindre rapporté à sa cylindrée, à l'angle compté depuis l'allumage.</summary>
    private static double Volume(int deg, double clearance)
    {
        (double sin, double cos) = Math.SinCos((deg - SparkAdvanceDeg) * Math.PI / 180d);
        return clearance + .5d * (1d - cos + (1d - Math.Sqrt(1d - CrankToRod * CrankToRod * sin * sin)) / CrankToRod);
    }

    /// <summary>Travail cumulé à un angle de 0 à deux cycles.</summary>
    private static float Work(float[] table, float deg)
    {
        float turns = 0f;
        if (deg >= CycleDeg) (deg, turns) = (deg - CycleDeg, table[CycleDeg]);
        int i = Math.Clamp((int)deg, 0, CycleDeg - 1);
        return turns + float.Lerp(table[i], table[i + 1], deg - i);
    }

    private static float Wrap(float deg)
    {
        deg %= CycleDeg;
        return deg < 0f ? deg + CycleDeg : deg;
    }
}
