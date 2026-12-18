using Godot;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Écran de chargement : libellé de l'étape et barre de progression. Les scènes y sont lues en tâche de fond, sur plusieurs
/// fils ; les autres étapes bloquent le fil principal, la barre y reste immobile.
/// </summary>
internal sealed class LoadingScreen
{
    private readonly CanvasLayer _layer = new() { Name = "LoadingScreen", Layer = 100 };
    private readonly Label _label = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ProgressBar _bar = new() { MaxValue = 100.0, CustomMinimumSize = new Vector2(600f, 28f) };

    public LoadingScreen(Node parent)
    {
        ColorRect background = new() { Color = new Color(0.05f, 0.05f, 0.06f) };
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        CenterContainer center = new();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        VBoxContainer column = new();
        column.AddThemeConstantOverride("separation", 12);
        _label.AddThemeFontSizeOverride("font_size", 24);
        column.AddChild(_label);
        column.AddChild(_bar);
        center.AddChild(column);
        _layer.AddChild(background);
        _layer.AddChild(center);
        parent.AddChild(_layer);
    }

    /// <summary>Affiche une étape et rend la main le temps qu'elle soit dessinée, avant un travail bloquant.</summary>
    public async Task Step(string text, double percent)
    {
        _label.Text = text;
        Advance(percent);
        await NextFrame();
        await NextFrame();
    }

    /// <summary>Met à jour l'étape et rend la main une image : pour un travail bloquant découpé en tranches.</summary>
    public async Task Tick(string text, double percent)
    {
        _label.Text = text;
        Advance(percent);
        await NextFrame();
    }

    /// <summary>
    /// Lit les scènes en tâche de fond en faisant avancer la barre de <paramref name="from"/> à <paramref name="to"/>. Les
    /// ressources rendues, à garder jusqu'à l'assemblage, restent en cache : les chargeurs les retrouvent sans les relire. Un
    /// échec est ignoré ici, le chargeur concerné le signale.
    /// </summary>
    public async Task<List<Resource>> Preload(IReadOnlyList<string> paths, double from, double to)
    {
        List<Resource> loaded = [];
        global::Godot.Collections.Array progress = [];
        double share = (to - from) / Math.Max(paths.Count, 1);
        for (int i = 0; i < paths.Count; i++)
        {
            if (ResourceLoader.LoadThreadedRequest(paths[i], nameof(PackedScene), useSubThreads: true) != Error.Ok) continue;
            while (ResourceLoader.LoadThreadedGetStatus(paths[i], progress) == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                Advance(from + share * (i + (progress.Count > 0 ? progress[0].AsDouble() : 0.0)));
                await NextFrame();
            }
            if (ResourceLoader.LoadThreadedGet(paths[i]) is { } resource) loaded.Add(resource);
        }
        return loaded;
    }

    public void Close() => _layer.QueueFree();

    private void Advance(double percent) => _bar.Value = Math.Max(_bar.Value, percent);

    /// <exception cref="OperationCanceledException">La scène a été quittée pendant le chargement.</exception>
    private async Task NextFrame()
    {
        await _layer.ToSignal(_layer.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!GodotObject.IsInstanceValid(_layer) || !_layer.IsInsideTree()) throw new OperationCanceledException();
    }
}
