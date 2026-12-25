using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Sons de contact calculés : pneus et carrosserie suivent pas à pas les efforts de la physique (<see cref="ContactQueue"/>). Rien
/// n'est enregistré ni déclenché par un événement. <see cref="Attach"/>, <see cref="SetPath"/> et les autres réglages viennent du
/// thread principal, le reste du seul thread de rendu ; sans verrou ni allocation.
/// </summary>
public sealed class ContactVoice
{
    private readonly int _rate;
    private readonly ContactSoundSpec _spec;
    private readonly StepReader<ContactSample> _reader;
    private readonly TireContactSound[] _tires = new TireContactSound[WheelContactSamples.Count];
    private readonly BodyContactSound _body;
    private readonly SpatialSource _place;
    private readonly double _viewAlpha, _fall;
    private EngineBiquad _muffleLeft, _muffleRight;
    private IImpactMaterialLookup? _materials;
    private long _attempt;
    private double _view, _loud = 1;
    private int _viewBits, _reset;

    /// <param name="structureShare">Part des secousses de roue jouée dans l'habitacle : réduite quand la vibration de caisse les joue déjà.</param>
    public ContactVoice(ContactAcoustics car, ContactSoundSpec spec, int outputRateHz, double structureShare = 1)
    {
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(spec);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        (_rate, _spec, StructureShare) = (outputRateHz, spec, structureShare);
        _reader = new StepReader<ContactSample>(outputRateHz);
        for (int i = 0; i < _tires.Length; i++) _tires[i] = new TireContactSound(outputRateHz, i, i < 2 ? car.Front : car.Rear, spec);
        _body = new BodyContactSound(outputRateHz, car.Body, spec);
        _place = new SpatialSource(outputRateHz, 1);
        _place.Set(0, new SoundPath(6, 1, 0, 1));
        _viewAlpha = 1 - Math.Exp(-1 / (.04 * outputRateHz));
        _fall = 1 - Math.Exp(-1 / (.15 * outputRateHz));
        _muffleLeft.LowPass(1300, .6, outputRateHz);
        _muffleRight.LowPass(1300, .6, outputRateHz);
    }

    private double StructureShare { get; }

    public void Attach(ContactQueue? queue) => _reader.Attach(queue);

    /// <summary>Matériau de l'obstacle sous un point du circuit ; nul : du béton. Lu par le thread de rendu.</summary>
    public void SetMaterials(IImpactMaterialLookup? materials) => Volatile.Write(ref _materials, materials);

    /// <summary>Vue intérieure, de 0 à 1.</summary>
    public void SetInteriorView(float view01) => Volatile.Write(ref _viewBits, BitConverter.SingleToInt32Bits(float.IsFinite(view01) ? Math.Clamp(view01, 0f, 1f) : 0f));

    public void SetPath(in SoundPath path) => _place.Set(0, in path);

    public void Reset() => Volatile.Write(ref _reset, 1);

    public void BeginBlock(int frames)
    {
        bool cleared = Interlocked.Exchange(ref _reset, 0) == 1;
        if (_reader.BeginBlock(frames) || cleared) Silence();
    }

    private void Silence()
    {
        foreach (TireContactSound tire in _tires) tire.Clear();
        _body.Clear();
        _place.Clear();
        _loud = 1;
    }

    public void NextSample(out float left, out float right)
    {
        _reader.Tick();
        while (_reader.TryTake(out ContactSample step)) Follow(in step);
        // Physique arrêtée : les pneus se taisent au lieu de tenir leur dernier état.
        if (!_reader.Live) { left = right = 0; return; }

        double fl = _tires[0].Step(), fr = _tires[1].Step(), rl = _tires[2].Step(), rr = _tires[3].Step(), body = _body.Step();
        double outside = fl + fr + rl + rr + body;
        // Dedans, la coque arrête l'aigu ; ce qui passe par les fixations et la structure arrive entier.
        double side = .35 * _body.Side, shocks = .0009 * StructureShare;
        double airLeft = fl + .8 * rl + .25 * (fr + rr) + body * (1 + side), airRight = fr + .8 * rr + .25 * (fl + rl) + body * (1 - side);
        double cabinLeft = .55 * _muffleLeft.Process(airLeft) + .14 * airLeft + 1.2 * _body.Structure + shocks * (_tires[0].Structure + _tires[2].Structure);
        double cabinRight = .55 * _muffleRight.Process(airRight) + .14 * airRight + 1.2 * _body.Structure + shocks * (_tires[1].Structure + _tires[3].Structure);

        _view += (BitConverter.Int32BitsToSingle(Volatile.Read(ref _viewBits)) - _view) * _viewAlpha;
        _place.Next(outside, 0, 1 - _view, 0, out double l, out double r);
        double scale = 1 / _spec.FullScalePa;
        (l, r) = ((l + cabinLeft * _view) * scale, (r + cabinRight * _view) * scale);
        // Un choc dépasse de 30 dB les pneus : comme l'oreille, on tasse ce qui dépasse l'échelle, puis on relâche lentement.
        double peak = Math.Max(Math.Abs(l), Math.Abs(r)), need = peak > .5 ? Math.Pow(peak / .5, .7) : 1;
        _loud = need > _loud ? _loud + (need - _loud) * .25 : _loud + (need - _loud) * _fall;
        left = (float)Math.Tanh(l / _loud);
        right = (float)Math.Tanh(r / _loud);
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
    }

    private ImpactMaterial MaterialOf(in BodyContactSample contact)
    {
        if (contact.Kind == BodyContactKind.Ground) return ImpactMaterial.Ground;
        ImpactMaterial found = Volatile.Read(ref _materials)?.MaterialAt(contact.PointMeters) ?? ImpactMaterial.None;
        // Poussée venue d'ailleurs loin de tout mur : une autre voiture.
        return found == ImpactMaterial.None && contact.Kind == BodyContactKind.Obstacle ? ImpactMaterial.Concrete : found;
    }
}
