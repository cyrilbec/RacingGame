using System.Buffers.Binary;
using System.Numerics;
using RacingGame.Frontend.Settings;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Champ de vision calculé, regard vers le virage, horizon, paquet et filtre du suivi de tête OpenTrack.</summary>
public sealed class ViewFeelTests
{
    [Fact(DisplayName = "champ de vision : écran de 27 pouces en 16/9 vu de 70 cm donne environ 27 degrés verticaux")]
    public void ScreenFieldOfView_Vertical()
    {
        float fov = ScreenFieldOfView.VerticalDegreesOf(27f, 16f / 9f, 70f);
        Assert.InRange(fov, 26.9f, 27.1f);
        Assert.Equal(0f, ScreenFieldOfView.VerticalDegreesOf(27f, 16f / 9f, 0f));
        float height = ScreenFieldOfView.HeightCm(27f, 16f / 9f), width = ScreenFieldOfView.WidthCm(27f, 16f / 9f);
        Assert.InRange(width / height, 1.77f, 1.78f);
        Assert.InRange(ScreenFieldOfView.TripleSideAngleDegrees(width, 70f), 45f, 47f);
    }

    [Fact(DisplayName = "réglages de ressenti : valeurs hors plage ou non finies ramenées dans leurs bornes")]
    public void ViewFeelSettings_Normalized()
    {
        ViewFeelSettings s = new ViewFeelSettings { LookAheadPercent = 250f, ScreenDiagonalInches = float.NaN, HeadTrackingPort = 80, ScreenCount = 2 }.Normalized();
        Assert.Equal(100f, s.LookAheadPercent);
        Assert.Equal(27f, s.ScreenDiagonalInches);
        Assert.Equal(ViewFeelSettings.MinHeadTrackingPort, s.HeadTrackingPort);
        Assert.Equal(1, s.ScreenCount);
        Assert.False(ViewFeelSettings.Default.HeadTracking);
        Assert.False(ViewFeelSettings.Default.Extrapolation);
        Assert.Equal(0f, ViewFeelSettings.Default.LookAheadPercent);
        Assert.False(ViewFeelSettings.Default.HeadTrackingAllInterfaces);
    }

    [Fact(DisplayName = "regard vers le virage : nul à 0 %, vers la gauche en virage à gauche, borné à 25 degrés, effacé à l'arrêt")]
    public void ViewFeelDynamics_LookAhead()
    {
        ViewFeelDynamics off = new(), on = new(), slow = new();
        for (int i = 0; i < 300; i++)
        {
            off.Step(0.01f, 0f, 0f, 1.5f, 30f, 0.1f, 2.7f, Quaternion.Identity);
            on.Step(0.01f, 100f, 0f, 3f, 40f, 0.3f, 2.7f, Quaternion.Identity);
            slow.Step(0.01f, 100f, 0f, 3f, 0.5f, 0.3f, 2.7f, Quaternion.Identity);
        }
        Assert.Equal(0f, off.LookAheadYawRad);
        Assert.True(on.LookAheadYawRad > 0.2f);
        Assert.True(on.LookAheadYawRad <= ViewFeelDynamics.MaxLookAheadRad + 1e-5f);
        Assert.Equal(0f, slow.LookAheadYawRad, 4);
    }

    [Fact(DisplayName = "horizon : la vue rend la part demandée du roulis et du tangage de la caisse")]
    public void ViewFeelDynamics_Horizon()
    {
        // Caisse inclinée de 10 degrés à droite (le côté gauche monte) et nez levé de 5 degrés.
        Quaternion body = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -5f * MathF.PI / 180f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 10f * MathF.PI / 180f);
        ViewFeelDynamics half = new();
        half.Step(0.01f, 0f, 50f, 0f, 0f, 0f, 2.7f, body);
        Assert.InRange(half.HorizonRollLeftRad, 4.5f * MathF.PI / 180f, 5.5f * MathF.PI / 180f);
        Assert.InRange(half.HorizonPitchDownRad, 2f * MathF.PI / 180f, 3f * MathF.PI / 180f);
        ViewFeelDynamics none = new();
        none.Step(0.01f, 0f, 0f, 0f, 0f, 0f, 2.7f, body);
        Assert.Equal(0f, none.HorizonRollLeftRad);
        Assert.Equal(0f, none.HorizonPitchDownRad);
    }

    private static byte[] Packet(params double[] values)
    {
        byte[] data = new byte[values.Length * 8];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteDoubleLittleEndian(data.AsSpan(i * 8), values[i]);
        return data;
    }

    [Fact(DisplayName = "OpenTrack : seul un paquet de 48 octets aux six valeurs finies et plausibles est accepté")]
    public void OpenTrackPacket_Validation()
    {
        Assert.True(OpenTrackPacket.TryParse(Packet(1, 2, 3, 10, 20, 30), out HeadPoseSample sample));
        Assert.Equal(1d, sample.XCm);
        Assert.Equal(30d, sample.RollDegrees);
        Assert.False(OpenTrackPacket.TryParse(Packet(1, 2, 3, 10, 20), out _));
        Assert.False(OpenTrackPacket.TryParse(Packet(1, 2, 3, 10, 20, 30, 40), out _));
        Assert.False(OpenTrackPacket.TryParse(Packet(1, 2, double.NaN, 10, 20, 30), out _));
        Assert.False(OpenTrackPacket.TryParse(Packet(1, 2, 3, double.PositiveInfinity, 20, 30), out _));
        Assert.False(OpenTrackPacket.TryParse(Packet(1e9, 2, 3, 10, 20, 30), out _));
    }

    [Fact(DisplayName = "suivi de tête : bornes, recentrage, inversion d'axe et retour au centre quand le flux s'arrête")]
    public void HeadTrackingFilter_BoundsRecenterAndStale()
    {
        HeadTrackingFilter head = new();
        HeadPoseSample far = new(200, 200, 200, 170, 80, 90);
        for (int i = 0; i < 200; i++) head.Update(0.01f, true, in far, 0.0, false, false, false);
        Assert.True(head.OffsetIso.Length() <= new Vector3((float)HeadTrackingFilter.MaxOffsetZCm, (float)HeadTrackingFilter.MaxOffsetXCm, (float)HeadTrackingFilter.MaxOffsetYCm).Length() * 0.01f + 1e-4f);
        Assert.True(head.YawLeftRad <= HeadTrackingFilter.MaxYawDegrees * Math.PI / 180d + 1e-4);

        head.Recenter();
        for (int i = 0; i < 200; i++) head.Update(0.01f, true, in far, 0.0, false, false, false);
        Assert.Equal(0f, head.YawLeftRad, 3);

        HeadTrackingFilter normal = new(), inverted = new();
        HeadPoseSample turn = new(0, 0, 0, 20, 0, 0);
        for (int i = 0; i < 200; i++)
        {
            normal.Update(0.01f, true, in turn, 0.0, false, false, false);
            inverted.Update(0.01f, true, in turn, 0.0, true, false, false);
        }
        Assert.True(normal.YawLeftRad > 0.3f);
        Assert.Equal(-normal.YawLeftRad, inverted.YawLeftRad, 4);

        for (int i = 0; i < 400; i++) normal.Update(0.01f, true, in turn, 5.0, false, false, false);
        Assert.False(normal.Active);
        Assert.Equal(0f, normal.YawLeftRad);
    }

    [Fact(DisplayName = "caméra : regard vers le virage, horizon et suivi de tête nuls ne changent pas la pose habitacle")]
    public void CameraRig_ViewFeelDefaultsKeepPose()
    {
        CameraFrame frame = new(Vector3.Zero, Quaternion.Identity, Vector3.Zero, new Vector3(1, 0, 1), new Vector3(0.2f, 0.3f, 1.1f), new Vector3(-2, 0, 1));
        CameraRig reference = new(), tuned = new();
        reference.Update(in frame, default, 0.01);
        tuned.Update(in frame, default, 0.01);
        reference.ToggleView(); reference.ToggleView();
        tuned.ToggleView(); tuned.ToggleView();
        Assert.Equal(CameraRig.CameraView.Interior, tuned.View);
        tuned.ViewFeelYawLeftRad = 0f; tuned.TrackedHeadOffsetIso = Vector3.Zero;
        CameraPose a = reference.Update(in frame, default, 0.01), b = tuned.Update(in frame, default, 0.01);
        Assert.Equal(a.PositionIso, b.PositionIso);
        Assert.Equal(a.RotationIso, b.RotationIso);
        tuned.ViewFeelYawLeftRad = 0.2f;
        Assert.NotEqual(a.RotationIso, tuned.Update(in frame, default, 0.01).RotationIso);
    }
}
