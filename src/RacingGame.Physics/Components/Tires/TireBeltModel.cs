using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Mode propre de la ceinture : fréquence (Hz) et taux d'amortissement (sans unité, sous-critique).</summary>
internal readonly record struct TireBeltMode(float FrequencyHz, float DampingRatio);

/// <summary>
/// Réglages de la ceinture d'un essieu (clé <c>physicsModel.&lt;essieu&gt;.belt</c>) : parts de la masse non suspendue et de l'inertie de roue
/// portées par la ceinture, et un mode par degré de liberté (absent = ce degré reste rigide).
/// </summary>
internal sealed record TireBeltSpecs(float MassShare, float InertiaShare, TireBeltMode? Rotation, TireBeltMode? Vertical,
    TireBeltMode? Longitudinal, TireBeltMode? Lateral, TireBeltMode? Yaw);

/// <summary>
/// Ceinture du pneu, modèle à anneau rigide (Pacejka, <i>Tyre and Vehicle Dynamics</i>, chap. 9 ; SWIFT). Cinq degrés de liberté par roue :
/// <list type="bullet">
/// <item>rotation relative ceinture/jante (enroulement) : fermée sur la brosse, la vitesse de bande vient de la ceinture et le couple de contact
/// agit sur elle, le couple moteur et le frein sur la jante ; intégrée par la règle du trapèze (Newmark à accélération moyenne), inconditionnellement
/// stable, sans amortissement numérique, la dérivée de l'effort de brosse étant prise implicitement ;</item>
/// <item>vertical, longitudinal, latéral et lacet : transmissibilité du contact au moyeu (ressort et amortisseur de la ceinture, masse prise sur la
/// masse non suspendue), en boucle ouverte, intégrés par la matrice de transition exacte (effort constant sur le pas). L'effort transmis au moyeu
/// est <c>F_contact − m·Δv/dt</c> : l'impulsion totale du pas est celle du contact, la quantité de mouvement de la ceinture est bilantée.</item>
/// </list>
/// Gain statique exactement 1 : au régime établi la ceinture ne transmet que l'effort du contact. La souplesse statique reste celle de la carcasse
/// (la rotation en prend la part <c>α = c_x·r²/k_θ</c>, retirée de la raideur de carcasse de la brosse par <see cref="Configure"/>).
/// </summary>
internal sealed class TireBeltModel
{
    internal const int Vertical = 0, Longitudinal = 1, Lateral = 2, Yaw = 3;
    private const int ModesPerAxle = 4;
    /// <summary>Part maximale de la souplesse de carcasse portée par le ressort ceinture/jante.</summary>
    private const float MaxCarcassShare = .9f;

    private struct Mode
    {
        public bool Present;
        public float Omega, Zeta, Inertia, Stiffness;
        public float P11, P12, P21, P22, G1, G2;
    }

    private struct Rotation
    {
        public bool Present;
        public float RimInertia, BeltInertia, Stiffness, Damping, CarcassRatio;
    }

    private readonly Mode[] _modes = new Mode[2 * ModesPerAxle];
    private readonly Rotation[] _rotation = new Rotation[2];
    private readonly bool[] _axleActive = new bool[2];
    private TireBeltState _state = new();
    // Matrices de transition exactes pour le pas _dt : recalculées si le pas change.
    private float _dt;
    // Tampons réécrits à chaque pas de chaque roue avant toute lecture.
    private readonly float[] _contactLongitudinal = new float[4];
    private readonly float[] _rotationTangent = new float[4];

    internal bool Active(int wheel) => _axleActive[wheel < 2 ? 0 : 1];

    internal bool RotationActive(int wheel) => _rotation[wheel < 2 ? 0 : 1].Present;

    internal bool AnyActive => _axleActive[0] || _axleActive[1];

    /// <summary>Inertie de la jante (kg·m²) : le couple moteur et le frein s'y appliquent.</summary>
    internal float RimInertia(int wheel) => _rotation[wheel < 2 ? 0 : 1].RimInertia;

    /// <summary>
    /// Premier pas d'une roue à ceinture : la ceinture prend la vitesse de la jante (enroulement nul). Une roue lancée avant le premier pas n'a pas
    /// de ceinture à l'arrêt, qui absorberait aussitôt une part de son moment cinétique ; sans effet quand la roue part de zéro.
    /// </summary>
    internal void PrimeRotation(ReadOnlySpan<float> rimSpeeds)
    {
        float[] data = _state.Data;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            int offset = wheel * TireBeltState.Stride;
            if (!_rotation[wheel < 2 ? 0 : 1].Present || data[offset + TireBeltState.RotationPrimed] > 0f) continue;
            data[offset + TireBeltState.RotationPrimed] = 1f;
            data[offset + TireBeltState.BeltSpeed] = rimSpeeds[wheel];
            data[offset + TireBeltState.Windup] = 0f;
        }
    }

    /// <summary>
    /// Vitesse de rotation de la roue pour son moment cinétique (rad/s) : moyenne de la jante et de la ceinture pondérée par leurs inerties, que le
    /// moment gyroscopique multiplie par l'inertie de roue du véhicule. Égale à la vitesse de jante quand la ceinture tourne avec elle.
    /// </summary>
    internal float MomentumSpeed(int wheel, float rimSpeed)
    {
        ref readonly Rotation rotation = ref _rotation[wheel < 2 ? 0 : 1];
        return (rotation.RimInertia * rimSpeed + rotation.BeltInertia * BeltSpeed(wheel)) / (rotation.RimInertia + rotation.BeltInertia);
    }

    internal float BeltSpeed(int wheel) => _state.Data[wheel * TireBeltState.Stride + TireBeltState.BeltSpeed];

    /// <summary>Effort longitudinal du contact (côté ceinture, N) du pas : c'est lui qui freine la ceinture.</summary>
    internal float ContactLongitudinal(int wheel) => _contactLongitudinal[wheel];

    /// <summary>Remet à zéro les tampons du pas d'une roue (pas de contact tant que la roue n'a pas écrit les siens).</summary>
    internal void ClearContact(int wheel) { _contactLongitudinal[wheel] = 0f; _rotationTangent[wheel] = 0f; }

    internal void SetContact(int wheel, float longitudinal, float rotationTangent)
    {
        _contactLongitudinal[wheel] = longitudinal;
        _rotationTangent[wheel] = rotationTangent;
    }

    /// <summary>Facteur appliqué à la raideur de carcasse du patch pour retrouver la raideur totale (série avec le ressort de la ceinture) : 1 − α.</summary>
    internal float CarcassTotalRatio(int wheel) => _rotation[wheel < 2 ? 0 : 1].CarcassRatio;

    /// <summary>
    /// Compose la ceinture de chaque essieu depuis le manifeste. Renvoie, par essieu, le facteur <c>1/(1 − α)</c> par lequel la raideur
    /// longitudinale de carcasse de la brosse est multipliée : la souplesse en série du ressort ceinture/jante et de la brosse redonne la souplesse
    /// statique du manifeste (elle n'est pas comptée deux fois).
    /// </summary>
    internal void Configure(TireBeltState state, in VehicleSpecs specs, out float frontCarcassScale, out float rearCarcassScale)
    {
        _state = state;
        _dt = 0f;
        Array.Clear(_modes);
        Array.Clear(_rotation);
        Array.Clear(_axleActive);
        frontCarcassScale = ConfigureAxle(0, in specs, specs.PhysicsModel!.Front, true);
        rearCarcassScale = ConfigureAxle(1, in specs, specs.PhysicsModel!.Rear, false);
    }

    /// <summary>Aucune ceinture (adversaire au calcul léger) : tous les chemins de la ceinture restent inactifs.</summary>
    internal void Disable(TireBeltState state)
    {
        _state = state;
        _dt = 0f;
        Array.Clear(_modes);
        Array.Clear(_rotation);
        Array.Clear(_axleActive);
    }

    private float ConfigureAxle(int axle, in VehicleSpecs specs, PhysicsModelAxleSpecs model, bool front)
    {
        if (model.Belt is not { } belt) return 1f;
        // Un manifeste réel porte toujours unsprungWheel (le chargeur l'exige dès qu'un bloc physicsModel existe). Une fiche sans roue non suspendue est
        // un solide unique construit par un essai (collisions) : pas de masse de ceinture à prélever, la ceinture reste inactive.
        if (specs.GetUnsprungWheel(front) is not { } unsprungWheel) return 1f;
        float unsprung = unsprungWheel.MassKg;
        float wheelInertia = specs.GetTireModel(front).InertiaKgM2;
        if (!(unsprung > 0f) || !(wheelInertia > 0f))
            throw new ArgumentException("physicsModel.belt exige une masse non suspendue et une inertie de roue.");
        float mass = belt.MassShare * unsprung;
        float beltInertia = belt.InertiaShare * wheelInertia;
        _axleActive[axle] = true;
        SetMode(axle, Vertical, belt.Vertical, mass);
        SetMode(axle, Longitudinal, belt.Longitudinal, mass);
        SetMode(axle, Lateral, belt.Lateral, mass);
        // Lacet : anneau mince tournant autour d'un diamètre, inertie moitié de celle de son axe.
        SetMode(axle, Yaw, belt.Yaw, .5f * beltInertia);
        if (belt.Rotation is not { } rotation) return 1f;
        float rimInertia = wheelInertia - beltInertia;
        float reduced = rimInertia * beltInertia / wheelInertia;
        float omega = 2f * MathF.PI * rotation.FrequencyHz;
        float stiffness = reduced * omega * omega;
        float radius = specs.WheelRadius(front);
        float share = model.CarcassLongitudinalStiffnessNPerM * radius * radius / stiffness;
        if (!(share < MaxCarcassShare))
            throw new ArgumentException($"physicsModel.belt.rotation : fréquence {rotation.FrequencyHz} Hz trop basse, le ressort ceinture/jante " +
                $"serait plus souple que la carcasse longitudinale du manifeste (part {share:0.00} ≥ {MaxCarcassShare}).");
        _rotation[axle] = new Rotation
        {
            Present = true, RimInertia = rimInertia, BeltInertia = beltInertia, Stiffness = stiffness,
            Damping = 2f * rotation.DampingRatio * reduced * omega, CarcassRatio = 1f - share
        };
        return 1f / (1f - share);
    }

    private void SetMode(int axle, int mode, TireBeltMode? spec, float inertia)
    {
        if (spec is not { } m) return;
        float omega = 2f * MathF.PI * m.FrequencyHz;
        _modes[axle * ModesPerAxle + mode] = new Mode
        {
            Present = true, Omega = omega, Zeta = m.DampingRatio, Inertia = inertia, Stiffness = inertia * omega * omega
        };
    }

    /// <summary>Matrice de transition exacte de chaque mode pour un pas de <paramref name="dt"/> : <c>x⁺ = Φ·x + Γ·F</c>, <c>Γ = (I − Φ)·[1/k, 0]ᵀ</c>.</summary>
    private void Prepare(float dt)
    {
        if (dt == _dt) return;
        _dt = dt;
        for (int i = 0; i < _modes.Length; i++)
        {
            ref Mode m = ref _modes[i];
            if (!m.Present) continue;
            double omega = m.Omega, zeta = m.Zeta, damped = omega * Math.Sqrt(1d - zeta * zeta);
            double decay = Math.Exp(-zeta * omega * dt), sin = Math.Sin(damped * dt), cos = Math.Cos(damped * dt);
            double ratio = zeta * omega / damped;
            m.P11 = (float)(decay * (cos + ratio * sin));
            m.P12 = (float)(decay * sin / damped);
            m.P21 = (float)(-decay * omega * omega / damped * sin);
            m.P22 = (float)(decay * (cos - ratio * sin));
            m.G1 = (1f - m.P11) / m.Stiffness;
            m.G2 = -m.P21 / m.Stiffness;
        }
    }

    /// <summary>
    /// Transmet au moyeu les efforts du contact d'une roue. Entrées : charge normale, efforts longitudinal et latéral (N) et moment de lacet (N·m) du
    /// contact ; sorties : correction à ajouter à chacun pour obtenir l'effort reçu par le moyeu (<c>−m·Δv/dt</c>, nulle au régime établi).
    /// </summary>
    internal void Transmit(int wheel, float dt, float normalLoad, float longitudinal, float lateral, float moment,
        out float normalDelta, out float longitudinalDelta, out float lateralDelta, out float momentDelta)
    {
        Prepare(dt);
        int axle = wheel < 2 ? 0 : 1;
        float[] data = _state.Data;
        int offset = wheel * TireBeltState.Stride;
        bool primed = data[offset + TireBeltState.Primed] > 0f;
        normalDelta = Step(data, offset, in _modes[axle * ModesPerAxle + Vertical], Vertical, normalLoad, primed, dt);
        longitudinalDelta = Step(data, offset, in _modes[axle * ModesPerAxle + Longitudinal], Longitudinal, longitudinal, primed, dt);
        lateralDelta = Step(data, offset, in _modes[axle * ModesPerAxle + Lateral], Lateral, lateral, primed, dt);
        momentDelta = Step(data, offset, in _modes[axle * ModesPerAxle + Yaw], Yaw, moment, primed, dt);
        data[offset + TireBeltState.Primed] = 1f;
    }

    private static float Step(float[] data, int offset, in Mode m, int mode, float force, bool primed, float dt)
    {
        if (!m.Present) return 0f;
        if (!float.IsFinite(force)) force = 0f;
        int index = offset + TireBeltState.FirstMode + 2 * mode;
        float u = data[index], v = data[index + 1];
        if (!primed) { u = force / m.Stiffness; v = 0f; }
        float nextU = m.P11 * u + m.P12 * v + m.G1 * force;
        float nextV = m.P21 * u + m.P22 * v + m.G2 * force;
        data[index] = nextU;
        data[index + 1] = nextV;
        return -m.Inertia * (nextV - v) / dt;
    }

    /// <summary>Perte de contact : les modes de translation et de lacet sont relâchés (énergie dissipée, jamais créée) ; la rotation continue.</summary>
    internal void Release(int wheel)
    {
        float[] data = _state.Data;
        int offset = wheel * TireBeltState.Stride;
        for (int i = TireBeltState.FirstMode; i <= TireBeltState.Primed; i++) data[offset + i] = 0f;
    }

    /// <summary>
    /// Pas libre de la rotation (règle du trapèze) : couple moteur sur la jante, couple de contact sur la ceinture, ressort et amortisseur entre les
    /// deux, dérivée implicite de l'effort de brosse (<paramref name="tangent"/>, N·m·s/rad). Frein et résistance au roulement sont retranchés
    /// ensuite de la jante par l'appelant.
    /// </summary>
    internal void SolveRotation(int wheel, float rimSpeed, float driveTorque, float beltResistance, float dt, out float rimNext, out float beltNext)
    {
        ref readonly Rotation rotation = ref _rotation[wheel < 2 ? 0 : 1];
        float[] data = _state.Data;
        int offset = wheel * TireBeltState.Stride;
        float windup = data[offset + TireBeltState.Windup], beltSpeed = data[offset + TireBeltState.BeltSpeed];
        float h = .5f * dt, relative = rimSpeed - beltSpeed;
        float k = rotation.Stiffness, c = rotation.Damping;
        float springTorque = k * windup + c * relative, a = k * h + c;
        float beltGain = h / rotation.BeltInertia / (1f + h * _rotationTangent[wheel] / rotation.BeltInertia);
        float rimGain = h / rotation.RimInertia;
        float p = (2f * springTorque + 2f * k * h * relative + 2f * a * (rimGain * driveTorque + beltGain * beltResistance)) /
            (1f + a * (rimGain + beltGain));
        beltNext = beltSpeed + beltGain * (p - 2f * beltResistance);
        rimNext = rimSpeed + rimGain * (2f * driveTorque - p);
    }

    /// <summary>Enroulement du pas depuis les vitesses finales de la jante et de la ceinture (après frein et plafond).</summary>
    internal float NextWindup(int wheel, float rimSpeed, float rimNext, float beltNext, float dt)
    {
        int offset = wheel * TireBeltState.Stride;
        float windup = _state.Data[offset + TireBeltState.Windup], beltSpeed = _state.Data[offset + TireBeltState.BeltSpeed];
        return Math.Clamp(windup + .5f * dt * (rimSpeed - beltSpeed + rimNext - beltNext), -1f, 1f);
    }

    internal void CommitRotation(int wheel, float windup, float beltSpeed)
    {
        int offset = wheel * TireBeltState.Stride;
        _state.Data[offset + TireBeltState.Windup] = windup;
        _state.Data[offset + TireBeltState.BeltSpeed] = beltSpeed;
    }
}
