using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Sons de contact calculés : pneus et carrosserie suivent pas à pas les efforts de la physique (<see cref="ContactQueue"/>). Rien
/// n'est enregistré ni déclenché par un événement. <see cref="Attach"/>, <see cref="SetListener"/> et les autres réglages viennent du
/// thread principal, le reste du seul thread de rendu ; sans verrou ni allocation.
/// </summary>
public sealed class ContactVoice
{
    /// <summary>Niveau, dans l'habitacle, des échos que renvoient les murs (même part que pour l'échappement).</summary>
    private const double CabinEcho = .3;
    /// <summary>Pression dans l'habitacle (Pa) par newton de secousse au pneu : bruit solidien d'une coque rigide (estimation).</summary>
    private const double ShakePa = .0009, ThumpPa = .012;
    private const int Tires = WheelContactSamples.Count, Sources = Tires + BodyContactSound.Sources;
    private readonly int _rate;
    private readonly ContactSoundSpec _spec;
    private readonly StepReader<ContactSample> _reader;
    private readonly TireContactSound[] _tires = new TireContactSound[WheelContactSamples.Count];
    private readonly BodyContactSound _body;
    private readonly ContactPlaces _places;
    private readonly CockpitSound _cockpit;
    private readonly LookAheadLimiter _limiter;
    private readonly ContactAcoustics _car;
    private readonly double[] _sound = new double[Sources];
    // Coups de la caisse, retardés comme le reste l'est par le limiteur.
    private readonly double[] _thumpLeft, _thumpRight;
    private int _thumpAt;
    private readonly double _viewAlpha;
    private IImpactMaterialLookup? _materials;
    private long _attempt;
    private double _view;
    private int _viewBits, _reset, _headphones;
    private int _tireBits = One, _bumpBits = One, _bodyBits = One, _rollBits = One;
    private double _tireGain = 1, _bodyGain = 1;
    private static readonly int One = BitConverter.SingleToInt32Bits(1f);

    /// <param name="structureShare">Part des secousses de roue jouée dans l'habitacle : réduite quand la vibration de caisse les joue déjà.</param>
    public ContactVoice(ContactAcoustics car, ContactSoundSpec spec, int outputRateHz, double structureShare = 1)
    {
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(spec);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        (_rate, _car, _spec, StructureShare) = (outputRateHz, car, spec, structureShare);
        _reader = new StepReader<ContactSample>(outputRateHz);
        for (int i = 0; i < _tires.Length; i++) _tires[i] = new TireContactSound(outputRateHz, i, i < 2 ? car.Front : car.Rear, spec);
        _body = new BodyContactSound(outputRateHz, car.Body, spec);
        _places = new ContactPlaces(outputRateHz, Sources);
        _cockpit = new CockpitSound(outputRateHz, car.Cabin, spec.Panel, Sources);
        _limiter = new LookAheadLimiter(outputRateHz);
        (_thumpLeft, _thumpRight) = (new double[_limiter.Delay], new double[_limiter.Delay]);
        _viewAlpha = 1 - Math.Exp(-1 / (.04 * outputRateHz));
        RollLevel = (float)car.RollLevel;
    }

    private double StructureShare { get; }

    /// <summary>Part des secousses de roue que cette voix joue pour une voiture : la vibration de caisse, s'il y en a une, joue le reste.</summary>
    public static double ShareFor(AudioProfile profile) => profile.CabinVibration is null ? 1 : .35;

    public void Attach(ContactQueue? queue) => _reader.Attach(queue);

    /// <summary>Matériau de l'obstacle sous un point du circuit ; nul : du béton. Lu par le thread de rendu.</summary>
    public void SetMaterials(IImpactMaterialLookup? materials) => Volatile.Write(ref _materials, materials);

    /// <summary>Vue intérieure, de 0 à 1.</summary>
    public void SetInteriorView(float view01) => Volatile.Write(ref _viewBits, BitConverter.SingleToInt32Bits(float.IsFinite(view01) ? Math.Clamp(view01, 0f, 1f) : 0f));

    /// <summary>Voiture, auditeur et murs : chaque roue et chaque côté de la caisse s'entend de sa place.</summary>
    public void SetListener(in ContactListener listener) => _places.Move(in listener);

    /// <summary>Écoute au casque : chaque son arrive à chaque oreille comme autour d'une tête.</summary>
    public bool Headphones { get => Volatile.Read(ref _headphones) != 0; set => Volatile.Write(ref _headphones, value ? 1 : 0); }

    /// <summary>Niveau du roulement des pneus, de 0 à 4 ; au départ, celui de la voiture.</summary>
    public float RollLevel { get => (float)Read(ref _rollBits); set => Write(ref _rollBits, value); }

    public void SetGains(in ContactGains gains)
    {
        Write(ref _tireBits, gains.Tires);
        Write(ref _bumpBits, gains.Bumps);
        Write(ref _bodyBits, gains.Body);
    }

    private static void Write(ref int slot, float gain) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));
    private static double Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));

    public void Reset() => Volatile.Write(ref _reset, 1);

    public void BeginBlock(int frames)
    {
        bool cleared = Interlocked.Exchange(ref _reset, 0) == 1;
        if (_reader.BeginBlock(frames) || cleared) Silence();
        _places.Refresh();
        _places.Headphones = Headphones;
        foreach (TireContactSound tire in _tires) (tire.BumpGain, tire.RollGain) = (Read(ref _bumpBits), Read(ref _rollBits));
        for (int i = 0; i < Tires; i++) Place(i, _car.Wheel(i), ground: false, snap: false);
        for (int i = 0; i < BodyContactSound.Sources; i++) PlaceBody(i);
    }

    private void PlaceBody(int source) => Place(Tires + source, _body.Point(source), ground: true, _body.TakeMoved(source));

    private void Place(int source, Vector3 point, bool ground, bool snap)
    {
        // Dans l'habitacle, le sol ne renvoie rien au pilote : seuls comptent les murs et le toit.
        _places.Set(source, point, ground && _view < .99, snap);
        _cockpit.Set(source, point, _places.Head, _places.HeadRight, _places.HeadFacing, Headphones, snap);
    }

    private void Silence()
    {
        foreach (TireContactSound tire in _tires) tire.Clear();
        _body.Clear();
        _places.Clear();
        _cockpit.Clear();
        _limiter.Clear();
        Array.Clear(_thumpLeft);
        Array.Clear(_thumpRight);
    }

    public void NextSample(out float left, out float right)
    {
        _reader.Tick();
        while (_reader.TryTake(out ContactSample step)) Follow(in step);
        // Physique arrêtée : les pneus se taisent au lieu de tenir leur dernier état.
        if (!_reader.Live) { left = right = 0; return; }

        for (int i = 0; i < Tires; i++) _sound[i] = _tires[i].Step();
        _body.Step(_sound.AsSpan(Tires));
        _tireGain += (Read(ref _tireBits) - _tireGain) * _viewAlpha;
        _bodyGain += (Read(ref _bodyBits) - _bodyGain) * _viewAlpha;
        _view += (BitConverter.Int32BitsToSingle(Volatile.Read(ref _viewBits)) - _view) * _viewAlpha;
        bool inside = _view > .0001, outside = _view < .9999;
        double heardLeft = 0, heardRight = 0;
        for (int i = 0; i < Sources; i++)
        {
            double x = _sound[i] * (i < Tires ? _tireGain : _bodyGain);
            _places.Add(i, x, echoesOnly: !outside, ref heardLeft, ref heardRight);
            if (inside) _cockpit.Add(i, x);
        }
        double l = heardLeft * (1 - _view), r = heardRight * (1 - _view), thumpLeft = 0, thumpRight = 0;
        if (inside)
        {
            _cockpit.Step(CabinEcho * _view * heardLeft, CabinEcho * _view * heardRight, out double cabinLeft, out double cabinRight);
            // Ce qui passe par les fixations et la structure arrive entier.
            double shocks = ShakePa * StructureShare * _tireGain, thump = ThumpPa * _tireGain * _view, shell = 1.2 * _bodyGain * _body.Structure;
            l += (cabinLeft + shell + shocks * (_tires[0].Structure + _tires[2].Structure) + _tireGain * (_tires[0].Floor + _tires[2].Floor)) * _view;
            r += (cabinRight + shell + shocks * (_tires[1].Structure + _tires[3].Structure) + _tireGain * (_tires[1].Floor + _tires[3].Floor)) * _view;
            (thumpLeft, thumpRight) = (thump * (_tires[0].Thump + _tires[2].Thump), thump * (_tires[1].Thump + _tires[3].Thump));
        }
        (l, r) = (l / _spec.FullScalePa, r / _spec.FullScalePa);
        // Un choc dépasse les pneus de 30 dB et plus : le limiteur le voit venir, et son attaque passe entière.
        _limiter.Next(ref l, ref r);
        // Les coups de la caisse sont bornés à part : ce limiteur, réglé pour les chocs, écraserait un vibreur.
        (left, right) = ((float)Join(l, _thumpLeft[_thumpAt]), (float)Join(r, _thumpRight[_thumpAt]));
        (_thumpLeft[_thumpAt], _thumpRight[_thumpAt]) = (thumpLeft / _spec.FullScalePa, thumpRight / _spec.FullScalePa);
        if (++_thumpAt == _thumpLeft.Length) _thumpAt = 0;
    }

    /// <summary>Ajoute un coup dans la place que laisse le reste : la somme ne dépasse jamais 1.</summary>
    private static double Join(double sound, double thump)
    {
        double room = Math.Max(1e-3, 1 - Math.Abs(sound));
        return sound + room * Math.Tanh(thump / room);
    }

    private void Follow(in ContactSample step)
    {
        if (step.Attempt != _attempt)
        {
            _attempt = step.Attempt;
            Silence();
        }
        int samples = Math.Max(1, _rate / Math.Max(1, _reader.StepsPerSecond));
        for (int i = 0; i < _tires.Length; i++) _tires[i].Follow(in step.Wheels[i], samples, step.SpeedMps);
        for (int i = 0; i < step.BodyCount; i++)
        {
            ref readonly BodyContactSample contact = ref step.Bodies[i];
            _body.Touch(in contact, MaterialOf(in contact), samples, _reader.StepsPerSecond);
        }
        // Un choc commence au milieu d'un bloc : sa source se place tout de suite, avant son premier échantillon.
        for (int i = 0; i < BodyContactSound.Sources && step.BodyCount > 0; i++) PlaceBody(i);
    }

    private ImpactMaterial MaterialOf(in BodyContactSample contact)
    {
        if (contact.Kind == BodyContactKind.Ground) return ImpactMaterial.Ground;
        ImpactMaterial found = Volatile.Read(ref _materials)?.MaterialAt(contact.PointMeters) ?? ImpactMaterial.None;
        // Poussée venue d'ailleurs loin de tout mur : une autre voiture.
        return found == ImpactMaterial.None && contact.Kind == BodyContactKind.Obstacle ? ImpactMaterial.Concrete : found;
    }
}
