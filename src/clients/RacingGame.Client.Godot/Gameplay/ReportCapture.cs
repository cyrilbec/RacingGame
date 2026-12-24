using Godot;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Bouton « signaler » : enregistre l'image du viewport à la demande de l'hôte (<c>HostEventKind.ReportCapture</c>) sous
/// <c>SessionInfo.ReportDirectory</c>. L'image est lue sur le thread principal, le PNG écrit en tâche de fond puis renommé.
/// </summary>
internal sealed partial class ReportCapture : Node
{
    internal async System.Threading.Tasks.Task CaptureAsync(string directory, int serial)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (GetViewport().GetTexture().GetImage() is not { } image) return; // sans rendu : le dossier est écrit sans capture
        DirAccess.MakeDirRecursiveAbsolute(directory);
        string name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $".capture-{serial}");
        string partial = System.IO.Path.Combine(directory, name + ".tmp.png");
        string path = System.IO.Path.Combine(directory, name + ".png");
        await System.Threading.Tasks.Task.Run(() =>
        {
            using (image)
                if (image.SavePng(partial) == Error.Ok) DirAccess.RenameAbsolute(partial, path);
        });
    }
}
