using RacingGame.Physics;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Tests;

/// <summary>
/// Équivalence des dégâts et des essuie-glaces : <see cref="WipersView"/> égale
/// <see cref="VehiclePresentation.Wipers"/> lame par lame ; <see cref="DamageView.ZoneWeight01"/> égale
/// CrushMeters / borne de la zone (DamageSpecs) ; becquet et aileron inchangés.
/// </summary>
internal static class FrontiereDegatsScenarios
{
    private const int Frames = 200;
    // Valeur relevée sur le code d'avant migration (VehicleDamageVisualizer.cs) puis figée : zones du véhicule de référence.
    private const int ReferenceZones = 10;

    public static void Verify()
    {
        Require(DamageZoneValues.Length == ReferenceZones, $"{DamageZoneValues.Length} zones au lieu de {ReferenceZones}");
        float[] maxCrush = new float[ReferenceZones];
        for (int z = 0; z < maxCrush.Length; z++) maxCrush[z] = 0.2f + 0.07f * z;
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        VehicleState state = new(Vector3.Zero, Quaternion.Identity, Vector3.Zero, Vector3.Zero, 900f, 1);
        FrameView view = default;
        int maxBlades = 0;
        for (int frame = 0; frame < Frames; frame++)
        {
            DamageState damage = DamageState.Intact;
            for (int z = 0; z < ReferenceZones; z++) damage.CrushMeters[z] = maxCrush[z] * ((frame * (z + 3)) % 17) / 14f;   // dépasse la borne : plafonné
            damage.SplitterDetached = frame % 3 == 0;
            damage.WingDetached = frame % 5 == 0;
            int blades = frame % 5;   // 0 à 4 lames
            WiperPresentation wipers = new(blades, new Vector4(0.1f * frame, 0.2f, 0.3f, 0.4f), new Vector4(0.01f * frame, -0.5f, 0.6f, 0.7f),
                new Vector4(0.05f, 0.06f * frame, 0.07f, 0.08f), WiperMotorState.Stopped);
            VehicleFrame published = new(state, new VehiclePresentation { Damage = damage, Wipers = frame % 7 == 6 ? null : wipers });
            FrameViewBuilder.Fill(in published, default, frame, 1, frame * 0.016, in camera, coordinates, ref view,
                new FrameInputs(DamageMaxCrushMeters: maxCrush));
            VehiclePresentation shown = published.Presentation;
            FrameViewBuilder.FillWipers(in shown, ref view.Wipers);   // bloc écrit par le module wipers

            for (int z = 0; z < ReferenceZones; z++)
            {
                // Ancien code du client : Math.Clamp(CrushMeters / Max(borne, 1e-4), 0, 1).
                float expected = Math.Clamp(damage.CrushMeters[z] / MathF.Max(maxCrush[z], 1e-4f), 0f, 1f);
                Require(BitConverter.SingleToInt32Bits(view.Damage.ZoneWeight01[z]) == BitConverter.SingleToInt32Bits(expected),
                    $"image {frame}, zone {z} : poids {view.Damage.ZoneWeight01[z]:R} au lieu de {expected:R}");
            }
            Require((view.Damage.SplitterDetached != 0) == damage.SplitterDetached && (view.Damage.WingDetached != 0) == damage.WingDetached,
                $"image {frame} : becquet ou aileron");

            WiperPresentation reference = published.Presentation.Wipers ?? default;
            Require(view.Wipers.BladeCount == reference.BladeCount, $"image {frame} : {view.Wipers.BladeCount} lames au lieu de {reference.BladeCount}");
            for (int b = 0; b < 4; b++)
            {
                Require(Bits(view.Wipers.YawRad[b]) == Bits(reference.YawRad[b]) && Bits(view.Wipers.DriveAnglesRad[b]) == Bits(reference.DriveAnglesRad[b])
                    && Bits(view.Wipers.LiftRad[b]) == Bits(reference.LiftRad[b]), $"image {frame}, lame {b} : angles");
            }
            maxBlades = Math.Max(maxBlades, view.Wipers.BladeCount);
        }

        // Sans borne publiée ni dégâts : poids nuls, sans lame.
        VehicleFrame bare = new(state);
        FrameViewBuilder.Fill(in bare, default, 1, 1, 0.0, in camera, coordinates, ref view);
        VehiclePresentation bareShown = bare.Presentation;
        FrameViewBuilder.FillWipers(in bareShown, ref view.Wipers);
        for (int z = 0; z < ReferenceZones; z++) Require(view.Damage.ZoneWeight01[z] == 0f, $"zone {z} sans dégâts : poids non nul");
        Require(view.Wipers.BladeCount == 0, "sans essuie-glaces : lames publiées");
        Require(maxBlades == 4, $"{maxBlades} lames au plus au lieu de 4");
        Console.WriteLine($"  dégâts et essuie-glaces : {Frames} images, {ReferenceZones} zones, jusqu'à {maxBlades} lames, égaux au bit près");
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
