using System.Numerics;
using RacingGame.Frontend.Wildlife;
using RacingGame.Session;

namespace RacingGame.Host.Wildlife;

internal sealed partial class BirdWorld
{
    private static readonly Vector3 Up = new(0f, 0f, 1f);

    /// <summary>Un échantillon de trafic (20 Hz de temps simulé), pluie et vent (ISO, m/s) à ce temps.</summary>
    public void Step(in WildlifeTrafficSample sample, float rainPercent, Vector3 windMps)
    {
        _ = rainPercent; // l'abri de pluie est fixé au Reset
        if (_density == HostBirdDensity.None || _groupCount == 0) return;
        double ts = sample.TimeSeconds;
        if (_haveStep && ts < _lastStep - TimeEpsilon) ResetState();
        float dt = _haveStep ? MathF.Max(0f, (float)(ts - _lastStep)) : 0f;
        _haveStep = true;
        _lastStep = ts;
        float decay = MathF.Exp(-dt / 240f);
        ReadOnlySpan<WildlifeCar> cars = sample.Cars;
        int carCount = Math.Min((int)sample.CarCount, cars.Length);
        for (int g = 0; g < _groupCount; g++)
        {
            if (!UnitActive(g) || _units[g].Count == 0) continue;
            ref GroupRun run = ref _groups[g];
            run.Habituation *= decay;
            if (run.State is BirdGroupState.Airborne or BirdGroupState.Landing && !run.Orbiting && ts >= run.EndTime) run.State = BirdGroupState.Calm;
            Threat(g, cars, carCount, out bool flush, out bool alert, out Vector3 carRel, out Vector3 carVel);
            switch (run.State)
            {
                case BirdGroupState.Calm:
                case BirdGroupState.Alert:
                    if (flush)
                    {
                        run.FlushCount++;
                        run.LastThreat = ts;
                        run.Habituation = MathF.Min(1f, run.Habituation + .2f);
                        PlanFlee(g, ts, FleeDirection(carRel, carVel, windMps), fromRest: true);
                        run.ReturnAt = ts + CalmDelay(g);
                    }
                    else run.State = alert ? BirdGroupState.Alert : BirdGroupState.Calm;
                    break;
                default:
                    if (flush)
                    {
                        // Une menace après au moins 1 s sans menace est un nouvel envol ; la même menace qui dure replanifie seulement.
                        bool fresh = ts - run.LastThreat > 1.0;
                        run.LastThreat = ts;
                        if (fresh)
                        {
                            run.FlushCount++;
                            run.Habituation = MathF.Min(1f, run.Habituation + .2f);
                        }
                        if (run.Orbiting || run.State == BirdGroupState.Landing) run.ReturnAt = ts + CalmDelay(g);
                        if (fresh || ts - run.LastPlan >= 1.0) PlanFlee(g, ts, FleeDirection(carRel, carVel, windMps), fromRest: false);
                    }
                    else if (run.State == BirdGroupState.Airborne && run.Orbiting && ts >= run.ReturnAt) PlanReturn(g, ts);
                    break;
            }
        }
    }

    private float CalmDelay(int g)
    {
        BirdSpecies species = _definition.Species[_units[g].Species];
        return species.CalmMinSeconds + Rand(g, _groups[g].FlushCount, 0, UseCalm) * (species.CalmMaxSeconds - species.CalmMinSeconds);
    }

    /// <summary>Menace des voitures sur le site courant du groupe (plan horizontal) ; rend la voiture la plus proche parmi celles qui font fuir.</summary>
    private void Threat(int g, ReadOnlySpan<WildlifeCar> cars, int carCount, out bool flush, out bool alert, out Vector3 carRel, out Vector3 carVel)
    {
        flush = alert = false;
        carRel = carVel = default;
        BirdSpecies species = _definition.Species[_units[g].Species];
        int site = _groups[g].Site;
        Vector3 c = _siteCenter[g * 2 + site];
        float rho = _siteRho[g * 2 + site];
        float k = 1f - .5f * _groups[g].Habituation;
        float best = float.MaxValue;
        for (int i = 0; i < carCount; i++)
        {
            WildlifeCar car = cars[i];
            float rx = c.X - car.PositionMeters.X, ry = c.Y - car.PositionMeters.Y;
            float vx = car.VelocityMps.X, vy = car.VelocityMps.Y;
            float dist = MathF.Sqrt(rx * rx + ry * ry);
            if (dist - rho > 250f) continue;
            float s = MathF.Sqrt(vx * vx + vy * vy);
            float d = MathF.Max(0f, dist - rho);
            bool near = (d < species.NearRadiusMeters * k && s > 1f) || d < 6f;
            bool carFlush = near, carAlert = d < 2f * species.NearRadiusMeters * k;
            if (s > 3f)
            {
                float along = rx * vx + ry * vy;
                if (along > 0f)
                {
                    float tA = MathF.Max(0f, along / s - rho) / s;
                    float qx = rx - vx * along / (s * s), qy = ry - vy * along / (s * s);
                    float dca = MathF.Max(0f, MathF.Sqrt(qx * qx + qy * qy) - rho);
                    if (tA <= species.FlushHorizonSeconds && dca <= species.FlushRadiusMeters * k) carFlush = true;
                    if (tA <= 2f * species.FlushHorizonSeconds && dca <= 2f * species.FlushRadiusMeters * k) carAlert = true;
                }
            }
            if (carAlert) alert = true;
            if (carFlush)
            {
                flush = true;
                if (d < best)
                {
                    best = d;
                    carRel = new Vector3(rx, ry, 0f);
                    carVel = new Vector3(vx, vy, 0f);
                }
            }
        }
    }

    private static Vector3 FleeDirection(Vector3 r, Vector3 v, Vector3 wind)
    {
        float s = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        float rl = MathF.Sqrt(r.X * r.X + r.Y * r.Y);
        Vector3 dir;
        if (s <= 3f) dir = rl > 1e-4f ? new Vector3(r.X / rl, r.Y / rl, 0f) : new Vector3(1f, 0f, 0f);
        else
        {
            Vector3 left = new(-v.Y / s, v.X / s, 0f);
            float side = r.X * left.X + r.Y * left.Y >= 0f ? 1f : -1f;
            dir = Normalize2(.8f * side * left + .2f * new Vector3(v.X / s, v.Y / s, 0f));
        }
        float w = MathF.Sqrt(wind.X * wind.X + wind.Y * wind.Y);
        if (w > .5f) dir = Normalize2(dir - .4f * MathF.Min(w / 8f, 1f) * new Vector3(wind.X / w, wind.Y / w, 0f));
        return dir;
    }

    private static Vector3 Normalize2(Vector3 v)
    {
        float l = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        return l > 1e-6f ? new Vector3(v.X / l, v.Y / l, 0f) : new Vector3(1f, 0f, 0f);
    }

    /// <summary>Envol (depuis le sol) ou nouveau plan en vol : chaque oiseau part de sa position courante.</summary>
    private void PlanFlee(int g, double ts, Vector3 dir, bool fromRest)
    {
        ref GroupRun run = ref _groups[g];
        UnitInfo unit = _units[g];
        BirdSpecies species = _definition.Species[unit.Species];
        run.PlanSeq++;
        int seq = run.PlanSeq;
        bool alternate = unit.HasAlternate;
        byte oldSite = run.Site;
        byte destSite = alternate ? (byte)(1 - oldSite) : oldSite;
        Vector3 center = _siteCenter[g * 2 + oldSite];
        double end = 0;
        for (int j = 0; j < unit.Count; j++)
        {
            int b = unit.First + j;
            if (!_present[b]) continue;
            Vector3 p0 = Position(b, ts, out _, out _);
            float delay = fromRest ? Rand(g, seq, j, UseDelay) * species.StaggerSeconds : 0f;
            float angle = (Rand(g, seq, j, UseAngle) * 2f - 1f) * (25f * MathF.PI / 180f);
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            Vector3 dirB = new(dir.X * cos - dir.Y * sin, dir.X * sin + dir.Y * cos, 0f);
            float climb = species.ClimbMeters * (.8f + .4f * Rand(g, seq, j, UseClimb));
            float vc = species.CruiseMps;
            Plan plan = default;
            plan.Active = true;
            plan.Start = ts + delay;
            plan.PreMode = 0;
            plan.PreSite = oldSite;
            plan.P0 = p0;
            if (alternate)
            {
                Vector3 dest = _spotPos[b * 2 + destSite];
                float len = (dest - p0).Length();
                plan.P1 = p0 + dirB * (.35f * len) + Up * climb;
                plan.P2 = dest + Up * climb;
                plan.P3 = dest;
                plan.Duration = MathF.Max(2.5f, (len + 2f * climb) / vc);
                plan.Abscissa = AbscissaSmooth;
                plan.EndMode = EndRest;
                plan.RestSite = destSite;
            }
            else
            {
                Vector3 orbitCenter = center + Up * climb;
                Vector3 w = orbitCenter + dirB * OrbitRadius;
                float len = (w - p0).Length();
                float duration = MathF.Max(2.5f, 1.6f * len / vc);
                Vector3 tangent = new(-dirB.Y, dirB.X, 0f);
                plan.P1 = p0 + dirB * (.35f * len) + Up * climb;
                plan.P2 = w - tangent * (vc * duration / 3f);
                plan.P3 = w;
                plan.Duration = duration;
                plan.Abscissa = AbscissaTakeOff;
                plan.EndMode = EndOrbit;
                plan.RestSite = oldSite;
                plan.OrbitCenter = orbitCenter;
                plan.OrbitTheta0 = MathF.Atan2(dirB.Y, dirB.X);
            }
            _plans[b] = plan;
            end = Math.Max(end, plan.Start + plan.Duration);
        }
        run.Site = destSite;
        run.LastPlan = ts;
        run.State = BirdGroupState.Airborne;
        run.Orbiting = !alternate;
        run.EndTime = end;
    }

    /// <summary>Retour au sol des groupes sans site alternatif : depuis l'orbite, vers le point de départ.</summary>
    private void PlanReturn(int g, double ts)
    {
        ref GroupRun run = ref _groups[g];
        UnitInfo unit = _units[g];
        BirdSpecies species = _definition.Species[unit.Species];
        run.PlanSeq++;
        int seq = run.PlanSeq;
        double end = 0;
        for (int j = 0; j < unit.Count; j++)
        {
            int b = unit.First + j;
            if (!_present[b]) continue;
            Plan old = _plans[b];
            double start = ts + Rand(g, seq, j, UseReturnDelay) * species.StaggerSeconds;
            Vector3 p0 = Position(b, start, out _, out _);
            Vector3 ahead = Position(b, start + .05, out _, out _) - p0;
            Vector3 vdir = ahead.LengthSquared() > 1e-10f ? Vector3.Normalize(ahead) : new Vector3(1f, 0f, 0f);
            Vector3 dest = _spotPos[b * 2 + run.Site];
            float vc = species.CruiseMps;
            float duration = MathF.Max(3f, 1.2f * (dest - p0).Length() / vc);
            Plan plan = default;
            plan.Active = true;
            plan.Start = start;
            plan.Duration = duration;
            plan.P0 = p0;
            plan.P1 = p0 + vdir * (vc * duration / 3f);
            plan.P2 = dest + Up * 4f;
            plan.P3 = dest;
            plan.Abscissa = AbscissaReturn;
            plan.EndMode = EndRest;
            plan.RestSite = run.Site;
            if (old.Active && old.EndMode == EndOrbit)
            {
                plan.PreMode = 1;
                plan.PreCenter = old.OrbitCenter;
                plan.PreTheta0 = old.OrbitTheta0;
                plan.PreT0 = old.Start + old.Duration;
            }
            else plan.PreSite = run.Site;
            _plans[b] = plan;
            end = Math.Max(end, start + duration);
        }
        run.LastPlan = ts;
        run.State = BirdGroupState.Landing;
        run.Orbiting = false;
        run.EndTime = end;
    }
}
