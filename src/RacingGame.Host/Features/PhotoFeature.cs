using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Host.Features;

/// <summary>Mode photo : publie le bloc photo et impose le champ de vision de la focale choisie ; sans effet hors mode photo. Provisoire, fondu dans <c>camera</c> au prompt 04.</summary>
internal sealed class PhotoFeature(PhotoMode photo) : IHostFeature
{
    public string Name => "photo";

    public void Publish(in FrameContext context, ref FrameView view)
    {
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
