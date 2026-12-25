using System.Numerics;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Où l'on écoute : dans l'habitacle, ou autour de la voiture avec les trajets du son du jeu (<see cref="SpatialModel"/>).</summary>
public sealed class Listening
{
    public volatile bool Inside = true;
    /// <summary>Autour de la voiture : angle (0 derrière, 180 devant) et distance à son centre (m).</summary>
    public double Angle = 20, Radius = 8;

    /// <summary>Place les sons de contact : au milieu de la voiture.</summary>
    public void Place(ContactVoice contacts)
    {
        contacts.SetInteriorView(Inside ? 1 : 0);
        double a = Angle * Math.PI / 180;
        Vector3 ear = new((float)(-Math.Cos(a) * Radius), (float)(Math.Sin(a) * Radius), 1.5f);
        Vector3 right = Vector3.Normalize(Vector3.Cross(new Vector3(-ear.X, -ear.Y, 0), Vector3.UnitZ));
        contacts.SetPath(SpatialModel.Direct(Vector3.Zero, ear, right, Vector3.UnitX, 0));
    }

    /// <summary>Place les voix comme le fait le jeu, voiture à l'origine et sans mur.</summary>
    public void Place(PipeEngineVoice engine, CarSynth car, CarSynthSpec place)
    {
        float view = Inside ? 1 : 0;
        engine.SetInteriorView(view);
        car.SetInteriorView(view);
        double a = Angle * Math.PI / 180;
        Vector3 ear = new((float)(-Math.Cos(a) * Radius), (float)(Math.Sin(a) * Radius), 1.5f), forward = Vector3.UnitX;
        Vector3 right = Vector3.Normalize(Vector3.Cross(new Vector3(-ear.X, -ear.Y, 0), Vector3.UnitZ));
        Vector3 Point(double x, double z) => new((float)x, 0, (float)z);
        Span<SoundPath> paths = stackalloc SoundPath[SpatialModel.Paths];
        SpatialModel.Fill(paths, Point(place.ExhaustX, place.ExhaustZ), default, ear, right, forward, default, (float)place.Directivity, (float)place.Echo);
        engine.SetPaths(paths, SpatialModel.Direct(Point(place.IntakeX, place.IntakeZ), ear, right, forward, 0));
        car.SetPath(SpatialModel.Direct(Point(place.GearboxX * .5, 0), ear, right, forward, 0));
    }
}
