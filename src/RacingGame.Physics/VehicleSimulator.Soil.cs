using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly float[] _sinkageMeters = new float[4];
    private readonly float[] _soilResistanceNewtons = new float[4];
    private bool _chassisSoilContact;

    private float SoilTexture(int wheel, ReadOnlySpan<TireSurface> patch, Vector3 position, float speed)
    {
        float texture = 0f;
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            texture += weight * SoilTextureAt(in soil, _sinkageMeters[wheel], position, speed);
        }
        return texture;
    }

    internal static float SoilTextureAt(in OffTrackSurfaceSpec soil, float sinkage, Vector3 position, float speed)
    {
        if (soil.LayerDepthMeters <= 0f || soil.RoughnessWavelengthMeters <= 0f) return 0f;
        float phase = (position.X * .8f + position.Y * .6f) * (2f * MathF.PI / soil.RoughnessWavelengthMeters);
        float depth = Math.Clamp(sinkage / soil.LayerDepthMeters, 0f, 1f);
        return soil.Roughness * soil.RoughnessLoadAmplitude * Math.Clamp(speed / 20f, 0f, 1f) * depth * MathF.Sin(phase);
    }

    private Vector2 StepSoil(int wheel, ReadOnlySpan<TireSurface> patch, float load,
        float longitudinalSpeed, float lateralSpeed, float slip, float dt)
    {
        float width = _specs.GetTireModel(wheel < 2).WidthMeters;
        float area = MathF.Max(1e-5f, width * 2f * _specs.ContactPatchHalfLengthMeters);
        float speed = float.Hypot(longitudinalSpeed, lateralSpeed);
        float target = 0f, decay = 0f, looseWeight = 0f;
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            float modulus = soil.CohesiveModulus / width + soil.FrictionalModulus;
            float equilibrium = MathF.Pow(load / area / modulus, 1f / soil.SinkageExponent);
            equilibrium *= (1f + soil.SlipSinkageGain * MathF.Abs(slip)) / (1f + speed / soil.SpeedReliefMps);
            target += weight * MathF.Min(soil.LayerDepthMeters, equilibrium);
            decay += weight / soil.SinkTimeConstantSeconds;
            looseWeight += weight;
        }
        decay += MathF.Max(0f, 1f - looseWeight) / .1f;
        _sinkageMeters[wheel] = float.Lerp(target, _sinkageMeters[wheel], MathF.Exp(-decay * dt));
        float z = _sinkageMeters[wheel];
        float compaction = 0f, bulldozing = 0f;
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            compaction += weight * width * (soil.CohesiveModulus / width + soil.FrictionalModulus) *
                MathF.Pow(z, soil.SinkageExponent + 1f) / (soil.SinkageExponent + 1f);
            // Passive push (Wong: 0.5·K_pγ·ρ·g·b·z²) plus the momentum flux of the soil the tire
            // displaces (ρ·b·z·v²), which dominates at speed and vanishes when crawling.
            bulldozing += weight * soil.SoilDensityKgM3 * width * z *
                (soil.BulldozingCoefficient * Gravity * z + soil.SoilInertiaCoefficient * speed * speed);
        }
        float directionX = longitudinalSpeed / MathF.Max(speed, .5f);
        float directionY = lateralSpeed / MathF.Max(speed, .5f);
        Vector2 resistance = new(-compaction * Math.Clamp(longitudinalSpeed / .5f, -1f, 1f) - bulldozing * directionX,
            -bulldozing * directionY);
        _soilResistanceNewtons[wheel] = resistance.Length();
        return resistance;
    }

    private float ChassisSurfaceFriction(in TrackSurfaceSample sample, float fallback)
    {
        float primary = _surfaceCatalog.Get(sample.Surface).LayerDepthMeters > 0f
            ? _surfaceCatalog.Get(sample.Surface).ChassisFriction : fallback;
        float secondary = _surfaceCatalog.Get(sample.SecondarySurface).LayerDepthMeters > 0f
            ? _surfaceCatalog.Get(sample.SecondarySurface).ChassisFriction : fallback;
        return float.Lerp(primary, secondary, Math.Clamp(sample.SecondarySurfaceWeight, 0f, 1f));
    }
}
