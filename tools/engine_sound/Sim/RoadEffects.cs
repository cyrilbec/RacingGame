using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace EngineSound.Sim;

public enum Ground { Road, Kerb, Grass, Gravel, Sand }

/// <summary>
/// Ce que la route fait à la voiture, commandé à la main : sol sous chaque côté, bosses, freins, eau et pluie. L'état part à la voix de
/// la voiture du jeu ; pneus et chocs sont ceux de <see cref="ContactPlayer"/>.
/// L'interface écrit les réglages, le thread audio appelle le reste.
/// </summary>
public sealed class RoadEffects
{
    private const double Ceiling = .97;
    private readonly RainAudioSynth _rain = new(new RainAudioSpec(), AudioOut.Rate);
    private readonly Random _noise = new(5);
    private double _bump, _duck = 1;

    public volatile Ground Left, Right;
    public double Wet, KerbPitch = .3, KerbHeightMm = 7, BrakeRub = 1, Bumps, Rain, TestKmh, Volume = 1;
    /// <summary>Faux : le moteur joue seul, sans la voiture, ses pneus ni les chocs.</summary>
    public volatile bool Enabled = true;
    /// <summary>Un bruit est commandé, même voiture arrêtée : la vitesse d'essai remplace alors celle de la voiture.</summary>
    private double Speed(double carMps) => Math.Max(carMps, TestKmh / 3.6);

    /// <summary>La voiture telle que le jeu la publie à sa voix : sa physique, et ce que les commandes d'essai y ajoutent.</summary>
    public AudioVehicleState Vehicle(GameCar car, AudioProfile profile)
    {
        DrivelineSample s = car.Sample;
        double speed = Speed(car.Speed), moving = Math.Min(1, speed / 20);
        _bump += (_noise.NextDouble() * 2 - 1 - _bump) * .16;
        // Vibreur et sol meuble font travailler la suspension : panneaux et coups de caisse suivent.
        double rough = Bumps + (Right == Ground.Kerb || Left == Ground.Kerb ? .15 : 0) + (Left > Ground.Kerb || Right > Ground.Kerb ? .4 : 0);
        double shake = Math.Max(car.DamperMps, rough * moving * (.3 + 3.3 * Math.Abs(_bump)));
        double pads = BrakeRub * car.Brake;
        return new AudioVehicleState(0, 0, true, true, s.Running, s.EngineRpm, profile.RedlineRpm, s.Combustion01, Math.Max(0, s.BoostAbsoluteBar - 1), false,
            default, new Vector3((float)speed, 0, 0),
            Wheel(0, pads), Wheel(0, pads), Wheel(car.SpinMps, .7 * pads), Wheel(car.SpinMps, .7 * pads),
            SuspensionSpeedMps: (float)shake, AirSpeedMps: (float)speed, Gear: s.Gear, GearboxInputRpm: s.InputRpm, GearboxTorqueNm: s.ShaftTorqueNm);
    }

    private static AudioWheelState Wheel(double slide, double brake) =>
        new(true, true, default, 0, (float)slide, 0, SurfaceType.TarmacDry) { Brake01 = (float)brake };

    /// <summary>Une fois par tranche : commandes de la pluie.</summary>
    public void BeginBlock(double carMps, bool inside)
    {
        double speed = Speed(carMps);
        _rain.SetRain((float)Rain, (float)speed);
        _rain.SetViewGain(inside ? 1 : 0);
        for (int i = 0; i < 4; i++) _rain.SetWheel(i, (float)(3 * Wet * Math.Min(1, speed / 30)), i % 2 == 0 ? -.6f : .6f, 1);
        _rain.BeginBlock();
    }

    /// <summary>Pluie, sur les deux voies.</summary>
    public (float Left, float Right) Extras()
    {
        _rain.NextSample(out float rl, out float rr);
        return ((float)Volume * rl, (float)Volume * rr);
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
