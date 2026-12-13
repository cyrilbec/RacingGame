using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Host.Features;

/// <summary>
/// Seul écrivain des blocs <c>Camera</c> et <c>Photo</c> : pose et état de la caméra de vue, puis plans du directeur de rejeu, puis mode photo
/// (qui impose le champ de vision de la focale choisie). Sans effet du directeur ni de la photo, la vue est celle de la caméra.
/// </summary>
internal sealed class CameraFeature(CameraRig rig, CameraDirector director, PhotoMode photo) : IHostFeature, IResettableFeature
{
    public string Name => "camera";

    /// <summary>Directeur de rejeu (hauteur de caisse, route).</summary>
    internal CameraDirector Director => director;

    public void Reset() => director.Reset();

    public void Publish(in FrameContext context, ref FrameView view)
    {
        FrameViewBuilder.FillCameraPose(in context.Camera, context.Coordinates, ref view.Camera);
        FrameViewBuilder.FillCamera(rig, context.Coordinates, ref view.Camera);
        director.Publish(in context, ref view);
        ref PhotoView block = ref view.Photo;
        if (!photo.Active)
        {
            block = default;
            return;
        }
        float focus = Vector3.Distance(view.Camera.Pose.Position, view.Body.Position);
        PhotoSharpness sharp = PhotoOptics.Sharpness(photo.FocalMm, photo.FNumber, focus);
        block.Active = 1;
        block.CaptureSerial = photo.CaptureSerial;
        block.FocalMm = photo.FocalMm;
        block.FNumber = photo.FNumber;
        block.ExposureEv = photo.ExposureEv;
        block.FocusMeters = focus;
        block.NearSharpMeters = sharp.NearMeters;
        block.FarSharpMeters = sharp.FarMeters;
        view.Camera.FovDegrees = PhotoOptics.VerticalFovDegrees(photo.FocalMm);
    }
}
