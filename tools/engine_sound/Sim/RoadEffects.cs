using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace EngineSound.Sim;

public enum Ground { Road, Kerb, Grass, Gravel, Sand }

/// <summary>
/// Ce que la route et les chocs font entendre, commandé à la main : sol sous chaque côté, glisse, roues bloquées, méplat, freins,
/// chocs, raclement, pluie. L'état des roues part à la voix de la voiture du jeu ; chocs, raclement et pluie ont les synthèses du jeu.
/// L'interface écrit les réglages, le thread audio appelle le reste.
/// </summary>
public sealed class RoadEffects
{
    /// <summary>Chocs proposés, dans l'ordre des touches 1 à 7.</summary>
    public static readonly (string Name, ImpactCause Cause, ImpactMaterial Material)[] Impacts =
    [
        ("mur de béton", ImpactCause.Body, ImpactMaterial.Concrete), ("glissière", ImpactCause.Body, ImpactMaterial.Armco), ("pile de pneus", ImpactCause.Body, ImpactMaterial.Tyres),
        ("grillage", ImpactCause.Body, ImpactMaterial.Fence), ("plancher au sol", ImpactCause.Ground, ImpactMaterial.Ground), ("réception de saut", ImpactCause.Landing, ImpactMaterial.None),
        ("coup de vibreur", ImpactCause.KerbStrike, ImpactMaterial.None)
    ];

    private const float ImpactLevel = 1.4f, ScrapeLevel = 1f;
    private const double Ceiling = .97;
    private readonly ImpactSynth _impacts = new(AudioOut.Rate);
    private readonly ScrapeSynth _scrape = new(AudioOut.Rate);
    private readonly RainAudioSynth _rain = new(new RainAudioSpec(), AudioOut.Rate);
    private readonly Random _noise = new(5);
    private double _bump, _duck = 1;
    private uint _seed = 1;

    /// <summary>Tenu au clavier : vibreur sous les roues droites, voiture en glisse, roues bloquées, carrosserie qui racle.</summary>
    public volatile bool KerbHeld, SkidHeld, LockHeld, ScrapeHeld;
    public volatile Ground Left, Right;
    public double Slide, Wet, FlatSpotMm, KerbPitch = .3, KerbHeightMm = 7, BrakeRub = 1, Bumps, Rain, Strength = .7, TestKmh, Volume = 1;
    /// <summary>Faux : le moteur joue seul, sans la voiture, ses pneus ni les chocs.</summary>
    public volatile bool Enabled = true;
    /// <summary>Vrai : les sons de contact calculés remplacent ceux des pneus et de la carrosserie ; les commandes de glisse sont alors sans effet.</summary>
    public volatile bool Computed;

    public void Strike(int index)
    {
        if ((uint)index >= Impacts.Length) return;
        var (_, cause, material) = Impacts[index];
        _impacts.TryEnqueue(new ImpactTrigger(cause, material, (float)Strength, ImpactLevel, _seed++));
    }

    /// <summary>Un bruit est commandé, même voiture arrêtée : la vitesse d'essai remplace alors celle de la voiture.</summary>
    private double Speed(double carMps) => Math.Max(carMps, TestKmh / 3.6);

    /// <summary>La voiture telle que le jeu la publie à sa voix : sa physique, et ce que les commandes d'essai y ajoutent.</summary>
    public AudioVehicleState Vehicle(GameCar car, AudioProfile profile)
    {
        DrivelineSample s = car.Sample;
        double speed = Speed(car.Speed), moving = Math.Min(1, speed / 20);
        _bump += (_noise.NextDouble() * 2 - 1 - _bump) * .16;
        double slide = Computed ? 0 : Math.Max(Slide, SkidHeld ? 7 : 0) * Math.Min(1, speed / 8);
        if (LockHeld && !Computed) slide = speed;
        // Vibreur et sol meuble font travailler la suspension : panneaux et coups de caisse suivent.
        double rough = Bumps + (Right == Ground.Kerb || Left == Ground.Kerb || KerbHeld ? .15 : 0) + (Left > Ground.Kerb || Right > Ground.Kerb ? .4 : 0);
        double shake = Math.Max(car.DamperMps, rough * moving * (.3 + 3.3 * Math.Abs(_bump)));
        double pads = BrakeRub * (LockHeld ? 1 : car.Brake);
        Ground right = KerbHeld ? Ground.Kerb : Right;
        return new AudioVehicleState(0, 0, true, true, s.Running, s.EngineRpm, profile.RedlineRpm, s.Combustion01, Math.Max(0, s.BoostAbsoluteBar - 1), false,
            default, new Vector3((float)speed, 0, 0),
            Wheel(profile, Left, slide, speed, pads), Wheel(profile, right, slide, speed, pads),
            Wheel(profile, Left, slide * .8 + car.SpinMps, speed, .7 * pads), Wheel(profile, right, slide * .8 + car.SpinMps, speed, .7 * pads),
            SuspensionSpeedMps: (float)shake, AirSpeedMps: (float)speed, Gear: s.Gear, GearboxInputRpm: s.InputRpm, GearboxTorqueNm: s.ShaftTorqueNm);
    }

    private AudioWheelState Wheel(AudioProfile profile, Ground ground, double slide, double speed, double brake)
    {
        Vector4 dry = new(ground == Ground.Road ? 1 : 0, 0, ground == Ground.Grass ? 1 : 0, ground == Ground.Gravel ? 1 : 0);
        Vector3 other = new(ground == Ground.Sand ? 1 : 0, 0, ground == Ground.Kerb ? 1 : 0);
        // Pneu calculé : l'ancien se tait, le frein reste.
        return new AudioWheelState(true, !Computed, default, slide > 0 ? profile.TireSqueal.FullSaturation : 0, (float)slide,
            speed + slide > .5 ? profile.TireReferenceLoadNewtons : 0, SurfaceType.TarmacDry, dry, other, (float)Wet * AudioWheelState.FullyWetDepthMeters)
        {
            Brake01 = (float)brake, FlatSpotDepthMeters = (float)(FlatSpotMm / 1000), KerbPitchMeters = (float)KerbPitch, KerbHeightMeters = (float)(KerbHeightMm / 1000)
        };
    }

    /// <summary>Une fois par tranche : commandes des chocs, du raclement et de la pluie.</summary>
    public void BeginBlock(double carMps, bool inside)
    {
        double speed = Speed(carMps);
        _impacts.Interior01 = _scrape.Interior01 = inside ? 1 : 0;
        _scrape.SetTarget(ScrapeHeld && !Computed, (float)Math.Max(speed, 4), 4000, ImpactMaterial.Armco, ScrapeLevel);
        _rain.SetRain((float)Rain, (float)speed);
        _rain.SetViewGain(inside ? 1 : 0);
        for (int i = 0; i < 4; i++) _rain.SetWheel(i, (float)(3 * Wet * Math.Min(1, speed / 30)), i % 2 == 0 ? -.6f : .6f, 1);
        _impacts.BeginBlock();
        _scrape.BeginBlock();
        _rain.BeginBlock();
    }

    /// <summary>Chocs, raclement et pluie, sur les deux voies.</summary>
    public (float Left, float Right) Extras()
    {
        _impacts.NextSample(out float il, out float ir);
        _scrape.NextSample(out float sl, out float sr);
        _rain.NextSample(out float rl, out float rr);
        return ((float)Volume * (il + sl + rl), (float)Volume * (ir + sr + rr));
    }

    /// <summary>Somme exacte tant qu'elle tient ; au-delà, un limiteur baisse le tout puis revient. Rien d'ajouté : l'échantillon d'origine.</summary>
    public void Join(ref float left, ref float right, double addedLeft, double addedRight)
    {
        bool quiet = Math.Abs(addedLeft) < 1e-7 && Math.Abs(addedRight) < 1e-7;
        if (quiet && _duck <= 1) return;
        double l = left + addedLeft, r = right + addedRight, need = quiet ? 1 : Math.Max(1, Math.Max(Math.Abs(l), Math.Abs(r)) / Ceiling);
        _duck = need > _duck ? need : _duck + (need - _duck) * 6 / AudioOut.Rate;
        if (need <= 1 && _duck < 1.0005) _duck = 1;
        (left, right) = ((float)(l / _duck), (float)(r / _duck));
    }
}
