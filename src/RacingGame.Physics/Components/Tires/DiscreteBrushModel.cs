using System.Runtime.Intrinsics;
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
    // Plat sous l'empreinte : relief (m) et surchauffe (°C) de chaque élément, réécrits à chaque pas avant lecture (ni état ni instantané).
    private readonly double[] _flatRelief = new double[MaxElements], _flatExcess = new double[MaxElements];

    // Working buffers (contract: allocated once). Index = element.
    private readonly double[] _xi = new double[MaxElements], _weight = new double[MaxElements], _load = new double[MaxElements],
        _tau = new double[MaxElements], _d0X = new double[MaxElements], _d0Y = new double[MaxElements],
        _oldX = new double[MaxElements], _oldY = new double[MaxElements];
    // Éléments chargés de la brosse d'une ligne, compactés, et noyaux qui les traitent par blocs de BrushKernels.Lanes voies (résultat identique au bit au calcul scalaire).
    private readonly StepCells _cells = new(MaxElements);
    /// <summary>Noyaux rapides : calcul par blocs de voies fixes et raccourcis d'éléments adhérents, au bit près le calcul de référence (faux = calcul de référence élément par élément, sans raccourci).</summary>
    private readonly bool _vector;

    // Bandes : l'état d'une roue porte _ribStride bandes de MaxElements éléments (la bande b à partir de b × 2 × MaxElements) ; une seule
    // bande (_ribStride = 1) reproduit la disposition d'origine. _bandsEnabled : faux pour un adversaire, qui garde une ligne sans adhérence locale.
    private readonly int _ribStride;
    private readonly bool _bandsEnabled;

    internal DiscreteBrushModel(float[] carcassDeflection, float[] carcassTwist, float[] brushDeflection, int[] slidingMask, int elementCount,
        int ribStride = 1, bool bandsEnabled = false, bool? fastKernels = null)
    {
        _vector = fastKernels ?? Vector256.IsHardwareAccelerated;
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
        bool flat = SampleFlatSpot(wheel, in input, halfLength, n);
        double flatTemperatureGrip = flat ? Math.Max(TireGripMath.TemperatureGrip(input.MeanTemperatureC, input.Tire), 1e-3f) : 1d;
        for (int i = 0; i < n; i++)
        {
            double h = Math.Clamp((xiW - sigma * _xi[i]) * n / 2d + .5d, 0d, 1d);
            // Plat sous l'empreinte : l'écrasement local suit le rayon local (parabole de l'empreinte plus l'écart au déficit moyen), nul où le plat décolle la gomme.
            double parabola = 1d - _xi[i] * _xi[i];
            if (flat) parabola = Math.Max(0d, parabola + _flatRelief[i] / compression);
            _weight[i] = parabola * h;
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
                Interpolate(_oldX, _oldY, n, position, sigma, out _d0X[i], out _d0Y[i]);
            }
        }

        // 5. Carcass equilibrium: classes fixed once from the trial at v_s (sliding: limit g0, adherent: limit 1), then Newton on the base slip v_sb
        // of c e* = sum f_i(v_sb), e* = e + (v_s - v_sb) dt. The elements are projections on their limit ellipse (monotone map), so the
        // Jacobian c dt I + sum J_i is positive definite and the solve is unique. Only the loaded elements are kept (the others add nothing).
        StepCells cells = _cells;
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            if (!(_load[i] > 0d)) continue;
            double mx = muX * _load[i], my = muY * _load[i];
            if (flat && _flatExcess[i] > 0d)
            {
                // Gomme plus mince et plus chaude : l'adhérence locale suit la température du pneu relevée de la surchauffe du plat.
                double grip = TireGripMath.TemperatureGrip((float)(input.MeanTemperatureC + Math.Min(_flatExcess[i], TireFlatSpotState.MaxGripExcessC)), input.Tire) / flatTemperatureGrip;
                mx *= grip;
                my *= grip;
            }
            cells.Tau[count] = _tau[i]; cells.D0X[count] = _d0X[i]; cells.D0Y[count] = _d0Y[i]; cells.Mx[count] = mx; cells.My[count] = my;
            cells.Ratio[count] = mx / my; cells.InvRatio[count] = my / mx; cells.Xh[count] = _xi[i] * halfLength; cells.Index[count] = i;
            count++;
        }
        double vsx = slipVelocity, vsy = -(double)lateralSpeed;
        double slideSpeed = Math.Sqrt(vsx * vsx + vsy * vsy), velocityReference = velocityScale / totalWeight;
        double kappaY = sliding / totalWeight, kappaX = slidingX / totalWeight, expSlide = Math.Exp(-slideSpeed / velocityReference);
        BrushKernels.StepClassify(cells, count, kx, ky, vsx, vsy, kappaY, kappaX, expSlide, _vector);
        for (int k = 0; k < count; k++) cells.Limit[k] = cells.Sliding[k] ? cells.G0[k] : 1d;
        double oldEx = _carcassDeflection[2 * wheel], oldEy = _carcassDeflection[2 * wheel + 1];
        double vsbx = vsx, vsby = vsy, starX = oldEx, starY = oldEy;
        for (int iteration = 0; iteration < NewtonIterations; iteration++)
        {
            NewtonSums sums = BrushKernels.StepNewton(cells, count, kx, ky, vsbx, vsby, _vector);
            starX = oldEx + (vsx - vsbx) * dt;
            starY = oldEy + (vsy - vsby) * dt;
            double residualX = cx * starX - sums.SumX, residualY = cy * starY - sums.SumY;
            double a00 = cx * dt + sums.J00, a11 = cy * dt + sums.J11, determinant = a00 * a11 - sums.J01 * sums.J10;
            vsbx += (a11 * residualX - sums.J01 * residualY) / determinant;
            vsby += (a00 * residualY - sums.J10 * residualX) / determinant;
        }
        starX = oldEx + (vsx - vsbx) * dt;
        starY = oldEy + (vsy - vsby) * dt;

        // 6 and 7. Elements at the final v_sb (class of step 5 kept), sums and aligning moment.
        double forceXSum = 0d, forceYSum = 0d, brushMoment = 0d, slidingLoad = 0d;
        int mask = 0;
        BrushKernels.StepFinal(cells, count, kx, ky, vsbx, vsby, starY, _vector);
        Array.Clear(_brushDeflection, baseIndex, 2 * MaxElements);
        for (int k = 0; k < count; k++)
        {
            int index = cells.Index[k];
            _brushDeflection[baseIndex + 2 * index] = (float)cells.DeltaX[k];
            _brushDeflection[baseIndex + 2 * index + 1] = (float)cells.DeltaY[k];
            forceXSum += cells.Fx[k];
            forceYSum += cells.Fy[k];
            brushMoment += cells.Moment[k];
            if (cells.Sliding[k] && cells.U[k] > 0d)
            {
                mask |= 1 << index;
                slidingLoad += _load[index];
            }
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

    /// <summary>Relief et surchauffe du plat sous l'empreinte, élément par élément (voir <see cref="TireFlatSpotState.SampleElements"/>) ; faux sans plat utile.</summary>
    private bool SampleFlatSpot(int wheel, in TireTangentInput input, double halfLength, int n) =>
        input.FlatSpots is { } flatSpots && flatSpots.SampleElements(wheel, input.FlatSpinFrom, input.FlatSpinTo, input.FlatMeanDeficit,
            (float)(halfLength / input.WheelRadius), _xi, n, _flatRelief, _flatExcess);

    /// <summary>Linear interpolation of the old fields (X and Y share the position) at a fractional element position; zero at the leading edge (cell centre + half a cell).</summary>
    private static void Interpolate(double[] fieldX, double[] fieldY, int n, double position, double sigma, out double x, out double y)
    {
        if (sigma > 0d)
        {
            if (position <= 0d) { x = fieldX[0]; y = fieldY[0]; return; }
            if (position >= n - .5d) { x = 0d; y = 0d; return; }
            if (position >= n - 1d)
            {
                double edge = 1d - (position - (n - 1d)) / .5d;
                x = fieldX[n - 1] * edge; y = fieldY[n - 1] * edge;
                return;
            }
        }
        else
        {
            if (position <= -.5d) { x = 0d; y = 0d; return; }
            if (position <= 0d)
            {
                double edge = (position + .5d) / .5d;
                x = fieldX[0] * edge; y = fieldY[0] * edge;
                return;
            }
            if (position >= n - 1d) { x = fieldX[n - 1]; y = fieldY[n - 1]; return; }
        }
        int index = (int)position;
        double fraction = position - index;
        x = fieldX[index] + (fieldX[index + 1] - fieldX[index]) * fraction;
        y = fieldY[index] + (fieldY[index + 1] - fieldY[index]) * fraction;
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
