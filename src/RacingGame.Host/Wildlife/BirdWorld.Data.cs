using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Frontend.Wildlife;

namespace RacingGame.Host.Wildlife;

internal sealed partial class BirdWorld
{
    // Usages du hachage (contrat : graine, groupe, numéro d'envol, oiseau, usage).
    private const int UseCalm = 1, UseDelay = 2, UseAngle = 3, UseClimb = 4, UseReturnDelay = 5, UseShelter = 6, UseScale = 7, UseFlap = 8,
        UseRestCycle = 9, UseRestPhase = 10, UseSoarRadius = 11, UseSoarPhase = 12, UseSoarAltitude = 13, UseSoarDirection = 14,
        UseSoarWave = 15, UseCruise = 16, UsePeck = 17;

    private struct UnitInfo
    {
        public int First;
        public int Count;
        public int Species;
        public Vector3 Center;
        public float Reach;
        public bool HasAlternate;
    }

    /// <summary>Constantes d'un oiseau, tirées une fois au constructeur.</summary>
    private struct BirdConst
    {
        public ulong ShelterKey;
        public float Scale, FlapOffset, RestCycle, RestPhase, CruiseOffset;
        public float Vc, Omega, FlapHz, Glide;
        public float SoarRadius, SoarTheta0, SoarDirection, SoarAltitude, SoarWave;
        public byte Species;
        public bool Soar;
        public int Group;
    }

    private const byte AbscissaSmooth = 0, AbscissaTakeOff = 1, AbscissaReturn = 2;
    private const byte EndRest = 0, EndOrbit = 1;

    /// <summary>Plan de vol d'un oiseau : Bézier cubique puis pose ou orbite ; <c>Pre*</c> décrit l'état avant <c>Start</c> (délai).</summary>
    private struct Plan
    {
        public Vector3 P0, P1, P2, P3;
        public double Start;
        public float Duration;
        public byte Abscissa, EndMode, RestSite, PreMode, PreSite;
        public bool Active;
        public Vector3 OrbitCenter;
        public float OrbitTheta0;
        public Vector3 PreCenter;
        public float PreTheta0;
        public double PreT0;
    }

    private struct GroupRun
    {
        public BirdGroupState State;
        public byte Site;
        public int FlushCount;
        public int PlanSeq;
        public float Habituation;
        public double LastPlan;
        public double LastThreat;
        public double ReturnAt;
        public double EndTime;
        public bool Orbiting;
    }

    private static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>SplitMix64 de (graine, groupe, numéro d'envol, oiseau, usage).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Hash(int seed, int group, int number, int bird, int usage)
    {
        ulong h = Mix((ulong)(uint)seed);
        h = Mix(h ^ (ulong)(uint)group);
        h = Mix(h ^ (ulong)(uint)number);
        h = Mix(h ^ (ulong)(uint)bird);
        return Mix(h ^ (ulong)(uint)usage);
    }

    private static float Unit01(ulong h) => (h >> 40) * (1f / (1 << 24));

    private float Rand(int group, int number, int bird, int usage) => Unit01(Hash(_definition.Seed, group, number, bird, usage));

    private void Build()
    {
        int next = 0;
        for (int g = 0; g < _groupCount; g++)
        {
            BirdGroup group = _definition.Groups[g];
            BirdSpecies species = _definition.Species[group.Species];
            int count = group.Home.Spots.Count;
            bool hasAlternate = group.Alternate is not null && group.Alternate.Spots.Count == count;
            _units[g] = new UnitInfo { First = next, Count = count, Species = group.Species, HasAlternate = hasAlternate };
            Vector3 sum0 = Vector3.Zero, sum1 = Vector3.Zero;
            for (int j = 0; j < count; j++)
            {
                int b = next + j;
                BirdSpot home = group.Home.Spots[j];
                BirdSpot other = hasAlternate ? group.Alternate!.Spots[j] : home;
                _spotPos[b * 2] = home.PositionMeters;
                _spotYaw[b * 2] = home.YawRad;
                _spotPos[b * 2 + 1] = other.PositionMeters;
                _spotYaw[b * 2 + 1] = other.YawRad;
                sum0 += home.PositionMeters;
                sum1 += other.PositionMeters;
                FillConst(ref _birds[b], g, 0, j, group.Species, species, soar: false);
            }
            Vector3 c0 = count > 0 ? sum0 / count : Vector3.Zero, c1 = count > 0 ? sum1 / count : Vector3.Zero;
            float rho0 = 0f, rho1 = 0f;
            for (int j = 0; j < count; j++)
            {
                rho0 = MathF.Max(rho0, Horizontal(_spotPos[(next + j) * 2] - c0).Length());
                rho1 = MathF.Max(rho1, Horizontal(_spotPos[(next + j) * 2 + 1] - c1).Length());
            }
            _siteCenter[g * 2] = c0;
            _siteCenter[g * 2 + 1] = c1;
            _siteRho[g * 2] = rho0;
            _siteRho[g * 2 + 1] = rho1;
            _units[g].Center = c0;
            _units[g].Reach = 150f + Horizontal(c1 - c0).Length() + rho0 + rho1;
            next += count;
        }
        for (int s = 0; s < _definition.Soar.Count; s++)
        {
            SoarArea area = _definition.Soar[s];
            BirdSpecies species = _definition.Species[area.Species];
            int count = Math.Max(0, area.Count);
            int u = _groupCount + s;
            _units[u] = new UnitInfo { First = next, Count = count, Species = area.Species, Center = area.CenterMeters, Reach = area.RadiusMeters * 1.3f + 100f };
            for (int j = 0; j < count; j++)
            {
                int b = next + j;
                ref BirdConst bc = ref _birds[b];
                FillConst(ref bc, u, 0, j, area.Species, species, soar: true);
                bc.SoarRadius = area.RadiusMeters * (.6f + .7f * Rand(u, 0, j, UseSoarRadius));
                bc.SoarTheta0 = MathF.Tau * Rand(u, 0, j, UseSoarPhase);
                bc.SoarDirection = Rand(u, 0, j, UseSoarDirection) < .5f ? -1f : 1f;
                bc.SoarAltitude = (Rand(u, 0, j, UseSoarAltitude) * 2f - 1f) * 8f;
                bc.SoarWave = MathF.Tau * Rand(u, 0, j, UseSoarWave);
                _spotPos[b * 2] = _spotPos[b * 2 + 1] = area.CenterMeters;
            }
            next += count;
        }
    }

    private void FillConst(ref BirdConst bc, int group, int number, int j, int speciesIndex, BirdSpecies species, bool soar)
    {
        bc.Group = group;
        bc.Species = (byte)speciesIndex;
        bc.Soar = soar;
        bc.ShelterKey = Hash(_definition.Seed, group, number, j, UseShelter);
        bc.Scale = .95f + .1f * Rand(group, number, j, UseScale);
        bc.FlapOffset = Rand(group, number, j, UseFlap);
        bc.RestCycle = 2f + 3f * Rand(group, number, j, UseRestCycle);
        bc.RestPhase = bc.RestCycle * Rand(group, number, j, UseRestPhase);
        bc.CruiseOffset = 6f * Rand(group, number, j, UseCruise);
        bc.Vc = species.CruiseMps;
        bc.Omega = species.CruiseMps / OrbitRadius;
        bc.FlapHz = species.FlapHz;
        bc.Glide = species.Glide01;
    }

    private static Vector3 Horizontal(Vector3 v) => new(v.X, v.Y, 0f);
}
