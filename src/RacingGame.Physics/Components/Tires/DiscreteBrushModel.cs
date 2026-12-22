using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Brosse discrétisée avec carcasse (plan 123, contrat-brosse, étapes 1 à 10) : <c>N</c> éléments le long de l'empreinte, advectés par la
/// vitesse de défilement (semi-lagrangien), couplés à la carcasse par six itérations de Newton sur le glissement de la base.
/// Les tableaux sont ceux de <c>PhysicsModelState</c> (même instance). Les tampons de travail sont alloués au constructeur : <see cref="Step"/>
/// n'alloue rien. Un seul appel à la fois par instance. Deuxième vague (chantier « empreinte ») : l'empreinte en largeur (bandes) et
/// l'adhérence locale sont résolues par <c>StepBands</c> (<c>DiscreteBrushModel.Bands.cs</c>) quand le manifeste de l'essieu les demande ;
/// sans elles, ce fichier garde l'ancien calcul, au bit près.
/// </summary>
internal sealed partial class DiscreteBrushModel
{
    public const int MaxElements = 32;
    private const int NewtonIterations = 6;

    private readonly float[] _carcassDeflection, _carcassTwist, _brushDeflection;
    private readonly int[] _slidingMask;

    // Working buffers (contract: allocated once). Index = element.
    private readonly double[] _xi = new double[MaxElements], _weight = new double[MaxElements], _load = new double[MaxElements],
        _tau = new double[MaxElements], _d0X = new double[MaxElements], _d0Y = new double[MaxElements], _g0 = new double[MaxElements],
        _oldX = new double[MaxElements], _oldY = new double[MaxElements];
    private readonly bool[] _sliding = new bool[MaxElements];

    // Bandes : l'état d'une roue porte _ribStride bandes de MaxElements éléments (la bande b à partir de b × 2 × MaxElements) ; une seule
    // bande (_ribStride = 1) reproduit la disposition d'origine. _bandsEnabled : faux pour un adversaire, qui garde une ligne sans adhérence locale.
    private readonly int _ribStride;
    private readonly bool _bandsEnabled;

    internal DiscreteBrushModel(float[] carcassDeflection, float[] carcassTwist, float[] brushDeflection, int[] slidingMask, int elementCount,
        int ribStride = 1, bool bandsEnabled = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ribStride, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ribStride, PhysicsModelContactPatchSpecs.MaxRibs);
        _ribStride = ribStride;
        _bandsEnabled = bandsEnabled;
        ArgumentOutOfRangeException.ThrowIfLessThan(elementCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(elementCount, MaxElements);
        _carcassDeflection = carcassDeflection;
        _carcassTwist = carcassTwist;
        _brushDeflection = brushDeflection;
        _slidingMask = slidingMask;
        ElementCount = elementCount;
        for (int i = 0; i < elementCount; i++) _xi[i] = -1d + (2d * i + 1d) / elementCount;
    }

    internal int ElementCount { get; }

    /// <summary>Vrai si l'essieu est résolu par bandes ou avec adhérence locale (joueur seulement) ; sinon l'ancien calcul d'une ligne.</summary>
    internal bool UsesBands(PhysicsModelAxleSpecs axle) =>
        _bandsEnabled && ((axle.ContactPatch?.Ribs ?? 1) > 1 || axle.LocalFriction is not null);

    /// <summary>Vrai si le facteur de température du pneu est porté par chaque élément (le solveur ne le passe alors plus en global).</summary>
    internal bool UsesLocalFriction(PhysicsModelAxleSpecs axle) => _bandsEnabled && axle.LocalFriction is not null;

    internal TangentResult Step(int wheel, in TireTangentInput input, PhysicsModelAxleSpecs axle)
    {
        if (UsesBands(axle)) return StepBands(wheel, in input, axle);
        int n = ElementCount;
        bool front = wheel < 2;
        ReadOnlySpan<TireSurfaceContact> patch = input.Surfaces;
        float longitudinalSpeed = input.LongitudinalSpeed, lateralSpeed = input.LateralSpeed, slipVelocity = input.SlipVelocity;
        float speed = MathF.Abs(longitudinalSpeed);

        // 1. Friction of the patch (sum over the surfaces of the weighted mu), then pressure grip factors.
        double muX = 0d, muY = 0d, sliding = 0d, slidingX = 0d, velocityScale = 0d, gripMean = 0d, rolling = 0d, totalWeight = 0d, pavedWeight = 0d;
        bool braking = longitudinalSpeed * slipVelocity < 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = patch[i].Profile;
            float gripScale = patch[i].GripScale;
            totalWeight += weight;
            if (patch[i].Paved) pavedWeight += weight;
            muX += weight * profile.LongitudinalGrip * gripScale * input.ThermalGrip;
            muY += weight * profile.LateralGrip * gripScale * input.ThermalGrip;
            double lateralKinetic = profile.LateralSlidingGripFraction > 0f ? profile.LateralSlidingGripFraction : .7f;
            sliding += weight * lateralKinetic;
            slidingX += weight * (braking ? profile.BrakeSlip?.LockedGripFraction ?? lateralKinetic : profile.TractionSlip?.SpinningGripFraction ?? lateralKinetic);
            velocityScale += weight * (profile.SlidingVelocityScaleMps > 0f ? profile.SlidingVelocityScaleMps : 4f);
            gripMean += weight * gripScale * input.ThermalGrip;
            if (patch[i].Paved && speed > .15f) rolling += weight * profile.RollingResistance;
        }
        if (axle.CamberCurvaturePerRad2 is { } curvature)
            muY = TangentDynamics.CamberMu(muY, input.InwardCamber, axle.CamberOptimumRad ?? 0f, curvature);
        if (!(totalWeight > 0d) || !(muX > 1e-9) || !(muY > 1e-9))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }
        double dp = input.PressureRatio;
        muX *= TirePressureLaw.GripFactor(dp, axle.PressureGripLongitudinalLinear, axle.PressureGripLongitudinalQuadratic);
        muY *= TirePressureLaw.GripFactor(dp, axle.PressureGripLateralLinear, axle.PressureGripLateralQuadratic);
        if (!(muX > 1e-9) || !(muY > 1e-9))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }

        // 2. Footprint.
        double fz = input.NormalLoad, wheelRadius = input.WheelRadius, dt = input.Dt;
        double compression = Math.Min(fz / (double)input.TireRateNPerMeter, .5d * wheelRadius);
        double halfLength = TangentDynamics.ContactHalfLength(wheelRadius, compression);
        if (!(halfLength > 1e-6))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }
        double elementLength = 2d * halfLength / n, kx = axle.BrushStiffnessLongitudinalNPerM2 * elementLength, ky = axle.BrushStiffnessLateralNPerM2 * elementLength;
        double cx = TirePressureLaw.CarcassStiffness(axle.CarcassLongitudinalStiffnessNPerM, dp, axle.PressureCarcassLongitudinalFactor);
        double cy = TirePressureLaw.CarcassStiffness(axle.CarcassLateralStiffnessNPerM, dp, axle.PressureCarcassLateralFactor);

        // 3. Load distribution (parabolic, cut by the water lift at the leading edge).
        double sigma = input.DirectionSpeed >= 0f ? 1d : -1d;
        double lift = input.Lift * (pavedWeight / totalWeight), xiW = 1d - 2d * lift, weightSum = 0d;
        for (int i = 0; i < n; i++)
        {
            double h = Math.Clamp((xiW - sigma * _xi[i]) * n / 2d + .5d, 0d, 1d);
            _weight[i] = (1d - _xi[i] * _xi[i]) * h;
            weightSum += _weight[i];
        }
        if (!(weightSum > 0d))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }
        for (int i = 0; i < n; i++) _load[i] = fz * _weight[i] / weightSum;

        // 4. Semi-Lagrangian advection of the brush field.
        double speedAlong = input.TreadSpeed + sigma * TangentDynamics.DefaultVn, shift = speedAlong * dt / halfLength;
        int baseIndex = wheel * _ribStride * MaxElements * 2;
        for (int i = 0; i < n; i++)
        {
            _oldX[i] = _brushDeflection[baseIndex + 2 * i];
            _oldY[i] = _brushDeflection[baseIndex + 2 * i + 1];
        }
        for (int i = 0; i < n; i++)
        {
            double xiDeparture = _xi[i] + shift;
            if (sigma * xiDeparture >= 1d)
            {
                _tau[i] = (sigma - _xi[i]) * halfLength / speedAlong;
                _d0X[i] = 0d;
                _d0Y[i] = 0d;
            }
            else
            {
                double position = (xiDeparture + 1d) * n / 2d - .5d;
                _tau[i] = dt;
                _d0X[i] = Interpolate(_oldX, n, position, sigma);
                _d0Y[i] = Interpolate(_oldY, n, position, sigma);
            }
        }

        // 5. Carcass equilibrium: classes fixed once from the trial at v_s (sliding: limit g0, adherent: limit 1), then Newton on the base slip v_sb
        // of c e* = sum f_i(v_sb), e* = e + (v_s - v_sb) dt. The elements are projections on their limit ellipse (monotone map), so the
        // Jacobian c dt I + sum J_i is positive definite and the solve is unique.
        double vsx = slipVelocity, vsy = -(double)lateralSpeed;
        double slideSpeed = Math.Sqrt(vsx * vsx + vsy * vsy), velocityReference = velocityScale / totalWeight;
        double kappaY = sliding / totalWeight, kappaX = slidingX / totalWeight, expSlide = Math.Exp(-slideSpeed / velocityReference);
        for (int i = 0; i < n; i++)
        {
            _sliding[i] = false;
            _g0[i] = kappaY + (1d - kappaY) * expSlide;
            if (!(_load[i] > 0d)) continue;
            double nx = kx * (_d0X[i] + vsx * _tau[i]) / (muX * _load[i]), ny = ky * (_d0Y[i] + vsy * _tau[i]) / (muY * _load[i]);
            double u2 = nx * nx + ny * ny, u = Math.Sqrt(u2);
            double kappa = u > 0d ? kappaY + (kappaX - kappaY) * nx * nx / u2 : kappaY;
            _g0[i] = kappa + (1d - kappa) * expSlide;
            if (u > _g0[i]) _sliding[i] = true;
        }
        double oldEx = _carcassDeflection[2 * wheel], oldEy = _carcassDeflection[2 * wheel + 1];
        double vsbx = vsx, vsby = vsy, starX = oldEx, starY = oldEy;
        for (int iteration = 0; iteration < NewtonIterations; iteration++)
        {
            double sumX = 0d, sumY = 0d, j00 = 0d, j01 = 0d, j10 = 0d, j11 = 0d;
            for (int i = 0; i < n; i++)
            {
                if (!(_load[i] > 0d)) continue;
                double dx = _d0X[i] + vsbx * _tau[i], dy = _d0Y[i] + vsby * _tau[i];
                double mx = muX * _load[i], my = muY * _load[i], nx = kx * dx / mx, ny = ky * dy / my;
                double u = Math.Sqrt(nx * nx + ny * ny), limit = _sliding[i] ? _g0[i] : 1d, tau = _tau[i];
                if (u > limit)
                {
                    double scale = limit / u, hx = nx / u, hy = ny / u, cross = -scale * hx * hy;
                    sumX += kx * dx * scale;
                    sumY += ky * dy * scale;
                    j00 += tau * kx * scale * (1d - hx * hx);
                    j11 += tau * ky * scale * (1d - hy * hy);
                    j01 += tau * (mx / my) * cross * ky;
                    j10 += tau * (my / mx) * cross * kx;
                }
                else
                {
                    sumX += kx * dx;
                    sumY += ky * dy;
                    j00 += tau * kx;
                    j11 += tau * ky;
                }
            }
            starX = oldEx + (vsx - vsbx) * dt;
            starY = oldEy + (vsy - vsby) * dt;
            double residualX = cx * starX - sumX, residualY = cy * starY - sumY;
            double a00 = cx * dt + j00, a11 = cy * dt + j11, determinant = a00 * a11 - j01 * j10;
            vsbx += (a11 * residualX - j01 * residualY) / determinant;
            vsby += (a00 * residualY - j10 * residualX) / determinant;
        }
        starX = oldEx + (vsx - vsbx) * dt;
        starY = oldEy + (vsy - vsby) * dt;

        // 6 and 7. Elements at the final v_sb (class of step 5 kept), sums and aligning moment.
        double forceXSum = 0d, forceYSum = 0d, brushMoment = 0d, slidingLoad = 0d;
        int mask = 0;
        for (int i = 0; i < n; i++)
        {
            double deltaX = 0d, deltaY = 0d;
            if (_load[i] > 0d)
            {
                double dx = _d0X[i] + vsbx * _tau[i], dy = _d0Y[i] + vsby * _tau[i];
                double nx = kx * dx / (muX * _load[i]), ny = ky * dy / (muY * _load[i]);
                double u = Math.Sqrt(nx * nx + ny * ny);
                if (u > 0d)
                {
                    double scale = Math.Min(1d, (_sliding[i] ? _g0[i] : 1d) / u);
                    deltaX = dx * scale;
                    deltaY = dy * scale;
                    if (_sliding[i])
                    {
                        mask |= 1 << i;
                        slidingLoad += _load[i];
                    }
                }
            }
            _brushDeflection[baseIndex + 2 * i] = (float)deltaX;
            _brushDeflection[baseIndex + 2 * i + 1] = (float)deltaY;
            double fx = kx * deltaX, fy = ky * deltaY;
            forceXSum += fx;
            forceYSum += fy;
            brushMoment += _xi[i] * halfLength * fy - (starY + deltaY) * fx;
        }
        for (int i = n; i < MaxElements; i++)
        {
            _brushDeflection[baseIndex + 2 * i] = 0f;
            _brushDeflection[baseIndex + 2 * i + 1] = 0f;
        }
        _slidingMask[wheel * _ribStride] = mask;
        _carcassDeflection[2 * wheel] = (float)(forceXSum / cx);
        _carcassDeflection[2 * wheel + 1] = (float)(forceYSum / cy);

        // 8. After the brush: camber thrust, grip clamp. The rolling resistance is not a force here: the solver applies it as a moment on the wheel\n        //    (Crr·Fz·r against the rotation), and the brush then transmits it to the ground as a longitudinal force.
        double fxOut = forceXSum, fyOut = forceYSum;
        if (axle.CamberThrustPerRad is { } thrust)
            fyOut += TangentDynamics.CamberThrust(thrust, input.InwardCamber, fz, (wheel & 1) == 0) * gripMean;
        double camberMoment = axle.CamberAligningMomentArmMeters is { } arm
            ? TangentDynamics.CamberAligningMoment(arm, input.InwardCamber, fz, (wheel & 1) == 0, slidingLoad / fz) * gripMean : 0d;
        float forceX = (float)fxOut, forceY = (float)fyOut, limitX = (float)(muX * fz), limitY = (float)(muY * fz);
        TireGripMath.ClampGrip(ref forceX, ref forceY, limitX, limitY);

        // 9. Torsion at standstill (carcass torsion).
        double slipStiffnessY = TangentDynamics.SlipStiffness(axle.BrushStiffnessLateralNPerM2, halfLength);
        float twistMoment = 0f;
        if (front && input.HasSteering)
        {
            double psi = _carcassTwist[wheel];
            twistMoment = (float)TangentDynamics.TorsionStep(ref psi, -input.TwistDelta / dt, Math.Abs((double)input.TreadSpeed),
                TangentDynamics.RelaxationLength(slipStiffnessY, cy), axle.CarcassTorsionalStiffnessNmPerRad, 0d, fz,
                Math.Min(muX, muY), halfLength, TangentDynamics.DefaultVn, dt);
            _carcassTwist[wheel] = (float)psi;
        }
        else _carcassTwist[wheel] = 0f;

        // 10. Output.
        float trail = MathF.Abs(forceY) >= 1f ? (float)(-brushMoment / forceY) : 0f;
        return new TangentResult(forceX, forceY, (float)(brushMoment + camberMoment) + twistMoment, twistMoment, trail, (float)(slidingLoad / fz),
            limitX, limitY, (float)cx, (float)cy, (float)rolling);
    }

    /// <summary>Linear interpolation of the old field at a fractional element position; zero at the leading edge (cell centre + half a cell).</summary>
    private static double Interpolate(double[] field, int n, double position, double sigma)
    {
        if (sigma > 0d)
        {
            if (position <= 0d) return field[0];
            if (position >= n - .5d) return 0d;
            if (position >= n - 1d) return field[n - 1] * (1d - (position - (n - 1d)) / .5d);
        }
        else
        {
            if (position <= -.5d) return 0d;
            if (position <= 0d) return field[0] * ((position + .5d) / .5d);
            if (position >= n - 1d) return field[n - 1];
        }
        int index = (int)position;
        double fraction = position - index;
        return field[index] + (field[index + 1] - field[index]) * fraction;
    }

    internal void ReleaseCarcass(int wheel, float dt)
    {
        for (int axis = 0; axis < 2; axis++)
            _carcassDeflection[2 * wheel + axis] =
                (float)TangentDynamics.ReleaseDeflection(_carcassDeflection[2 * wheel + axis], TangentDynamics.UnloadedTau, dt);
        _carcassTwist[wheel] = (float)TangentDynamics.ReleaseDeflection(_carcassTwist[wheel], TangentDynamics.UnloadedTau, dt);
        int baseIndex = wheel * _ribStride * MaxElements * 2;
        for (int i = 0; i < _ribStride * 2 * MaxElements; i++)
            _brushDeflection[baseIndex + i] = (float)TangentDynamics.ReleaseDeflection(_brushDeflection[baseIndex + i], TangentDynamics.UnloadedTau, dt);
        for (int band = 0; band < _ribStride; band++) _slidingMask[wheel * _ribStride + band] = 0;
    }
}
