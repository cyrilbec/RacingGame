# Prompt 02 — Overlay Godot

Modèle : Haiku, thinking medium (code de plomberie guidé par un contrat précis).

Contrats à lire : [contrat-overlay.md](contrat-overlay.md).

- Objectif et périmètre : afficher l'overlay décrit dans le contrat, dans le client Godot, quand `render.perf_overlay` est `true`. Aucune lecture de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` ou `Audio`.
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Godot/Gameplay/FfbTelemetryHud.cs` (modèle de CanvasLayer existant, lecture de `FrameView`).
  - `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` (point d'ajout du nœud).
  - Lecture de l'option : voie notée dans « Acquis » du prompt 01.
- Créer `PerfOverlay.cs` (CanvasLayer) : mesure du temps d'image par `Engine.GetFramesPerSecond` ou le delta de `_Process`, moyenne sur 1 s ; temps CPU/GPU par `RenderingServer.GetRenderingInfo` seulement si la valeur existe, sinon `n/d`. Format exact du contrat.
- Ne pas exécuter Godot. Ne pas lancer de scénario Godot.
- Scénarios d'itération : `dotnet build src/clients/RacingGame.Client.Godot` ; `RG_ONLY=frontiere` (garde-fous de frontière) pour vérifier qu'aucun accès interdit n'a été ajouté.
- Critère de sortie : build vert, aucune référence hors `RacingGame.Host.Contract`, overlay créé et ajouté seulement si l'option est active.
- Commit avec chemins explicites, sans l'index : `feat(godot): overlay de performances graphiques`.
