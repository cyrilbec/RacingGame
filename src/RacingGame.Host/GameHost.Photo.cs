using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;

namespace RacingGame.Host;

// Mode photo : la partie est gelée (PauseReason.Photo), la caméra libre orbite autour de la voiture et l'optique est publiée dans FrameView.Photo.
public sealed partial class GameHost
{
    private readonly PhotoMode _photo = new();
    private bool _photoWasFree, _photoWasFlying, _photoPausedReplay;

    /// <summary>Vrai pendant le mode photo (lecture de vérification).</summary>
    internal bool PhotoActive => _photo.Active;

    private void EnterPhoto()
    {
        if (_photo.Active || !_started || _pause is not { } pause) return;
        _photoWasFree = _camera.FreeActive;
        _photoWasFlying = _camera.FreeFlying;
        _photoPausedReplay = false;
        _photo.Enter();
        pause.Set(PauseReason.Photo, true);
        if (!_camera.FreeActive) _camera.ToggleFreeCamera();
        else if (_camera.FreeFlying) _camera.FreeSetMode(false);
        if (_replayDirector is { Status: { UserPaused: false, Ended: false } } replay)
        {
            replay.TogglePause();
            _photoPausedReplay = true;
        }
    }

    private void ExitPhoto()
    {
        if (!_photo.Active) return;
        _photo.Exit();
        _pause?.Set(PauseReason.Photo, false);
        if (!_photoWasFree)
        {
            if (_camera.FreeActive) _camera.ToggleFreeCamera();
        }
        else if (_photoWasFlying) _camera.FreeSetMode(true);
        if (_photoPausedReplay && _replayDirector is { Status: { UserPaused: true, Ended: false } } replay) replay.TogglePause();
        _photoPausedReplay = false;
    }

    private void RunPhotoAction(ControlActionKind kind)
    {
        switch (kind)
        {
            case ControlActionKind.PhotoMode:
                if (_photo.Active) ExitPhoto();
                else EnterPhoto();
                break;
            case ControlActionKind.PhotoCapture: _photo.RequestCapture(); break;
            case ControlActionKind.PhotoFocalDecrease: _photo.Adjust(PhotoSetting.Focal, -1); break;
            case ControlActionKind.PhotoFocalIncrease: _photo.Adjust(PhotoSetting.Focal, 1); break;
            case ControlActionKind.PhotoApertureDecrease: _photo.Adjust(PhotoSetting.Aperture, -1); break;
            case ControlActionKind.PhotoApertureIncrease: _photo.Adjust(PhotoSetting.Aperture, 1); break;
            case ControlActionKind.PhotoExposureDecrease: _photo.Adjust(PhotoSetting.Exposure, -1); break;
            case ControlActionKind.PhotoExposureIncrease: _photo.Adjust(PhotoSetting.Exposure, 1); break;
        }
    }
}
