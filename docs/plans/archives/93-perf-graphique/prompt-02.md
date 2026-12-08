# Prompt 02 — Overlay Godot

Modèle : Haiku, thinking medium (un nœud neuf, API Godot données par le contrat).

Contrats à lire : [contrat-reglage.md](contrat-reglage.md), [contrat-overlay.md](contrat-overlay.md).

- Objectif : afficher l'overlay du contrat dans le client Godot quand `RenderSettingsApply.PerfOverlay` est vrai.
- Créer `src/clients/RacingGame.Client.Godot/Gameplay/PerfOverlay.cs` : `internal sealed partial class PerfOverlay : CanvasLayer`, `Layer = 12` (au-dessus de `FfbTelemetryHud`, `Layer = 11`), `ProcessMode = ProcessModeEnum.Always`. Un `PanelContainer` (style fond noir 60 %) ancré en haut à droite, un `Label` à police monospace (`SystemFont` avec `FontNames = ["Consolas", "monospace"]`). Fenêtre glissante de 0,5 s : somme des `delta`, nombre d'images, maximum ; à l'échéance, lire les autres mesures, reconstruire le texte avec un `StringBuilder` réutilisé, remettre la fenêtre à zéro.
- Création dans `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` juste après l'ajout de `_ffbPanel` (ligne ~260) : `if (RenderSettingsApply.PerfOverlay) AddChild(new PerfOverlay { Name = "PerfOverlay" });`. Rien d'autre quand le réglage est masqué.
- N'utiliser que des API Godot et `RacingGame.Host.Contract` ; aucune lecture de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`.
- Ne pas lancer Godot (prompt 04).
- Scénarios d'itération : `dotnet build src/clients/RacingGame.Client.Godot` ; `RG_ONLY="frontière|réglages traités par les deux clients"`.
- Critère de sortie : build sans avertissement nouveau, scénarios ciblés verts, cas de référence du contrat vérifié en relisant le calcul.
