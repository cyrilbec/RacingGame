using System.Numerics;
using RacingGame.Audio;
using RacingGame.Session;

namespace EngineSound.Sim;

public enum Ground { Road, Kerb, Grass, Gravel, Sand }

/// <summary>
/// Ce que la route et les chocs font entendre, commandé à la main : sol sous chaque côté, glisse, roues bloquées, méplat, freins,
/// chocs, raclement, pluie. Mêmes synthèses que dans le jeu. L'interface écrit les réglages, le thread audio appelle le reste.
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
    private const double MicLevel = 2.4, Ceiling = .97;
    private readonly ImpactSynth _impacts = new(LoopSet.Rate);
    private readonly ScrapeSynth _scrape = new(LoopSet.Rate);
    private readonly RainAudioSynth _rain = new(new RainAudioSpec(), LoopSet.Rate);
    private readonly SpatialSource _place = new(LoopSet.Rate, 1);
    private readonly Reverb _tunnelL = new(LoopSet.Rate, [61.3, 79.9, 97.1, 113.7], .86, .3), _tunnelR = new(LoopSet.Rate, [67.9, 83.3, 101.9, 121.3], .86, .3);
    private readonly CarSoundCore _contact;
    private EngineNoise _noise = new(5);
    private double _bump, _view = 1, _wet, _duck = 1;
    private uint _seed = 1;
    private CarSoundState _car;

    /// <summary>Tenu au clavier : vibreur sous les roues droites, voiture en glisse, roues bloquées, carrosserie qui racle.</summary>
    public volatile bool KerbHeld, SkidHeld, LockHeld, ScrapeHeld;
    public volatile Ground Left, Right;
    public double Slide, Wet, FlatSpotMm, KerbPitch = .3, KerbHeightMm = 7, BrakeRub = 1, Bumps = .2, Rain, Strength = .7, TestKmh, Volume = 1;
    /// <summary>Faux : la voiture de référence joue seule, comme sur le site.</summary>
    public volatile bool Enabled = true;

    public RoadEffects()
    {
        // Voiture de référence : elle a déjà sa boîte, son vent et son roulement.
        Contact = new CarSynthSpec { GearWhine = 0, FinalWhine = 0, GearRattle = 0, ShiftLevel = 0, ShiftAir = 0, Roll = 0, Wind = 0, Whistle = 0, Squeal = 1.4, Scrub = 1.2 };
        _contact = new CarSoundCore(Contact, new GearboxRatios([1], 3, 1), LoopSet.Rate);
        _place.Set(0, new SoundPath(6, 1, 0, 1));
    }

    /// <summary>Niveaux des bruits de contact ajoutés à la voiture de référence.</summary>
    public CarSynthSpec Contact { get; }

    public void Strike(int index)
    {
        if ((uint)index >= Impacts.Length) return;
        var (_, cause, material) = Impacts[index];
        _impacts.TryEnqueue(new ImpactTrigger(cause, material, (float)Strength, ImpactLevel, _seed++));
    }

    /// <summary>Un bruit est commandé, même voiture arrêtée : la vitesse d'essai remplace alors celle de la voiture.</summary>
    private double Speed(double carMps) => Math.Max(carMps, TestKmh / 3.6);

    /// <summary>Roues, caisse et route à cet instant ; <paramref name="spinMps"/> : patinage des roues arrière.</summary>
    public void Fill(ref CarSoundState c, double carMps, double spinMps, double brake)
    {
        double speed = Speed(carMps), moving = Math.Min(1, speed / 20);
        _bump += (_noise.Next() - _bump) * 60.0 / LoopSet.Rate;
        double slide = Math.Max(Slide, SkidHeld ? 7 : 0) * Math.Min(1, speed / 8);
        if (LockHeld) slide = speed;
        c.SpeedMps = c.AirMps = speed;
        // Vibreur et sol meuble font travailler la suspension : panneaux et coups de caisse suivent.
        double rough = Bumps + (Right == Ground.Kerb || Left == Ground.Kerb || KerbHeld ? .15 : 0) + (Left > Ground.Kerb || Right > Ground.Kerb ? .4 : 0);
        c.ShakeMps = rough * moving * (.3 + 40 * Math.Abs(_bump));
        double pads = BrakeRub * (LockHeld ? 1 : brake);
        c.FrontLeft = Tire(Left, slide, speed, pads);
        c.FrontRight = Tire(KerbHeld ? Ground.Kerb : Right, slide, speed, pads);
        c.RearLeft = Tire(Left, slide * .8 + spinMps, speed, .7 * pads);
        c.RearRight = Tire(KerbHeld ? Ground.Kerb : Right, slide * .8 + spinMps, speed, .7 * pads);
    }

    private TireSoundState Tire(Ground ground, double slide, double speed, double brake) => new(Math.Clamp((slide - 1.5) / 6.5, 0, 1), slide, speed + slide > .5 ? 1 : 0, ground <= Ground.Kerb ? 1 : 0, Wet)
    {
        Kerb01 = ground == Ground.Kerb ? 1 : 0, KerbPitchMeters = KerbPitch, KerbHeightMeters = KerbHeightMm / 1000,
        Grass01 = ground == Ground.Grass ? 1 : 0, Gravel01 = ground == Ground.Gravel ? 1 : 0, Sand01 = ground == Ground.Sand ? 1 : 0,
        Brake01 = brake, FlatSpotMm = FlatSpotMm
    };

    /// <summary>Une fois par tampon : commandes des chocs, du raclement et de la pluie.</summary>
    public void BeginBlock(double carMps, bool inside)
    {
        double speed = Speed(carMps);
        _impacts.Interior01 = _scrape.Interior01 = inside ? 1 : 0;
        _scrape.SetTarget(ScrapeHeld, (float)Math.Max(speed, 4), 4000, ImpactMaterial.Armco, ScrapeLevel);
        _rain.SetRain((float)Rain, (float)speed);
        _rain.SetViewGain(inside ? 1 : 0);
        for (int i = 0; i < 4; i++) _rain.SetWheel(i, (float)(3 * Wet * Math.Min(1, speed / 30)), i % 2 == 0 ? -.6f : .6f, 1);
        _impacts.BeginBlock();
        _scrape.BeginBlock();
        _rain.BeginBlock();
    }

    /// <summary>Chocs, raclement et pluie, sur les deux voies.</summary>
    public (double Left, double Right) Extras()
    {
        _impacts.NextSample(out float il, out float ir);
        _scrape.NextSample(out float sl, out float sr);
        _rain.NextSample(out float rl, out float rr);
        return (Volume * (il + sl + rl), Volume * (ir + sr + rr));
    }

    /// <summary>Ajoute au son de la voiture de référence ce que font ses pneus, ses freins et les chocs. Sans bruit commandé, le son reste celui du site.</summary>
    public void Mix(float[] buffer, in SimulatorState s, PipeEngineSpec car, double spinMps, Vector3 place, Vector3 heading)
    {
        bool inside = car.Scene == PipeScene.Onboard;
        BeginBlock(s.Speed, inside);
        if (!inside) _place.Set(0, SpatialModel.Direct(place, new Vector3(0, (float)PipeEngine.MicDistance, 1.5f), Vector3.UnitX, heading, 0));
        for (int i = 0; i < buffer.Length; i += 2)
        {
            Fill(ref _car, s.Speed, spinMps, s.Brake);
            _contact.Step(in _car);
            var (l, r) = Extras();
            _view += ((inside ? 1 : 0) - _view) * 25.0 / LoopSet.Rate;
            _place.Next(_contact.Outside * MicLevel, 0, 1 - _view, 0, out double farL, out double farR);
            // Le micro du site est posé sur la voiture : moins la coque est fermée, plus il entend le dehors.
            double open = _view * (1 - .7 * car.Cabin) * _contact.Outside, shell = _view * (.3 + .7 * car.Cabin);
            l += Volume * (_contact.CabinLeft * shell + open + farL);
            r += Volume * (_contact.CabinRight * shell + open + farR);
            _wet += ((car.Tunnel ? 1 : 0) - _wet) * 2.0 / LoopSet.Rate;
            double echoL = _tunnelL.Process(l), echoR = _tunnelR.Process(r);
            l += .5 * _wet * echoL;
            r += .5 * _wet * echoR;
            if (!Enabled) continue;
            Join(ref buffer[i], ref buffer[i + 1], l, r);
        }
    }

    /// <summary>Somme exacte tant qu'elle tient ; au-delà, un limiteur baisse le tout puis revient. Rien d'ajouté : l'échantillon d'origine.</summary>
    public void Join(ref float left, ref float right, double addedLeft, double addedRight)
    {
        bool quiet = Math.Abs(addedLeft) < 1e-7 && Math.Abs(addedRight) < 1e-7;
        if (quiet && _duck <= 1) return;
        double l = left + addedLeft, r = right + addedRight, need = quiet ? 1 : Math.Max(1, Math.Max(Math.Abs(l), Math.Abs(r)) / Ceiling);
        _duck = need > _duck ? need : _duck + (need - _duck) * 6 / LoopSet.Rate;
        if (need <= 1 && _duck < 1.0005) _duck = 1;
        (left, right) = ((float)(l / _duck), (float)(r / _duck));
    }
}
