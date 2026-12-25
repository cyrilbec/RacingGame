namespace RacingGame.Audio;

/// <summary>
/// Un côté de la caisse. La physique arrête la voiture en un pas ; une vraie carrosserie met quelques dizaines de millisecondes à
/// absorber la même énergie. Ce calcul la lui rend à la force d'écrasement de la zone : ressort d'abord, puis tôle qui plie et
/// composite qui éclate, rupture après rupture, de plus en plus lentement. Un choc plus violent dure donc plus longtemps.
/// </summary>
internal sealed class CrushZone
{
    private const int Pulses = 24;
    /// <summary>Longueur d'un pli de la structure (m) : il fait onduler la force d'écrasement.</summary>
    private const double FoldM = .06;
    /// <summary>Part de l'énergie d'une rupture rendue en vibration des panneaux (estimation).</summary>
    private const double Vibrating = 5e-4;
    private const double SkinKg = 2.5, PanelTouchSeconds = .0003, MostScrapeN = 25000, ReleaseSeconds = .006;

    private readonly int _rate;
    private readonly double _dt;
    private readonly ContactSoundSpec _spec;
    private readonly ModalPanel _panel;
    private readonly StickSlipTone _screech;
    private readonly LooseParts _loose;
    private readonly double[] _left = new double[Pulses], _length = new double[Pulses], _peak = new double[Pulses];
    private BandNoise _asperities;
    private EngineNoise _noise;
    private double _energy, _first, _speed0, _depth, _plateau, _stiffness, _fold, _nextRupture, _force;
    private double _press, _pressTo, _slide, _slideTo, _joint, _gate;
    private int _held, _slot, _count, _tick;
    private ObstacleAcoustics _against = ObstacleAcoustics.Of(ImpactMaterial.Concrete);

    public CrushZone(int rate, ContactSoundSpec spec, double width, double height, uint seed)
    {
        (_rate, _dt, _spec, _noise) = (rate, 1.0 / rate, spec, new EngineNoise(seed));
        _panel = ModalPanel.Plate(rate, spec.Panel, width, height, 65, 40, seed);
        _screech = new StickSlipTone(rate, seed);
        _loose = new LooseParts(rate, seed + 5);
        _asperities.Tune(1500, .5, rate);
    }

    /// <summary>Force entre la caisse et l'obstacle (N) : la structure entière la reçoit.</summary>
    public double Force => _force + _press;
    /// <summary>Force des seules vibrations (N), à appliquer aussi à l'obstacle.</summary>
    public double Shaking { get; private set; }
    public ImpactMaterial Material { get; private set; } = ImpactMaterial.Concrete;
    public bool Active { get; private set; }

    public void Clear()
    {
        _panel.Clear();
        _screech.Clear();
        _loose.Clear();
        Array.Clear(_left);
        (_energy, _force, _press, _pressTo, _slide, _slideTo, _held, _count, Shaking, Active) = (0, 0, 0, 0, 0, 0, 0, 0, 0, false);
    }

    /// <summary>
    /// Un pas de contact. <paramref name="energyJ"/> : énergie que l'impulsion absorbe ; <paramref name="closingMps"/> : vitesse
    /// d'approche ; <paramref name="pressN"/> et <paramref name="slideMps"/> : appui et glissement du raclement.
    /// </summary>
    public void Touch(double energyJ, double closingMps, double pressN, double slideMps, double crushForceN, double elasticJ, ImpactMaterial material, int samples)
    {
        Active = true;
        if (material != Material || _held == 0)
        {
            Material = material;
            _against = ObstacleAcoustics.Of(material);
        }
        if (energyJ > .5 && closingMps > .1)
        {
            // La peau, légère, touche avant la structure qui la porte.
            Strike(SkinKg * closingMps * Math.Min(1, energyJ / (.5 * SkinKg * closingMps * closingMps)), PanelTouchSeconds + _against.TouchSeconds);
            // Sur du mou, l'obstacle s'écrase à la place de la voiture.
            double soft = 1 / (1 + _against.TouchSeconds / .004);
            if (_energy < .02 * _first) (_depth, _first) = (0, 0);
            _energy += energyJ;
            _first = Math.Max(_first, _energy);
            _speed0 = Math.Max(closingMps, Speed());
            _plateau = Math.Max(crushForceN * soft, 1000);
            _stiffness = _plateau * _plateau / (2 * Math.Max(elasticJ, 50));
            _loose.Free(energyJ, closingMps);
        }
        (_pressTo, _slideTo) = (Math.Min(pressN, MostScrapeN), slideMps);
        _held = samples + samples / 2;
    }

    private double Speed() => _first > 0 ? _speed0 * Math.Sqrt(Math.Max(0, _energy / _first)) : 0;

    /// <summary>Un échantillon, en pascals à un mètre. <paramref name="shellMps"/> : vibration de la coque, qui secoue les pièces desserrées.</summary>
    public double Step(double shellMps)
    {
        if (!Active) return 0;
        double shaking = (Crush() + _loose.Step(shellMps)) * _spec.Crush + Rub() * _spec.Scrape;
        double sound = _panel.Step(shaking);
        // L'obstacle ne reçoit que ce qui passe par le point de contact.
        Shaking = shaking;
        if (_held > 0) _held--;
        else if (_energy <= 0 && _count == 0 && _loose.Quiet && _press < 1 && Math.Abs(_panel.Velocity) < 1e-7) Clear();
        return sound;
    }

    private double Crush()
    {
        if (_energy > 0)
        {
            double v = Speed();
            _depth += v * _dt;
            double wanted = _stiffness * _depth;
            bool folding = wanted >= _plateau;
            _fold += v * _dt / FoldM;
            if (folding) wanted = _plateau * (1 + .3 * Math.Sin(2 * Math.PI * _fold));
            _force = wanted;
            _energy -= wanted * v * _dt;
            if (_energy < .003 * _first || v < .02) _energy = 0;
            if (folding)
            {
                _nextRupture -= v * _dt;
                if (_nextRupture <= 0)
                {
                    double length = _spec.RuptureMm / 1000;
                    _nextRupture = -length * Math.Log(1 - .999 * _noise.Unit());
                    // Beaucoup de petites ruptures, quelques grosses : loi de puissance, comme l'émission acoustique des matériaux.
                    double size = Math.Min(60, .33 * Math.Pow(1 - .9999 * _noise.Unit(), -1 / 1.5));
                    double energy = Vibrating * _plateau * length * size;
                    Strike(Math.Sqrt(2 * SkinKg * energy) * (_noise.Next() < 0 ? -1 : 1), PanelTouchSeconds * (.3 + .5 * _noise.Unit()));
                }
            }
        }
        else _force -= _force * _dt / ReleaseSeconds;
        if (_count == 0) return 0;
        double sum = 0;
        for (int i = 0; i < Pulses; i++)
        {
            if (_left[i] <= 0) continue;
            sum += _peak[i] * Math.Sin(Math.PI * _left[i] / _length[i]);
            if ((_left[i] -= 1) <= 0) _count--;
        }
        return sum;
    }

    /// <summary>Impulsion (N·s) étalée sur la durée du contact.</summary>
    private void Strike(double impulse, double seconds)
    {
        _slot = (_slot + 1) % Pulses;
        if (_left[_slot] <= 0) _count++;
        _left[_slot] = _length[_slot] = Math.Max(2, seconds * _rate);
        _peak[_slot] = impulse * Math.PI / (2 * seconds);
    }

    /// <summary>Raclement : les aspérités secouent le panneau, dont le contact saute ; les poteaux et les joints le frappent au passage.</summary>
    private double Rub()
    {
        double blend = 250 * _dt;
        _press += ((_held > 0 ? _pressTo : 0) - _press) * blend;
        _slide += (_slideTo - _slide) * blend;
        if (_press < 1 || _slide < .05) return 0;
        if ((++_tick & 63) == 0) _asperities.Tune(Math.Clamp(.35 * _slide / _against.GrainM, 200, 5000), .45, _rate);
        // Le panneau rebondit sur les ondulations du mur, longues d'une quinzaine de centimètres.
        _gate += (_noise.Next() - _gate) * Math.Min(.2, 2 * Math.PI * _slide / .15 * _dt);
        double bounce = Math.Clamp(.8 + 14 * _gate, 0, 2.5);
        // Le frottement donne une petite part de sa puissance au panneau ; sa mobilité dit quelle force cela représente.
        double power = 6e-4 * .4 * _press * _slide, rough = Math.Sqrt(power / _spec.Panel.Mobility) * bounce * _asperities.Next(_noise.Next());
        if (_against.JointM > 0)
        {
            _joint += _slide * _dt / _against.JointM;
            if (_joint >= 1)
            {
                // Poteaux et éclisses ne dépassent pas tous autant.
                _joint = .2 * _noise.Next();
                Strike(Math.Min(6, .0003 * _press * Math.Min(1, _slide / 10)) * Math.Pow(_noise.Unit(), 2), PanelTouchSeconds + _against.TouchSeconds);
            }
        }
        double howl = _against.Screech01 > 0 ? _screech.Step(_slide, _press / 4000) * _against.Screech01 * .02 * Math.Min(_press, 8000) * Math.Min(1, bounce) : 0;
        return rough + howl;
    }
}

/// <summary>
/// Pièces que le choc a desserrées : chacune flotte entre deux butées et la vibration de la coque la jette de l'une à l'autre. Le
/// cliquetis qui suit un choc dure donc autant que la caisse bouge, et s'éteint avec elle.
/// </summary>
internal sealed class LooseParts(int rate, uint seed)
{
    private const int Count = 5;
    private const double Rebound = .55, TouchSeconds = .0004;
    private readonly double[] _x = new double[Count], _v = new double[Count], _gap = new double[Count], _mass = new double[Count], _hit = new double[Count];
    private EngineNoise _noise = new(seed);
    private int _live;

    public bool Quiet => _live <= 0;

    public void Clear()
    {
        Array.Clear(_v);
        Array.Clear(_x);
        Array.Clear(_hit);
        _live = 0;
    }

    public void Free(double energyJ, double closingMps)
    {
        if (energyJ < 60) return;
        double play = Math.Min(1, energyJ / 30000);
        for (int i = 0; i < Count; i++)
        {
            _gap[i] = .0006 + (.001 + .006 * play) * _noise.Unit();
            _mass[i] = .15 + 1.6 * play * _noise.Unit();
            _v[i] += closingMps * (.08 + .22 * _noise.Unit()) * (_noise.Next() < 0 ? -1 : 1);
        }
        _live = 2 * rate;
    }

    /// <summary>Force des pièces sur le panneau (N).</summary>
    public double Step(double shellMps)
    {
        if (_live <= 0) return 0;
        _live--;
        double force = 0, dt = 1.0 / rate;
        for (int i = 0; i < Count; i++)
        {
            // Frottement des fixations : la pièce suit peu à peu la coque.
            double relative = _v[i] - shellMps;
            _v[i] -= 5 * relative * dt;
            _x[i] += relative * dt;
            if (Math.Abs(_x[i]) > _gap[i] && relative * _x[i] > 0)
            {
                _x[i] = Math.Sign(_x[i]) * _gap[i];
                _v[i] = shellMps - Rebound * relative;
                if (Math.Abs(relative) > .01) _hit[i] = _mass[i] * (1 + Rebound) * relative / TouchSeconds;
            }
            force += _hit[i];
            _hit[i] *= 1 - dt / TouchSeconds;
        }
        return force;
    }
}

/// <summary>Panneau qui hurle contre du métal : une résonance entretenue par le frottement, dont la hauteur dérive avec l'appui.</summary>
internal sealed class StickSlipTone(int rate, uint seed)
{
    private StickSlip _low = new(rate, .4), _high = new(rate, .4);
    private EngineNoise _noise = new(seed + 11);
    private double _wander;

    public void Clear()
    {
        _low.Clear();
        _high.Clear();
    }

    public double Step(double slideMps, double press)
    {
        _wander += (_noise.Next() - _wander) * 14 / rate;
        double hz = 1150 * (1 + 5 * _wander) * (1 + .15 * Math.Min(2, press)), p = Math.Min(1.2, press) * Math.Clamp(1 + 20 * _wander, 0, 1.5);
        return _low.Step(Math.Clamp(hz, 500, 2600), slideMps, p, .02) + .6 * _high.Step(Math.Clamp(2.37 * hz, 1100, 5500), slideMps, p, .025);
    }
}

/// <summary>Morceaux arrachés : ils volent, retombent selon la pesanteur, rebondissent et tintent chacun à la note de sa taille.</summary>
internal sealed class DebrisSound(int rate)
{
    private const int Most = 14, Partials = 3;
    private const double Gravity = 9.81, Bounce = .38;
    private readonly double[] _wait = new double[Most], _fall = new double[Most], _size = new double[Most];
    private readonly double[] _a1 = new double[Most * Partials], _a2 = new double[Most * Partials], _y1 = new double[Most * Partials], _y2 = new double[Most * Partials];
    private EngineNoise _noise = new(90001);
    private int _slot, _live;

    public void Clear()
    {
        Array.Clear(_wait);
        Array.Clear(_y1);
        Array.Clear(_y2);
        _live = 0;
    }

    /// <summary>Un morceau par tranche de 2,5 kJ au-delà de ce que la zone rend en ressort.</summary>
    public void Throw(double energyJ)
    {
        int count = (int)Math.Min(14, energyJ / 2500 + _noise.Unit());
        for (int i = 0; i < count; i++)
        {
            _slot = (_slot + 1) % Most;
            double up = 1 + 3.5 * _noise.Unit(), height = .3 + .5 * _noise.Unit(), land = (up + Math.Sqrt(up * up + 2 * Gravity * height)) / Gravity;
            // Masse d'un éclat de carbone : de quelques grammes à quelques centaines.
            double size = Math.Pow(_noise.Unit(), 3), hz = 3400 * Math.Pow(.3, size) * (1 + .3 * _noise.Next());
            for (int k = 0; k < Partials; k++, hz *= 1.45 + .5 * _noise.Unit())
            {
                double r = Math.Exp(-1 / ((.0025 + .005 * size) / (1 + .6 * k) * rate)), w = 2 * Math.PI * Math.Min(hz, .4 * rate) / rate;
                int at = _slot * Partials + k;
                (_a1[at], _a2[at], _y1[at], _y2[at]) = (2 * r * Math.Cos(w), -r * r, 0, 0);
            }
            (_wait[_slot], _fall[_slot], _size[_slot]) = (land * rate, Math.Sqrt(up * up + 2 * Gravity * height), .2 + .9 * size);
        }
        if (count > 0) _live = 4 * rate;
    }

    public double Step()
    {
        if (_live <= 0) return 0;
        _live--;
        double sum = 0;
        for (int i = 0; i < Most; i++)
        {
            double hit = 0;
            if (_wait[i] > 0 && (_wait[i] -= 1) <= 0)
            {
                hit = _size[i] * _fall[i] * .25 * (.6 + .4 * _noise.Unit());
                _fall[i] *= Bounce * (.7 + .6 * _noise.Unit());
                if (_fall[i] > .25) _wait[i] = Math.Max(1, 2 * _fall[i] / Gravity * rate);
            }
            for (int at = i * Partials; at < (i + 1) * Partials; at++)
            {
                double y = _a1[at] * _y1[at] + _a2[at] * _y2[at] + hit;
                _y2[at] = _y1[at];
                _y1[at] = Math.Abs(y) < 1e-12 ? 0 : y;
                sum += y;
            }
        }
        return sum;
    }
}
