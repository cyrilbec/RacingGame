using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Empreinte en largeur et adhérence locale (deuxième vague, chantier « empreinte »). Les <c>b</c> bandes (impair, 1 à 7) sont côte à côte sur la
/// largeur du pneu, chacune une ligne de <see cref="ElementCount"/> éléments comme l'ancien calcul. Ce qui varie d'une bande à l'autre :
/// la charge (carrossage par rapport au sol, profil de pression), la demi-longueur de contact (écrasement propre à la bande), le
/// glissement de pivotement (lacet de l'empreinte et rotation propre due au carrossage : <c>v_sx</c> varie avec <c>y</c>, <c>v_sy</c> avec <c>x</c>),
/// la sensibilité à la charge, et, avec <c>localFriction</c>, la température de contact de chaque élément. La carcasse reste commune :
/// Newton 2×2 sur le glissement de sa base, sommes sur tous les éléments de toutes les bandes. Le frottement, ses exponentielles et la
/// classe (adhérent, glissant) de chaque élément sont évalués une seule fois par pas, jamais dans la boucle de Newton, qui ne lit que des
/// tableaux compacts d'éléments actifs. Mêmes conventions que <see cref="Step"/> (ISO 8855, +X avant, +Y gauche).
/// </summary>
internal sealed partial class DiscreteBrushModel
{
    private const int MaxBands = PhysicsModelContactPatchSpecs.MaxRibs;
    private const int MaxCells = MaxBands * MaxElements;
    private const double Ln10 = 2.302585092994046;
    /// <summary>Effusivité du bitume (J/(m²·K·√s)) : valeur de <c>TireEmissionModel</c> pour le revêtement sec.</summary>
    private const double RoadEffusivity = 1300d;
    /// <summary>Durée de contact maximale d'un élément pour la diffusion (s) : même borne que <c>TireEmissionModel.DefaultMaxContactSeconds</c>.</summary>
    private const double MaxContactSeconds = .2d;
    /// <summary>
    /// Marge des raccourcis d'un élément adhérent : un élément dont la norme au carré est sous <c>(limite · marge)²</c> a sa norme sous sa limite (la racine carrée arrondie
    /// est monotone), sans calculer la racine carrée ni, pour la classe, l'exponentielle. Le résultat est celui du calcul complet, au bit près ; la marge couvre les arrondis
    /// de la norme et de la limite, et seuls les éléments à moins de 2·10⁻⁹ de leur limite passent par le calcul complet.
    /// </summary>
    private const double AdherentMargin = 1d - 1e-9;

    // Tampons de travail par bande (indice = bande) puis par élément actif compact (indice = rang), réécrits à chaque pas : ni état ni instantané.
    private readonly double[] _bandY = new double[MaxBands], _bandHalf = new double[MaxBands], _bandShare = new double[MaxBands],
        _bandSens = new double[MaxBands], _bandPower = new double[MaxBands];
    private readonly double[] _aKx = new double[MaxCells], _aKy = new double[MaxCells], _aKxm = new double[MaxCells], _aKym = new double[MaxCells],
        _aTau = new double[MaxCells], _aCx = new double[MaxCells], _aCy = new double[MaxCells], _aLimit = new double[MaxCells], _aLimitSq = new double[MaxCells],
        _aRatio = new double[MaxCells], _aInvRatio = new double[MaxCells], _aLoad = new double[MaxCells], _aMx = new double[MaxCells],
        _aMy = new double[MaxCells], _aPvx = new double[MaxCells], _aPvy = new double[MaxCells];
    private readonly int[] _aBand = new int[MaxCells], _aIndex = new int[MaxCells];
    private readonly bool[] _aSliding = new bool[MaxCells];
    // Adhérence par surface puis par bande (hauteur de sol par bande) : réécrits à chaque pas avant lecture ; sans appui par bande, chaque bande reçoit les valeurs communes.
    private const int MaxSurfaces = 8;
    private readonly double[] _surfaceMuX = new double[MaxSurfaces], _surfaceMuY = new double[MaxSurfaces], _surfaceKineticY = new double[MaxSurfaces],
        _surfaceKineticX = new double[MaxSurfaces], _surfaceVelocity = new double[MaxSurfaces];
    private readonly double[] _bandMuX = new double[MaxBands], _bandMuY = new double[MaxBands], _bandKineticY = new double[MaxBands],
        _bandKineticX = new double[MaxBands], _bandVelocity = new double[MaxBands];

    private TangentResult StepBands(int wheel, in TireTangentInput input, PhysicsModelAxleSpecs axle)
    {
        int n = ElementCount;
        bool left = (wheel & 1) == 0, front = wheel < 2;
        PhysicsModelContactPatchSpecs? patchSpecs = axle.ContactPatch;
        PhysicsModelLocalFrictionSpecs? local = axle.LocalFriction;
        int bands = Math.Min(patchSpecs?.Ribs ?? 1, _ribStride);
        ReadOnlySpan<TireSurfaceContact> patch = input.Surfaces;
        float longitudinalSpeed = input.LongitudinalSpeed, slipVelocity = input.SlipVelocity;
        float speed = MathF.Abs(longitudinalSpeed);
        // Hauteur de sol par bande : part de l'appui et surfaces de chaque bande fournies par le solveur (une part par bande, une ligne de surfaces par bande).
        bool ground = input.BandGround.Length == bands && patch.Length <= MaxSurfaces && input.BandSurfaces.Length == bands * patch.Length;

        // 1. Frottement de l'empreinte (somme pondérée des surfaces), comme l'ancien calcul ; le facteur de température global n'y est
        // que s'il n'y a pas d'adhérence locale (le solveur ne passe alors que l'usure).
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
            if (ground)
            {
                _surfaceMuX[i] = profile.LongitudinalGrip * gripScale * input.ThermalGrip;
                _surfaceMuY[i] = profile.LateralGrip * gripScale * input.ThermalGrip;
                _surfaceKineticY[i] = lateralKinetic;
                _surfaceKineticX[i] = braking ? profile.BrakeSlip?.LockedGripFraction ?? lateralKinetic : profile.TractionSlip?.SpinningGripFraction ?? lateralKinetic;
                _surfaceVelocity[i] = profile.SlidingVelocityScaleMps > 0f ? profile.SlidingVelocityScaleMps : 4f;
            }
        }
        double dp = input.PressureRatio;
        double pressureX = TirePressureLaw.GripFactor(dp, axle.PressureGripLongitudinalLinear, axle.PressureGripLongitudinalQuadratic);
        double pressureY = TirePressureLaw.GripFactor(dp, axle.PressureGripLateralLinear, axle.PressureGripLateralQuadratic);
        muX *= pressureX;
        muY *= pressureY;
        double camberFactor = 1d;

        // 2. Empreinte : écrasement et demi-longueur du centre, puis de chaque bande. Sous le pneu penché, la bande du côté intérieur s'écrase de
        // plus (profondeur = écrasement + distance à l'intérieur × (carrossage - carrossage optimal)) : sa charge (proportionnelle) et sa demi-longueur
        // (racine de l'écrasement) en découlent, sans paramètre. Le profil de pression (centre ou épaules) la multiplie ensuite.
        double fz = input.NormalLoad, wheelRadius = input.WheelRadius, dt = input.Dt;
        double compression = Math.Min(fz / (double)input.TireRateNPerMeter, .5d * wheelRadius);
        double halfLength = TangentDynamics.ContactHalfLength(wheelRadius, compression);
        double width = input.WidthMeters > 0f ? input.WidthMeters : .3d, bandWidth = width / bands;
        double camberOffset = input.InwardCamber - (axle.CamberOptimumRad ?? 0f);
        double crownGain = (patchSpecs?.PressureCrownPerDp ?? 0f) * dp, sensitivity = patchSpecs?.BandLoadSensitivity ?? 0d, shareSum = 0d;
        for (int b = 0; b < bands; b++)
        {
            double y = bandWidth * ((bands - 1) * .5d - b), eta = 2d * y / width, inward = left ? -y : y;
            // Hauteur de sol par bande : l'écrasement de la bande est celui du sol sous elle (part de l'appui x b x écrasement moyen), nul si elle ne touche pas.
            double depth = ground ? (input.BandGround[b] > 0f ? Math.Min(compression * input.BandGround[b] * bands + inward * camberOffset, .5d * wheelRadius) : 0d)
                : Math.Min(compression + inward * camberOffset, .5d * wheelRadius);
            double crown = 1d + crownGain * (1d - 3d * eta * eta) * .5d;
            double share = depth > 0d && crown > 0d ? depth / compression * crown : 0d;
            _bandY[b] = y;
            _bandShare[b] = share;
            _bandHalf[b] = depth > 0d ? TangentDynamics.ContactHalfLength(wheelRadius, depth) : 0d;
            shareSum += share;
        }
        // Perte d'adhérence au carrossage : la part qui sort des bandes (charge inégale × sensibilité à la charge par bande, ½ n (1 - n) Var(y)/δ²
        // par rad² au voisinage de l'optimum) est retirée de la courbure empirique, pour ne pas la compter deux fois.
        if (axle.CamberCurvaturePerRad2 is { } curvature && compression > 0d)
        {
            double emergent = bands > 1 ? sensitivity * (1d - sensitivity) * .5d * bandWidth * bandWidth * (bands * bands - 1) / (12d * compression * compression) : 0d;
            double muYBefore = muY;
            muY = TangentDynamics.CamberMu(muY, input.InwardCamber, axle.CamberOptimumRad ?? 0f, Math.Max(0d, curvature - emergent));
            if (muYBefore > 1e-12) camberFactor = muY / muYBefore;
        }
        if (!(totalWeight > 0d) || !(muX > 1e-9) || !(muY > 1e-9) || !(halfLength > 1e-6) || !(shareSum > 0d))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }
        double cx = TirePressureLaw.CarcassStiffness(axle.CarcassLongitudinalStiffnessNPerM, dp, axle.PressureCarcassLongitudinalFactor);
        double cy = TirePressureLaw.CarcassStiffness(axle.CarcassLateralStiffnessNPerM, dp, axle.PressureCarcassLateralFactor);
        for (int b = 0; b < bands; b++)
        {
            _bandShare[b] /= shareSum;
            double relative = _bandShare[b] * bands;
            _bandSens[b] = relative > 0d && sensitivity > 0d ? Math.Min(2d, Math.Pow(relative, -sensitivity)) : 1d;
        }

        // 3. Répartition de la charge sur la longueur (parabole, coupée par la lame d'eau au bord d'attaque), commune aux bandes.
        double sigma = input.DirectionSpeed >= 0f ? 1d : -1d;
        double lift = input.Lift * (pavedWeight / totalWeight), xiW = 1d - 2d * lift, weightSum = 0d;
        bool flat = SampleFlatSpot(wheel, in input, halfLength, n);
        for (int i = 0; i < n; i++)
        {
            double h = Math.Clamp((xiW - sigma * _xi[i]) * n / 2d + .5d, 0d, 1d);
            // Plat sous l'empreinte : l'écrasement local suit le rayon local (parabole plus écart au déficit moyen), nul où le plat décolle la gomme.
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

        // 4 et 5. Par bande : advection, glissement de pivotement local, température de contact, limite locale et classe de chaque élément.
        double speedAlong = input.TreadSpeed + sigma * TangentDynamics.DefaultVn, absSpeedAlong = Math.Abs(speedAlong);
        double vsx = slipVelocity, vsy = -(double)input.LateralSpeed;
        double velocityReference = velocityScale / totalWeight, kappaY = sliding / totalWeight, kappaX = slidingX / totalWeight;
        // Adhérence de chaque bande : celle de l'empreinte, ou, avec la hauteur de sol par bande, la moyenne des surfaces sous la bande (vibreur, asphalte, herbe),
        // avec les mêmes facteurs de pression et de carrossage que l'empreinte entière.
        for (int b = 0; b < bands; b++)
        {
            _bandMuX[b] = muX; _bandMuY[b] = muY; _bandKineticY[b] = kappaY; _bandKineticX[b] = kappaX; _bandVelocity[b] = velocityReference;
            if (!ground) continue;
            double sx = 0d, sy = 0d, sk = 0d, skx = 0d, sv = 0d, sw = 0d;
            for (int i = 0; i < patch.Length; i++)
            {
                double w = input.BandSurfaces[b * patch.Length + i];
                if (!(w > 0d) || !(patch[i].Weight > 0f)) continue;
                sx += w * _surfaceMuX[i]; sy += w * _surfaceMuY[i]; sk += w * _surfaceKineticY[i]; skx += w * _surfaceKineticX[i]; sv += w * _surfaceVelocity[i];
                sw += w;
            }
            if (sw > 0d)
            {
                _bandMuX[b] = sx / sw * pressureX; _bandMuY[b] = sy / sw * pressureY * camberFactor;
                _bandKineticY[b] = sk / sw; _bandKineticX[b] = skx / sw; _bandVelocity[b] = sv / sw;
            }
            else { _bandMuX[b] = 0d; _bandMuY[b] = 0d; }
        }
        // Rotation de l'empreinte autour de sa normale : lacet de la caisse + rotation propre du pneu penché (Ω sin γ, + à gauche pour un carrossage rentrant), chacun à son échelle.
        double spin = (patchSpecs?.SpinSlipScale ?? 1d) * input.PatchYawRate
            + (patchSpecs?.CamberSpinScale ?? 1d) * (left ? 1d : -1d) * input.TreadSpeed / wheelRadius * Math.Sin(input.InwardCamber);
        double flashGain = 0d, wlfC1 = 1d, wlfC2 = 1d, referenceSpeed = 1d, maxShift = 0d, maxFlash = 0d, meanTemperatureGrip = 1d;
        if (local is not null)
        {
            double beta = TireEmissionModel.DefaultRubberEffusivity / (TireEmissionModel.DefaultRubberEffusivity + RoadEffusivity);
            flashGain = local.FlashScale * 2d * beta / (TireEmissionModel.DefaultRubberEffusivity * Math.Sqrt(Math.PI));
            wlfC1 = local.WlfC1;
            wlfC2 = local.WlfC2Kelvin;
            referenceSpeed = local.ReferenceSlipSpeedMps;
            maxShift = local.MaxShiftKelvin;
            maxFlash = local.MaxFlashKelvin;
            meanTemperatureGrip = 0d;
        }
        // Fenêtre de température : tant que la température de l'élément, décalée au plus de ce que le glissement permet, reste dans la fenêtre optimale du pneu,
        // le facteur vaut 1 sans calculer ni logarithme ni décalage. Le décalage WLF est dans [0, maxShift] et croît avec la vitesse de glissement, la chaleur
        // éclair ne fait que monter la température et la conversion en float est monotone.
        bool windowSafe = _vector && local is not null && wlfC2 >= 0d && wlfC1 > 0d && maxShift >= 0d && flashGain >= 0d && maxFlash >= 0d;
        float optimalMin = input.Tire.OptimalMinC, optimalMax = input.Tire.OptimalMaxC;
        int count = 0;
        int bandStateBase = wheel * _ribStride * MaxElements * 2;
        for (int b = 0; b < bands; b++)
        {
            double a = _bandHalf[b], share = _bandShare[b], y = _bandY[b];
            if (!(a > 1e-6) || !(share > 0d)) continue;
            double bandMuX = _bandMuX[b], bandMuY = _bandMuY[b], bandKineticY = _bandKineticY[b], bandKineticX = _bandKineticX[b], bandVelocity = _bandVelocity[b];
            if (!(bandMuX > 1e-9) || !(bandMuY > 1e-9)) continue;
            // Classe : sous kappa · marge, la limite locale (kappa + (1 - kappa) e^(-v/v0), kappa dans [min, max] des fractions glissantes) est au moins la norme.
            double lowKinetic = Math.Min(bandKineticY, bandKineticX), highKinetic = Math.Max(bandKineticY, bandKineticX);
            double adherentBelow = _vector && lowKinetic > .001d && highKinetic <= 1d && bandVelocity > 0d ? lowKinetic * AdherentMargin * (lowKinetic * AdherentMargin) : -1d;
            double elementLength = 2d * a / n, kx = axle.BrushStiffnessLongitudinalNPerM2 * elementLength / bands,
                ky = axle.BrushStiffnessLateralNPerM2 * elementLength / bands, shift = speedAlong * dt / a;
            int baseIndex = bandStateBase + b * MaxElements * 2;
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
                    _tau[i] = (sigma - _xi[i]) * a / speedAlong;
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
            double bandTemperature = .5d * (input.Tire.OptimalMinC + input.Tire.OptimalMaxC), bandGrip = 1d;
            if (local is not null && input.LaneTemperaturesC.Length >= 3)
            {
                double lanePosition = Math.Clamp((width / 3d - y) / (width / 3d), 0d, 2d);
                int lane = Math.Min((int)lanePosition, 1);
                bandTemperature = input.LaneTemperaturesC[lane] + (input.LaneTemperaturesC[lane + 1] - input.LaneTemperaturesC[lane]) * (lanePosition - lane);
                bandGrip = TireGripMath.TemperatureGrip((float)bandTemperature, input.Tire);
            }
            meanTemperatureGrip += share * bandGrip;
            double safeSpeed = -1d;
            if (windowSafe)
            {
                // Vitesse de glissement sous laquelle le décalage reste sous (température de la bande - minimum de la fenêtre), à 10⁻⁶ près.
                double room = bandTemperature - optimalMin - 1e-3;
                if (room > 0d) safeSpeed = referenceSpeed * Math.Pow(10d, wlfC1 * room / (wlfC2 + room) * (1d - 1e-6));
            }
            double heat = 0d, sensitivityScale = _bandSens[b];
            // Du bord d'attaque vers l'arrière : l'échauffement éclair d'un élément vient de la chaleur déposée par ceux qui le précèdent.
            for (int step = 0; step < n; step++)
            {
                int i = sigma > 0d ? n - 1 - step : step;
                double load = fz * share * _weight[i] / weightSum;
                if (!(load > 0d)) continue;
                double x = _xi[i] * a, pvx = spin * y, pvy = -spin * x, tau = _tau[i];
                double offsetX = _d0X[i] + pvx * tau, offsetY = _d0Y[i] + pvy * tau;
                double localX = vsx + pvx, localY = vsy + pvy, localSpeed = Math.Sqrt(localX * localX + localY * localY);
                double temperatureGrip = 1d;
                if (local is not null)
                {
                    double temperature = bandTemperature;
                    if (flat) temperature += Math.Min(_flatExcess[i], TireFlatSpotState.MaxGripExcessC);
                    if (heat > 0d)
                    {
                        double contactTime = Math.Min((1d - sigma * _xi[i]) * a / absSpeedAlong, MaxContactSeconds);
                        temperature += Math.Min(flashGain * heat / Math.Sqrt(Math.Max(contactTime, 1e-4)), maxFlash);
                    }
                    if (!(windowSafe && (float)temperature <= optimalMax && (localSpeed <= safeSpeed || (float)(temperature - maxShift) >= optimalMin)))
                    {
                        // Courbe maîtresse décalée (WLF) : glisser vite déplace la fenêtre de température optimale vers le haut de C2 L / (C1 - L), L = log10(v / v0).
                        double decades = localSpeed > referenceSpeed ? Math.Min(Math.Log(localSpeed / referenceSpeed) / Ln10, .9d * wlfC1) : 0d;
                        temperatureGrip = TireGripMath.TemperatureGrip((float)(temperature - Math.Min(wlfC2 * decades / (wlfC1 - decades), maxShift)), input.Tire);
                    }
                }
                double mx = bandMuX * temperatureGrip * sensitivityScale * load, my = bandMuY * temperatureGrip * sensitivityScale * load;
                double nx = kx * (offsetX + vsx * tau) / mx, ny = ky * (offsetY + vsy * tau) / my;
                double u2 = nx * nx + ny * ny, limit = 1d;
                bool slides = false;
                if (!(u2 <= adherentBelow))
                {
                    double u = Math.Sqrt(u2);
                    double kappa = u > 0d ? bandKineticY + (bandKineticX - bandKineticY) * nx * nx / u2 : bandKineticY;
                    limit = kappa + (1d - kappa) * Math.Exp(-localSpeed / bandVelocity);
                    slides = u > limit;
                    if (local is not null && slides) heat += limit * .5d * (mx + my) * localSpeed / (bandWidth * absSpeedAlong);
                    if (!slides) limit = 1d;
                }
                _aKx[count] = kx; _aKy[count] = ky; _aKxm[count] = kx / mx; _aKym[count] = ky / my;
                _aTau[count] = tau; _aCx[count] = offsetX; _aCy[count] = offsetY; _aLimit[count] = limit; _aLimitSq[count] = _vector ? limit * AdherentMargin * (limit * AdherentMargin) : -1d;
                _aRatio[count] = mx / my; _aInvRatio[count] = my / mx; _aLoad[count] = load; _aMx[count] = mx; _aMy[count] = my;
                _aPvx[count] = pvx; _aPvy[count] = pvy; _aBand[count] = b; _aIndex[count] = i; _aSliding[count] = slides;
                count++;
            }
        }
        if (local is null) meanTemperatureGrip = 1d;

        // Équilibre de la carcasse commune : Newton 2x2 sur le glissement de sa base, sommes sur tous les éléments actifs (jacobien défini positif).
        double oldEx = _carcassDeflection[2 * wheel], oldEy = _carcassDeflection[2 * wheel + 1];
        double vsbx = vsx, vsby = vsy, starX = oldEx, starY = oldEy;
        for (int iteration = 0; iteration < NewtonIterations; iteration++)
        {
            double sumX = 0d, sumY = 0d, j00 = 0d, j01 = 0d, j10 = 0d, j11 = 0d;
            for (int k = 0; k < count; k++)
            {
                double tau = _aTau[k], dx = _aCx[k] + vsbx * tau, dy = _aCy[k] + vsby * tau, kx = _aKx[k], ky = _aKy[k];
                double nx = _aKxm[k] * dx, ny = _aKym[k] * dy, q = nx * nx + ny * ny, limit = _aLimit[k], u = 0d;
                // Sous la marge de sa limite, l'élément est adhérent : pas de racine carrée (même résultat au bit près).
                if (!(q <= _aLimitSq[k]) && (u = Math.Sqrt(q)) > limit)
                {
                    double inverse = 1d / u, scale = limit * inverse, hx = nx * inverse, hy = ny * inverse, cross = -scale * hx * hy;
                    sumX += kx * dx * scale;
                    sumY += ky * dy * scale;
                    j00 += tau * kx * scale * (1d - hx * hx);
                    j11 += tau * ky * scale * (1d - hy * hy);
                    j01 += tau * _aRatio[k] * cross * ky;
                    j10 += tau * _aInvRatio[k] * cross * kx;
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
            double stepX = (a11 * residualX - j01 * residualY) / determinant, stepY = (a00 * residualY - j10 * residualX) / determinant;
            vsbx += stepX;
            vsby += stepY;
            // Les classes sont fixées : le système est linéaire par morceaux, Newton y converge en trois ou quatre itérations ; on s'arrête dès que le pas est sous le bruit.
            if (Math.Abs(stepX) + Math.Abs(stepY) < 1e-9) break;
        }
        starX = oldEx + (vsx - vsbx) * dt;
        starY = oldEy + (vsy - vsby) * dt;

        // 6 et 7. Éléments au glissement final de la base (classe fixée), sommes, moment d'auto-alignement (bras longitudinal x Fy et bras latéral
        // y Fx de chaque élément, y comprenant le décalage de la bande), puissance de glissement de chaque bande.
        for (int b = 0; b < _ribStride; b++)
        {
            _slidingMask[wheel * _ribStride + b] = 0;
            _bandPower[b] = 0d;
        }
        Array.Clear(_brushDeflection, bandStateBase, bands * MaxElements * 2);
        double forceXSum = 0d, forceYSum = 0d, brushMoment = 0d, slidingLoad = 0d, limitXSum = 0d, limitYSum = 0d;
        for (int k = 0; k < count; k++)
        {
            double tau = _aTau[k], dx = _aCx[k] + vsbx * tau, dy = _aCy[k] + vsby * tau;
            double nx = _aKxm[k] * dx, ny = _aKym[k] * dy, q = nx * nx + ny * ny;
            int band = _aBand[k], index = _aIndex[k];
            double deltaX = 0d, deltaY = 0d, kx = _aKx[k], ky = _aKy[k];
            bool positive;
            limitXSum += _aMx[k];
            limitYSum += _aMy[k];
            if (q <= _aLimitSq[k] && q > 0d)
            {
                // Sous la limite : limite / norme >= 1, donc l'échelle vaut exactement 1.
                deltaX = dx;
                deltaY = dy;
                positive = true;
            }
            else
            {
                double u = Math.Sqrt(q);
                positive = u > 0d;
                if (positive)
                {
                    double scale = Math.Min(1d, _aLimit[k] / u);
                    deltaX = dx * scale;
                    deltaY = dy * scale;
                }
            }
            int slot = bandStateBase + band * MaxElements * 2 + 2 * index;
            _brushDeflection[slot] = (float)deltaX;
            _brushDeflection[slot + 1] = (float)deltaY;
            double fx = kx * deltaX, fy = ky * deltaY;
            forceXSum += fx;
            forceYSum += fy;
            brushMoment += _xi[index] * _bandHalf[band] * fy - (_bandY[band] + starY + deltaY) * fx;
            if (_aSliding[k] && positive)
            {
                _slidingMask[wheel * _ribStride + band] |= 1 << index;
                slidingLoad += _aLoad[k];
                double power = fx * (vsbx + _aPvx[k]) + fy * (vsby + _aPvy[k]);
                if (power > 0d) _bandPower[band] += power;
            }
        }
        _carcassDeflection[2 * wheel] = (float)(forceXSum / cx);
        _carcassDeflection[2 * wheel + 1] = (float)(forceYSum / cy);

        // Puissance de glissement répartie sur les trois bandes thermiques (interpolation linéaire des centres de bandes sur les centres de bandes thermiques).
        double lane0 = 0d, lane1 = 0d, lane2 = 0d;
        for (int b = 0; b < bands; b++)
        {
            double power = _bandPower[b];
            if (!(power > 0d)) continue;
            double lanePosition = Math.Clamp((width / 3d - _bandY[b]) / (width / 3d), 0d, 2d);
            int lane = Math.Min((int)lanePosition, 1);
            double upper = lanePosition - lane;
            if (lane == 0) { lane0 += power * (1d - upper); lane1 += power * upper; }
            else { lane1 += power * (1d - upper); lane2 += power * upper; }
        }
        double laneSum = lane0 + lane1 + lane2;
        float share0 = 0f, share1 = 0f, share2 = 0f;
        if (laneSum > 0d) { share0 = (float)(lane0 / laneSum); share1 = (float)(lane1 / laneSum); share2 = (float)(lane2 / laneSum); }

        // 8. Après la brosse : poussée et moment de carrossage empiriques, privés de la part que les bandes produisent déjà (pas de double compte).
        gripMean *= meanTemperatureGrip;
        double fxOut = forceXSum, fyOut = forceYSum;
        if (axle.CamberThrustPerRad is { } thrust)
            fyOut += TangentDynamics.CamberThrust(thrust, input.InwardCamber, fz, left) * gripMean * (1d - (patchSpecs?.CamberThrustEmergentShare ?? 0d));
        double camberMoment = axle.CamberAligningMomentArmMeters is { } arm
            ? TangentDynamics.CamberAligningMoment(arm, input.InwardCamber, fz, left, slidingLoad / fz) * gripMean * (1d - (patchSpecs?.CamberMomentEmergentShare ?? 0d)) : 0d;
        float forceX = (float)fxOut, forceY = (float)fyOut, limitX = (float)limitXSum, limitY = (float)limitYSum;
        TireGripMath.ClampGrip(ref forceX, ref forceY, limitX, limitY);

        // 9. Torsion à l'arrêt (identique à l'ancien calcul).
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

        float trail = MathF.Abs(forceY) >= 1f ? (float)(-brushMoment / forceY) : 0f;
        return new TangentResult(forceX, forceY, (float)(brushMoment + camberMoment) + twistMoment, twistMoment, trail, (float)(slidingLoad / fz),
            limitX, limitY, (float)cx, (float)cy, (float)rolling, share0, share1, share2);
    }
}
