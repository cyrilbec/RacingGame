using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>Fantôme du meilleur tour : copie translucide de la voiture du joueur, montrée d'après <c>FrameView.Ghost</c> (contrat-fantome.md).</summary>
public partial class RacingGameRoot
{
    private OpponentVehicleView? _ghost;

    /// <summary>Contre-la-montre avec l'option, sans rejeu ni adversaire : le modèle est construit une fois, masqué jusqu'au premier meilleur tour.</summary>
    private void CreateGhost(int opponentCount)
    {
        if (_request is { Ghost: true, RaceLaps: 0, ReplayPath: null } && opponentCount == 0 && _host is { } host)
        {
            _ghost = OpponentVehicleView.CreateGhost(VehiclePackagePath, host.Info.Vehicle);
            AddChild(_ghost);
        }
    }

    private void ReleaseGhost()
    {
        _ghost?.Free();
        _ghost = null;
    }

    private void PresentGhost()
    {
        if (_ghost is not { } ghost) return;
        ghost.Visible = _view.GhostVisible != 0;
        if (ghost.Visible) ghost.PresentPose(in _view.Ghost);
    }
}
