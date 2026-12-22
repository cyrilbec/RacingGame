using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Track;

namespace RacingGame.Audio.Tests;

/// <summary>Sons de conduite synthétisés (vibreur, turbo, frein moteur, buffeting) et niveaux du canal tactile : silence, activation par l'état, bornes.</summary>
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

    private static AudioVehicleState State(float speed, AudioWheelState wheel, float boostBar = 0f, float brake = 0f, float pedal = 1f, float air = 0f) =>
        new(1, 1, true, true, true, 6000f, 7500f, .8f, boostBar, false, Vector3.Zero, new Vector3(speed, 0f, 0f),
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
        // Vibreur : muet sur l'asphalte et à l'arrêt, audible sur le vibreur en roulant, sans dépendre d'une cadence physique.
        DrivingAuxSynth rumble = new(spec, Rate, hasTurbo: false);
        rumble.SetVehicle(State(40f, Wheel(0f)));
        Require(Energy(rumble, .3) == 0d, "le vibreur doit être muet sur l'asphalte");
        rumble.SetVehicle(State(0f, Wheel(1f)));
        Require(Energy(rumble, .3) == 0d, "le vibreur doit être muet à l'arrêt");
        rumble.SetVehicle(State(35f, Wheel(1f)));
        double onKerb = Energy(rumble, .5);
        Require(onKerb > 1e-6, "le vibreur doit s'entendre sur le vibreur en roulant");
        rumble.SetVehicle(State(35f, Wheel(1f, load: 300f)));
        Require(Energy(rumble, .5) < onKerb, "le vibreur est plus faible sous une roue déchargée");

        // Turbo : jamais sur une voiture atmosphérique, sifflement avec suralimentation sur une voiture turbo.
        DrivingAuxSynth atmospheric = new(spec, Rate, hasTurbo: false);
        atmospheric.SetVehicle(State(50f, Wheel(0f), boostBar: 1f));
        Require(Energy(atmospheric, .3) == 0d, "aucun turbo sur une voiture atmosphérique");
        DrivingAuxSynth turbo = new(spec, Rate, hasTurbo: true);
        turbo.SetVehicle(State(50f, Wheel(0f), boostBar: 1f));
        Require(Energy(turbo, .5) > 1e-8, "le turbo doit siffler avec suralimentation");
        turbo.SetTurboEnabled(false);
        Energy(turbo, .2);
        Require(Energy(turbo, .3) < 1e-9, "le sifflement se tait quand la banque joue le turbo");

        // Frein moteur et buffeting : niveaux nuls au repos, présents à l'état demandé.
        DrivingAuxSynth drag = new(spec, Rate, hasTurbo: false);
        drag.SetVehicle(State(30f, Wheel(0f), brake: 1f, pedal: 0f));
        Energy(drag, .2);
        Require(Energy(drag, .5) > 1e-9, "le frein moteur doit s'entendre à pleine retenue");
        DrivingAuxSynth buffet = new(spec, Rate, hasTurbo: false);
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
