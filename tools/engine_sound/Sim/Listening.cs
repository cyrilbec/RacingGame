using System.Numerics;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Où l'on écoute : dans l'habitacle, ou autour de la voiture avec les trajets du son du jeu (<see cref="SpatialModel"/>).</summary>
public sealed class Listening
{
    public volatile bool Inside = true;
    /// <summary>Vrai, dehors : au bord de la piste, la voiture passe. Faux : l'auditeur la suit.</summary>
    public volatile bool Trackside;
    /// <summary>Son placé autour de la tête, pour le casque.</summary>
    public volatile bool Headphones = true;
    /// <summary>Bord de piste : écart à la trajectoire (m).</summary>
    public double PostMeters = 9;
    private const double Before = 90, After = 150;
    private double _along = -Before;
    /// <summary>Autour de la voiture : angle (0 derrière, 180 devant) et distance à son centre (m).</summary>
    public double Angle = 20, Radius = 8;

    /// <summary>Place suivante : habitacle, autour de la voiture, bord de piste.</summary>
    public void Cycle() => (Inside, Trackside) = Inside ? (false, false) : Trackside ? (true, false) : (false, true);

    /// <summary>La voiture avance devant l'auditeur, puis revient vers un nouveau poste.</summary>
    public void Advance(double meters) => _along = _along + meters > After ? -Before : _along + meters;

    /// <summary>Un essai commence : la voiture passera devant l'auditeur dans une seconde.</summary>
    public void Approach(double mps) => _along = Math.Max(-Before, -mps);

    /// <summary>Voiture, tête, droite et regard de l'auditeur.</summary>
    private (Vector3 Car, Vector3 Ear, Vector3 Right, Vector3 Facing) Where()
    {
        // Pilote à gauche, tête droite.
        if (Inside) return (Vector3.Zero, new(-.1f, .35f, 1), -Vector3.UnitY, Vector3.UnitX);
        if (Trackside) return (new((float)_along, 0, 0), new(0, (float)PostMeters, 1.6f), -Vector3.UnitX, -Vector3.UnitY);
        double a = Angle * Math.PI / 180;
        Vector3 ear = new((float)(-Math.Cos(a) * Radius), (float)(Math.Sin(a) * Radius), 1.5f), facing = Vector3.Normalize(new(-ear.X, -ear.Y, 0));
        return (Vector3.Zero, ear, Vector3.Normalize(Vector3.Cross(facing, Vector3.UnitZ)), facing);
    }

    /// <summary>Place les sons de contact : voiture à l'origine, entre les murs de l'essai en cours.</summary>
    public void Place(ContactVoice contacts, in AudioSurroundings walls)
    {
        contacts.SetInteriorView(Inside ? 1 : 0);
        contacts.Headphones = Headphones;
        var (origin, ear, right, facing) = Where();
        contacts.SetListener(new ContactListener(origin, Vector3.UnitX, Vector3.UnitZ, ear, right, facing, walls));
    }

    /// <summary>Place la vibration des roues comme le fait le jeu : par côté dans l'habitacle, à sa vraie place dehors.</summary>
    public void Place(CabinVibrationSynth cabin, GameVehicle vehicle)
    {
        AudioProfile profile = vehicle.Profile(vehicle.Tuned.Car);
        cabin.SetViewGain(Inside ? 1 : 0);
        cabin.SetInteriorBoost(profile.CabinVibrationGain);
        var (origin, ear, right, _) = Where();
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float side = .5f * (front ? vehicle.Specs.FrontTrackMeters : vehicle.Specs.RearTrackMeters);
            Vector3 wheel = origin + new Vector3(front ? vehicle.Specs.FrontAxleOffsetMeters : vehicle.Specs.RearAxleOffsetMeters, i % 2 == 0 ? side : -side, 0);
            cabin.SetWheelSpatial(i, SpatialModel.Pan(wheel, ear, right), SpatialModel.DistanceGain(wheel, ear, profile));
        }
    }

    /// <summary>Place les voix comme le fait le jeu, voiture à l'origine et sans mur.</summary>
    public void Place(PipeEngineVoice engine, CarSynth car, CarSynthSpec place)
    {
        float view = Inside ? 1 : 0;
        engine.SetInteriorView(view);
        car.SetInteriorView(view);
        engine.Headphones = car.Headphones = Headphones;
        var (origin, ear, right, facing) = Where();
        Vector3 forward = Vector3.UnitX;
        Vector3 Point(double x, double z) => origin + new Vector3((float)x, 0, (float)z);
        Span<SoundPath> paths = stackalloc SoundPath[SpatialModel.Paths];
        SpatialModel.Fill(paths, Point(place.ExhaustX, place.ExhaustZ), origin, ear, right, forward, default, (float)place.Directivity, (float)place.Echo, facing);
        engine.SetPaths(paths, SpatialModel.Direct(Point(place.IntakeX, place.IntakeZ), ear, right, forward, 0, facing));
        car.SetPath(SpatialModel.Direct(Point(place.GearboxX * .5, 0), ear, right, forward, 0, facing));
    }
}
