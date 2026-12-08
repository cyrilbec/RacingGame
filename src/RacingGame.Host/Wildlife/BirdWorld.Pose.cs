using System.Numerics;
using RacingGame.Frontend.Wildlife;

namespace RacingGame.Host.Wildlife;

internal sealed partial class BirdWorld
{
    private const int ModeRest = 0, ModeBezier = 1, ModeCruise = 2;
    private const float GroundViewMeters = 400f, SoarViewMeters = 1500f;

    /// <summary>Poses au temps donné, groupes les plus proches d'abord ; ne modifie rien. Rend le nombre écrit.</summary>
    public int Evaluate(double timeSeconds, Vector3 viewerMeters, Span<BirdPose> destination)
    {
        if (_density == HostBirdDensity.None || destination.IsEmpty) return 0;
        int ordered = 0;
        for (int u = 0; u < _unitCount; u++)
        {
            if (!UnitActive(u) || _units[u].Count == 0) continue;
            bool soar = u >= _groupCount;
            Vector3 center = soar ? _units[u].Center : _siteCenter[u * 2 + _groups[u].Site];
            float distance = Vector3.Distance(viewerMeters, center);
            if (distance - _units[u].Reach > (soar ? SoarViewMeters : GroundViewMeters)) continue;
            int at = ordered++;
            while (at > 0 && _orderDistance[at - 1] > distance)
            {
                _orderDistance[at] = _orderDistance[at - 1];
                _order[at] = _order[at - 1];
                at--;
            }
            _orderDistance[at] = distance;
            _order[at] = u;
        }
        int n = 0;
        for (int k = 0; k < ordered && n < destination.Length; k++)
        {
            int u = _order[k];
            UnitInfo unit = _units[u];
            bool soar = u >= _groupCount;
            float limit = soar ? SoarViewMeters : GroundViewMeters;
            bool alert = !soar && _groups[u].State == BirdGroupState.Alert;
            for (int j = 0; j < unit.Count && n < destination.Length; j++)
            {
                int b = unit.First + j;
                if (!_present[b]) continue;
                if (WritePose(b, j, timeSeconds, viewerMeters, limit, alert, out BirdPose pose)) destination[n++] = pose;
            }
        }
        return n;
    }

    private bool WritePose(int b, int index, double t, Vector3 viewer, float limit, bool alert, out BirdPose pose)
    {
        ref readonly BirdConst bc = ref _birds[b];
        Vector3 position = Position(b, t, out int mode, out int site);
        pose = default;
        if (Vector3.Distance(position, viewer) > limit) return false;
        if (mode == ModeRest)
        {
            double phase = t + bc.RestPhase;
            double cycles = phase / bc.RestCycle;
            double whole = Math.Floor(cycles);
            float f = (float)(cycles - whole);
            float head = 0f;
            if (!alert && Rand(bc.Group, (int)(whole % 100000), index, UsePeck) < .5f) head = .5f - .5f * MathF.Cos(MathF.Tau * f);
            float yaw = _spotYaw[b * 2 + site] + .4f * MathF.Sin((float)(phase * MathF.Tau / (bc.RestCycle * 2.3)));
            pose = new BirdPose(position, yaw, 0f, 0f, bc.Scale, 0f, 0f, head, bc.Species, 0);
            return true;
        }
        const float h = .05f;
        Vector3 before = Position(b, t - h, out _, out _);
        Vector3 after = Position(b, t + h, out _, out _);
        Vector3 v1 = position - before, v2 = after - position, span = after - before;
        float horizontal = MathF.Sqrt(span.X * span.X + span.Y * span.Y) / (2f * h);
        float yawFlight = _spotYaw[b * 2], pitch = 0f, roll = 0f;
        if (horizontal > .05f)
        {
            yawFlight = MathF.Atan2(span.Y, span.X);
            pitch = Math.Clamp(MathF.Atan2(span.Z / (2f * h), horizontal), -MathF.PI / 4f, MathF.PI / 4f);
            if (v1.X * v1.X + v1.Y * v1.Y > 1e-8f && v2.X * v2.X + v2.Y * v2.Y > 1e-8f)
            {
                float turn = MathF.Atan2(v2.Y, v2.X) - MathF.Atan2(v1.Y, v1.X);
                while (turn > MathF.PI) turn -= MathF.Tau;
                while (turn < -MathF.PI) turn += MathF.Tau;
                float limitRoll = 50f * MathF.PI / 180f;
                roll = Math.Clamp(-MathF.Atan(bc.Vc * (turn / h) / Gravity), -limitRoll, limitRoll);
            }
        }
        double flap = bc.FlapHz * t + bc.FlapOffset;
        float flapPhase = (float)(flap - Math.Floor(flap));
        float amplitude = 1f;
        if (mode == ModeCruise)
        {
            double cycle = (t + bc.CruiseOffset) / 6.0;
            amplitude = (float)(cycle - Math.Floor(cycle)) < bc.Glide ? .05f : 1f;
        }
        pose = new BirdPose(position, yawFlight, pitch, roll, bc.Scale, flapPhase, amplitude, 0f, bc.Species, 1);
        return true;
    }

    /// <summary>Position (pieds au sol, centre du corps en vol) de l'oiseau au temps <paramref name="t"/> d'après son plan.</summary>
    private Vector3 Position(int b, double t, out int mode, out int site)
    {
        ref readonly BirdConst bc = ref _birds[b];
        site = 0;
        if (bc.Soar)
        {
            mode = ModeCruise;
            SoarArea area = _definition.Soar[bc.Group - _groupCount];
            float angle = bc.SoarTheta0 + bc.SoarDirection * (bc.Vc / bc.SoarRadius) * (float)(t % 100000.0);
            float z = area.CenterMeters.Z + _definition.Species[bc.Species].ClimbMeters + bc.SoarAltitude + 3f * MathF.Sin(.5f * (float)(t % 100000.0) + bc.SoarWave);
            return new Vector3(area.CenterMeters.X + bc.SoarRadius * MathF.Cos(angle), area.CenterMeters.Y + bc.SoarRadius * MathF.Sin(angle), z);
        }
        ref readonly Plan plan = ref _plans[b];
        if (!plan.Active)
        {
            mode = ModeRest;
            return _spotPos[b * 2];
        }
        if (t < plan.Start && plan.Start - t < TimeEpsilon) t = plan.Start;
        if (t < plan.Start)
        {
            if (plan.PreMode == 1)
            {
                mode = ModeCruise;
                return Orbit(plan.PreCenter, plan.PreTheta0, bc.Omega, t - plan.PreT0);
            }
            mode = ModeRest;
            site = plan.PreSite;
            return _spotPos[b * 2 + plan.PreSite];
        }
        double u = (t - plan.Start) / plan.Duration;
        if (u < 1.0)
        {
            mode = ModeBezier;
            float x = (float)u;
            float s = plan.Abscissa switch
            {
                AbscissaSmooth => x * x * (3f - 2f * x),
                AbscissaTakeOff => x * x * (2f - x),
                _ => x + x * x - x * x * x,
            };
            float m = 1f - s;
            return m * m * m * plan.P0 + 3f * m * m * s * plan.P1 + 3f * m * s * s * plan.P2 + s * s * s * plan.P3;
        }
        if (plan.EndMode == EndRest)
        {
            mode = ModeRest;
            site = plan.RestSite;
            return _spotPos[b * 2 + plan.RestSite];
        }
        mode = ModeCruise;
        return Orbit(plan.OrbitCenter, plan.OrbitTheta0, bc.Omega, t - (plan.Start + plan.Duration));
    }

    private static Vector3 Orbit(Vector3 center, float theta0, float omega, double elapsed)
    {
        float theta = theta0 + omega * (float)elapsed;
        return new Vector3(center.X + OrbitRadius * MathF.Cos(theta), center.Y + OrbitRadius * MathF.Sin(theta), center.Z);
    }
}
