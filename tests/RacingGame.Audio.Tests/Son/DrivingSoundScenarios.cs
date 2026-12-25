using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Track;

namespace RacingGame.Audio.Tests;

/// <summary>Sons de conduite synthétisés (frein moteur, buffeting) et niveaux du canal tactile : silence, activation par l'état, bornes.</summary>
internal static class DrivingSoundScenarios
{
    private const int Rate = 48000;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static AudioWheelState Wheel(float kerb, float load = 3000f, float suspensionSpeed = 0f, float saturation = 0f, float slide = 0f) =>
        new(true, true, Vector3.Zero, saturation, slide, load, kerb > 0f ? SurfaceType.Curb : SurfaceType.TarmacDry,
            new Vector4(kerb > 0f ? 0f : 1f, 0f, 0f, 0f), new Vector3(0f, 0f, kerb), SuspensionSpeedMps: suspensionSpeed);

    private static AudioVehicleState State(float speed, AudioWheelState wheel, float brake = 0f, float pedal = 1f, float air = 0f) =>
        new(1, 1, true, true, true, 6000f, 7500f, .8f, 0f, false, Vector3.Zero, new Vector3(speed, 0f, 0f),
            wheel, wheel, wheel, wheel, EngineBrake01: brake, PedalThrottle01: pedal, AirSpeedMps: air);

    private static double Energy(DrivingAuxSynth synth, double seconds)
    {
        float[] block = new float[(int)(seconds * Rate) * 2];
        synth.Render(block);
        double sum = 0d;
        foreach (float x in block)
        {
            Require(float.IsFinite(x) && Math.Abs(x) <= 1f, "sortie non finie ou hors de [-1, 1]");
            sum += x * (double)x;
        }
        return sum / block.Length;
    }

    public static void Verify()
    {
        DrivingSoundSpec spec = new();
        // Frein moteur et buffeting : niveaux nuls au repos, présents à l'état demandé.
        DrivingAuxSynth idle = new(spec, Rate);
        idle.SetVehicle(State(30f, Wheel(1f)));
        Require(Energy(idle, .3) == 0d, "ni frein moteur ni vent : silence, même sur un vibreur");
        DrivingAuxSynth drag = new(spec, Rate);
        drag.SetVehicle(State(30f, Wheel(0f), brake: 1f, pedal: 0f));
        Energy(drag, .2);
        Require(Energy(drag, .5) > 1e-9, "le frein moteur doit s'entendre à pleine retenue");
        DrivingAuxSynth buffet = new(spec, Rate);
        buffet.SetInteriorView(1f);
        buffet.SetVehicle(State(60f, Wheel(0f), air: 70f));
        Energy(buffet, .5);
        Require(Energy(buffet, .5) > 1e-8, "le buffeting doit s'entendre à grande vitesse d'air");

        // Canal tactile : niveaux bornés, suivent le débattement, les chocs décroissent.
        HapticModel haptic = new();
        haptic.Update(State(40f, Wheel(0f, suspensionSpeed: .5f, saturation: 1.5f, slide: 6f)), .016f);
        HapticLevels levels = haptic.Levels;
        for (int i = 0; i < HapticLevels.Count; i++) Require(levels.Get(i) is >= 0f and <= 1f, "niveau tactile hors de [0, 1]");
        haptic.Impact(1f);
        haptic.Update(State(40f, Wheel(0f)), .016f);
        float impact = haptic.Levels.Impact;
        for (int i = 0; i < 60; i++) haptic.Update(State(40f, Wheel(0f)), .016f);
        Require(impact > .5f && haptic.Levels.Impact < impact * .1f, "un choc tactile doit décroître en moins d'une seconde");
        HapticSynth synth = new(null, Rate);
        synth.SetLevels(new HapticLevels(0f, 0f, 0f, 0f, 1f, 0f, 0f, 1f), 40f);
        synth.BeginBlock(480);
        double sum = 0d;
        for (int i = 0; i < Rate; i++) { synth.NextSample(out float l, out _); sum += l * (double)l; }
        Require(sum > 1d, "le grondement du moteur doit alimenter le canal tactile");
    }
}
