using System.Numerics;

namespace RacingGame.Audio;

/// <summary>
/// Où sont la voiture et l'auditeur. <paramref name="Car"/> : milieu des essieux, au sol ; <paramref name="Right"/> : droite de
/// l'auditeur, <paramref name="Facing"/> : où il regarde. Les murs sont vus de la voiture.
/// </summary>
public readonly record struct ContactListener(Vector3 Car, Vector3 Forward, Vector3 Up, Vector3 Ear, Vector3 Right, Vector3 Facing, AudioSurroundings Walls)
{
    /// <summary>Six mètres derrière la voiture, sans mur.</summary>
    public static ContactListener Behind => new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, new(-6, 0, 1.5f), -Vector3.UnitY, Vector3.UnitX, default);
}

/// <summary>
/// Place chaque source de contact autour de l'auditeur : trajet direct, murs, toit et reflet du sol. <see cref="Move"/> vient du
/// thread principal, le reste du seul thread de rendu ; sans verrou ni allocation.
/// </summary>
internal sealed class ContactPlaces
{
    private const int Paths = SpatialModel.Paths + 1, GroundPath = SpatialModel.Paths, Fields = 24;
    /// <summary>Écart entre les deux points d'écoute (m) : un son de côté arrive à l'un avant l'autre.</summary>
    private const double EarsMeters = .2;
    /// <summary>Part du son que la caisse cache quand l'auditeur est de l'autre côté de la voiture (estimation).</summary>
    private const float Shadow = .5f;
    /// <summary>Le bitume renvoie presque tout, un peu moins les aigus (estimation).</summary>
    private const float GroundGain = .8f, GroundBright = .9f;

    private readonly SpatialSource[] _sources;
    private readonly int[] _silent, _bits = new int[Fields];
    private readonly int _asleep;
    private ContactListener _now;

    public ContactPlaces(int rate, int count)
    {
        _sources = new SpatialSource[count];
        for (int i = 0; i < count; i++) _sources[i] = new SpatialSource(rate, Paths, EarsMeters);
        _silent = new int[count];
        // Au-delà, la ligne à retard ne contient plus que du silence.
        _asleep = (int)((SpatialSource.MaxDistanceMeters / SpatialSource.SoundSpeed + .1) * rate);
        Array.Fill(_silent, _asleep);
        Move(ContactListener.Behind);
        Refresh();
    }

    public void Move(in ContactListener l)
    {
        Write(0, l.Car);
        Write(3, l.Forward);
        Write(6, l.Up);
        Write(9, l.Ear);
        Write(12, l.Right);
        Write(15, new Vector3(l.Walls.LeftMeters, l.Walls.Left01, l.Walls.RightMeters));
        Write(18, new Vector3(l.Walls.Right01, l.Walls.RoofMeters, l.Walls.Roof01));
        Write(21, l.Facing);
    }

    /// <summary>Début d'un bloc : prend la dernière position publiée.</summary>
    public void Refresh()
    {
        Vector3 a = Read(15), b = Read(18), car = Read(0), forward = Unit(Read(3), Vector3.UnitX), up = Unit(Read(6), Vector3.UnitZ), ear = Read(9);
        // Auditeur passé derrière un mur : ce mur ne lui renvoie rien.
        float side = Vector3.Dot(ear - car, Vector3.Cross(up, forward));
        AudioSurroundings walls = new(a.X, side < a.X ? a.Y : 0, a.Z, -side < a.Z ? b.X : 0, b.Y, b.Z);
        _now = new ContactListener(car, forward, up, ear, Unit(Read(12), -Vector3.UnitY), Unit(Read(21), Vector3.UnitX), walls);
        Head = Local(ear - car);
        HeadRight = Local(_now.Right);
        HeadFacing = Local(_now.Facing);
    }

    /// <summary>Tête de l'auditeur dans le repère de la voiture : place, droite et regard.</summary>
    public Vector3 Head { get; private set; }
    public Vector3 HeadRight { get; private set; }
    public Vector3 HeadFacing { get; private set; }

    private Vector3 Local(Vector3 v) => new(Vector3.Dot(v, _now.Forward), Vector3.Dot(v, Vector3.Cross(_now.Up, _now.Forward)), Vector3.Dot(v, _now.Up));

    public bool Headphones
    {
        get => _sources[0].Headphones;
        set { foreach (SpatialSource source in _sources) source.Headphones = value; }
    }

    public void Clear()
    {
        for (int i = 0; i < _sources.Length; i++)
        {
            if (Asleep(i)) continue;
            _sources[i].Clear();
            _silent[i] = _asleep;
        }
    }

    /// <summary>
    /// Place une source, donnée dans le repère de la voiture (avant, gauche, haut). <paramref name="snap"/> : elle vient d'apparaître
    /// là, sans y avoir glissé. <paramref name="ground"/> : elle est au-dessus du sol, qui en renvoie une image.
    /// </summary>
    public void Set(int index, Vector3 local, bool ground, bool snap)
    {
        Span<SoundPath> paths = stackalloc SoundPath[Paths];
        AudioSurroundings walls = _now.Walls;
        Vector3 left = Vector3.Cross(_now.Up, _now.Forward), flat = _now.Car + _now.Forward * local.X + left * local.Y, at = flat + _now.Up * local.Z;
        // La caisse est entre la source et l'auditeur placé en face ; au milieu de la voiture, elle ne cache rien.
        Vector3 inward = -(_now.Forward * local.X + left * local.Y);
        float reach = inward.Length(), shadow = Shadow * Math.Min(1, reach);
        inward = reach > 1e-3f ? inward / reach : Vector3.Zero;
        SpatialModel.Fill(paths, at, _now.Car, _now.Ear, _now.Right, _now.Forward, in walls, 0, 1, _now.Facing);
        paths[0] = SpatialModel.Direct(at, _now.Ear, _now.Right, inward, shadow, _now.Facing);
        SoundPath below = ground ? SpatialModel.Direct(flat - _now.Up * local.Z, _now.Ear, _now.Right, inward, shadow, _now.Facing) : default;
        paths[GroundPath] = below with { Gain = below.Gain * GroundGain, Bright01 = below.Bright01 * GroundBright };
        for (int i = 0; i < Paths; i++) _sources[index].Set(i, in paths[i]);
        if (snap) _sources[index].Snap();
    }

    /// <summary>Vrai si la source ne joue plus rien : elle peut réapparaître ailleurs sans que cela s'entende.</summary>
    public bool Asleep(int index) => _silent[index] >= _asleep;

    /// <summary>Ajoute un échantillon de la source : tout le son, ou les seuls échos des murs et du toit.</summary>
    public void Add(int index, double x, bool echoesOnly, ref double left, ref double right)
    {
        if (x != 0)
        {
            if (_silent[index] >= _asleep) _sources[index].Snap();
            _silent[index] = 0;
        }
        else if (_silent[index] >= _asleep) return;
        else _silent[index]++;
        _sources[index].Next(x, 0, echoesOnly ? 0 : 1, 1, out double l, out double r);
        left += l;
        right += r;
    }

    private static Vector3 Unit(Vector3 v, Vector3 otherwise)
    {
        float length = v.Length();
        return length > 1e-3f && float.IsFinite(length) ? v / length : otherwise;
    }

    private void Write(int at, Vector3 v)
    {
        for (int i = 0; i < 3; i++) Volatile.Write(ref _bits[at + i], BitConverter.SingleToInt32Bits(float.IsFinite(v[i]) ? v[i] : 0f));
    }

    private Vector3 Read(int at) => new(One(at), One(at + 1), One(at + 2));
    private float One(int at) => BitConverter.Int32BitsToSingle(Volatile.Read(ref _bits[at]));
}
