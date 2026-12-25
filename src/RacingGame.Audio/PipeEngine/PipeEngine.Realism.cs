namespace RacingGame.Audio;

/// <summary>
/// Ce que <see cref="PipeEngine"/> ajoute au modèle d'origine, chaque effet de 0 (absent : le son d'origine, à l'échantillon près) à 2.
/// </summary>
public sealed class PipeRealism
{
    /// <summary>Raidissement des ondes fortes dans la ligne : la crête va plus vite que le creux et le son devient rauque en charge.</summary>
    public double Shock { get; set; }
    /// <summary>Gaz plus chauds en charge : le son y va plus vite et l'accord des tubes monte.</summary>
    public double Heat { get; set; }
    /// <summary>Cylindres inégaux, toujours les mêmes : fait entendre les demi-ordres du régime.</summary>
    public double Uneven { get; set; }
    /// <summary>Bruits mécaniques : soupapes, injecteurs, pistons et distribution.</summary>
    public double Mechanics { get; set; }
    /// <summary>Souffle turbulent à la sortie, au rythme des bouffées.</summary>
    public double Jet { get; set; }
    /// <summary>Garnitures et tôles de l'habitacle qui vibrent sous le grave et les à-coups.</summary>
    public double Trim { get; set; }
    /// <summary>Retard entre les deux oreilles pour les deux sorties d'échappement.</summary>
    public double Width { get; set; }
    /// <summary>Brides et tôles de l'échappement qui grésillent, par moments et sur les seules fortes bouffées.</summary>
    public double Buzz { get; set; }
    /// <summary>Prise de son qui se tasse sur les coups forts puis revient, dans l'habitacle.</summary>
    public double Microphone { get; set; }

    /// <summary>Dosage proposé, à juger à l'oreille.</summary>
    public static PipeRealism Suggested() => new() { Shock = 1, Heat = 1, Uneven = 1, Mechanics = 1, Jet = 1, Trim = 1, Width = 1, Buzz = 1, Microphone = 1 };

    public bool Any => Shock > 0 || Heat > 0 || Uneven > 0 || Mechanics > 0 || Jet > 0 || Trim > 0 || Width > 0 || Buzz > 0 || Microphone > 0;

    internal void Validate()
    {
        foreach (double x in (ReadOnlySpan<double>)[Shock, Heat, Uneven, Mechanics, Jet, Trim, Width, Buzz, Microphone])
            if (!(x is >= 0 and <= 2)) throw new InvalidDataException("pipeEngine.realism values must be between 0 and 2.");
    }
}

/// <summary>Onde de forte amplitude dans un tube : le retard diminue avec la pression, le front se raidit.</summary>
internal sealed class PipeShock
{
    private const int Size = 128, Rest = 40;
    private readonly double[] _line = new double[Size];
    private int _at;

    /// <param name="bend">Avance de la crête, en échantillons par unité de pression.</param>
    public double Process(double x, double bend)
    {
        _line[_at] = x;
        double wave = _line[(_at - Rest + Size) & (Size - 1)], late = Rest - PipeMath.Clamp(bend * wave, -Rest + 2, Rest - 2), from = _at - late + Size, floor = Math.Floor(from);
        int i = (int)floor;
        double a = _line[i & (Size - 1)], b = _line[(i + 1) & (Size - 1)];
        _at = (_at + 1) & (Size - 1);
        return a + (b - a) * (from - floor);
    }
}

public sealed partial class PipeEngine
{
    private const int EarSize = 64;
    /// <summary>Avance d'une crête de pression 1, en secondes.</summary>
    private const double ShockSeconds = 4.5e-4;
    // Écarts d'usinage des cylindres : ils décalent l'ouverture des soupapes.
    private static readonly double[] Machining = [.055, -.07, .03, -.02, .08, -.06, -.035, .065, .02, -.05, .045, -.08, .01, .06, -.045, .035];
    private readonly double[] _late = new double[MaxCylinders];
    private readonly double[] _jetFlow = new double[2], _jetLow = new double[2], _earA = new double[EarSize], _earB = new double[EarSize], _earLow = new double[2];
    // Tirages à part : les compléments ne changent pas ceux du modèle.
    private readonly PipeNoise _own = new();
    private ModalBank _case = null!, _panels = null!;
    // Un jeu de résonances par sortie d'échappement.
    private readonly ModalBank[] _sheets = new ModalBank[2];
    private readonly double[] _sheetMean = new double[2];
    private double _loose, _looseStep, _loud, _usual, _listened;
    private double _warmth, _knocks, _chainPhase, _trimLow, _trimTorque, _jetCoefficient, _jetHigh, _trimCoefficient, _earCoefficient;
    private int _earAt, _earDelay;

    private void ConfigureRealism()
    {
        _own.Skip(97);
        int rate = (int)_rate;
        _case = new ModalBank(rate, (640, .004, .5), (1180, .0035, .8), (1920, .003, 1), (2870, .0024, .9), (4150, .0018, .7), (6100, .0012, .5));
        _panels = new ModalBank(rate, (172, .03, .5), (318, .022, .7), (590, .015, .6), (1040, .01, .45), (1730, .007, .3));
        for (int i = 0; i < _sheets.Length; i++) _sheets[i] = new ModalBank(rate, (1430, .006, .7), (2310, .005, 1), (3560, .0035, .9), (5170, .0025, .7), (7350, .0016, .4));
        // Écart type d'un demi, en un tiers de seconde.
        _looseStep = .5 * Math.Sqrt(6 * _dt / .35);
        _jetCoefficient = PipeMath.LowPass(700, _rate);
        _jetHigh = PipeMath.LowPass(900, _rate);
        _trimCoefficient = PipeMath.LowPass(120, _rate);
        _earCoefficient = PipeMath.LowPass(4200, _rate);
        _earDelay = Math.Min(EarSize - 1, PipeMath.Round(.0003 * _rate));
    }

    private void SetRealism(PipeRealism r)
    {
        for (int c = 0; c < MaxCylinders; c++) _late[c] = 14 * r.Uneven * Machining[(c + 5) % Machining.Length];
    }

    /// <summary>Allongement apparent des tubes : la température suit la charge et le régime en quelques dixièmes de seconde.</summary>
    private double Warm(double seconds)
    {
        double amount = _spec.Realism.Heat;
        if (amount <= 0) return 1;
        double hot = _running ? Math.Min(1, .15 + .6 * _load + .25 * Rpm / _spec.RedlineRpm) : 0;
        _warmth += (hot - _warmth) * Math.Min(1, seconds / (hot > _warmth ? .25 : .7));
        return 1 / (1 + .16 * amount * (_warmth - .5));
    }

    /// <summary>Souffle à la sortie, d'autant plus fort que la bouffée va vite.</summary>
    private double Jet(double outlet, int bank)
    {
        double amount = _spec.Realism.Jet;
        if (amount <= 0) return outlet;
        double flow = Math.Max(0, outlet);
        _jetFlow[bank] += _jetCoefficient * (flow * flow - _jetFlow[bank]);
        double white = _own.Next();
        _jetLow[bank] += _jetHigh * (white - _jetLow[bank]);
        return outlet + amount * 1.6 * (white - _jetLow[bank]) * Math.Min(.8, _jetFlow[bank]) * (1 - .6 * _mufflerNow);
    }

    /// <summary>Une tôle ne quitte son appui que sur les bouffées qui dépassent nettement les autres ; son jeu change lentement, donc elle se tait par moments.</summary>
    private double Buzz(double outlet, int bank, double load)
    {
        double amount = _spec.Realism.Buzz;
        if (amount <= 0) return outlet;
        double size = Math.Abs(outlet);
        _sheetMean[bank] += (size - _sheetMean[bank]) * _dt / .06;
        if (bank == 0) _loose += _looseStep * _own.Next() - _loose * _dt / .35;
        double gap = 1.9 - PipeMath.Clamp(_loose, -.9, .9), over = Math.Max(0, size - gap * _sheetMean[bank]);
        return outlet + amount * .16 * load * _sheets[bank].Process(over * (.4 + .6 * _own.Next()));
    }

    /// <summary>
    /// Compression d'une caméra embarquée : le gain baisse en deux millisecondes quand le son dépasse son niveau habituel et remonte en
    /// un dixième de seconde ; la membrane, poussée, se déforme plus d'un côté que de l'autre.
    /// </summary>
    private void Microphone(ref double left, ref double right)
    {
        double amount = _spec.Realism.Microphone;
        if (amount <= 0) return;
        double size = Math.Max(Math.Abs(left), Math.Abs(right));
        _loud += (size - _loud) * _dt / (size > _loud ? .002 : .12);
        // Le premier dixième de seconde fixe le niveau habituel.
        _listened += _dt;
        _usual = _listened < .1 ? Math.Max(_usual, _loud) : _usual + (_loud - _usual) * _dt / 1.2;
        double over = _loud / (1.15 * _usual + 1e-3), gain = over > 1 ? Math.Pow(Math.Min(over, 2.2), -.6 * Math.Min(1.5, amount)) : 1, bend = .22 * amount / (_loud + 1e-3);
        left = gain * (left + bend * left * left);
        right = gain * (right + bend * right * right);
    }

    /// <summary>Un choc mécanique de plus dans ce cylindre.</summary>
    private void Tap(double strength)
    {
        if (_spec.Realism.Mechanics > 0) _knocks += strength * (.7 + .6 * _own.Unit());
    }

    private double Mechanics(double rpm)
    {
        double amount = _spec.Realism.Mechanics;
        if (amount <= 0) return 0;
        // Chaîne et pompe : un souffle rythmé par les dents, 21 par tour.
        _chainPhase += rpm / 60 * 21 * _dt;
        if (_chainPhase >= 1)
        {
            _chainPhase -= 1;
            _knocks += .1 * (.6 + .8 * _own.Unit());
        }
        double speed = Math.Min(1.3, Math.Max(0, rpm) / 7000), hit = _knocks * (.25 + .75 * speed * speed);
        _knocks = 0;
        return .065 * amount * _case.Process(hit);
    }

    /// <summary>Une garniture ne bruisse que si la caisse la secoue assez pour rattraper son jeu.</summary>
    private double Trim(double cabin)
    {
        double amount = _spec.Realism.Trim * _spec.Cabin;
        if (amount <= 0) return 0;
        _trimLow += _trimCoefficient * (cabin - _trimLow);
        double jerk = (_shaftTorque - _trimTorque) * .004;
        _trimTorque += (_shaftTorque - _trimTorque) * 60 * _dt;
        double shake = Math.Abs(_trimLow + PipeMath.Clamp(jerk, -1.5, 1.5) * .12), over = Math.Max(0, shake - .3);
        return amount * .05 * _panels.Process(over * _own.Next());
    }

    /// <summary>La sortie du côté opposé arrive un peu plus tard et plus sourde.</summary>
    private (double A, double B) Far(double a, double b)
    {
        double amount = Math.Min(1, _spec.Realism.Width);
        if (amount <= 0) return (a, b);
        (_earA[_earAt], _earB[_earAt]) = (a, b);
        int then = (_earAt - _earDelay + EarSize) & (EarSize - 1);
        _earAt = (_earAt + 1) & (EarSize - 1);
        _earLow[0] += _earCoefficient * (_earA[then] - _earLow[0]);
        _earLow[1] += _earCoefficient * (_earB[then] - _earLow[1]);
        return (a + amount * (_earLow[0] - a), b + amount * (_earLow[1] - b));
    }
}
