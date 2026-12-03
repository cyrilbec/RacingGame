# Prompt 17 — Sondes de reflet

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : au-delà de ce que voit le SSR, la route mouillée, les vitres et les adversaires reflètent le décor et non plus le seul ciel. Ligne « 17 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Host/SessionInfo.cs` : `StageInfo.RoadLengthMeters`, `StageInfo.RoadFrameAt` (~27-29), `RoadFrameInfo(Center, Forward)` (~42), en repère moteur ;
  - `src/RacingGame.Client/RacingGameRoot.cs` : chargement du décor (~94) ;
  - `src/RacingGame.Client/Vehicle/VehicleView.Cockpit.cs` : `PlayerRenderLayer` et `OpponentRenderLayer` (~243-244), sonde vivante de la voiture (~282) ;
  - `src/RacingGame.Client/Vehicle/VehicleSurfaceMaterials.cs` (~152) : masque déjà utilisé `0xFFFFFu & ~(PlayerRenderLayer | OpponentRenderLayer)`.
- `src/RacingGame.Client/Track/RoadReflectionProbes.cs` (`Node3D`), créé par `RacingGameRoot` après le décor si `RenderQualitySettings.ReflectionProbeSpacing > 0` :
  - stations `s_k = k × écart`, pour `k` de 0 à `floor(L / écart) − 1` ;
  - une sonde par station, centrée sur `Center + haut × 4 m`, base orientée selon `Forward` ;
  - `Size` = (40, 24, écart × 1,5) en (latéral, haut, long) ;
  - `BlendDistance` 10 ; `Interior` faux ; `EnableShadows` faux ; `BoxProjection` faux ; `AmbientMode` désactivé ; `MaxDistance` 400 ; `MeshLodThreshold` 4 ;
  - `UpdateMode` = `Once` ;
  - `CullMask` = le masque de `VehicleSurfaceMaterials` (aucune voiture figée dans les sondes) ;
  - `ReflectionMask` = `0xFFFFFu & ~PlayerRenderLayer` : la voiture du joueur garde sa sonde vivante (plan 36). Si la propriété n'existe pas en 4.7, l'omettre et le noter.
- Création étalée : 4 sondes par image après le chargement, pour éviter un à-coup.
- Rafraîchissement :
  - quand `FrameView.Weather.CloudCover01` lissé ou la pluie varie de plus de 0,1 depuis le dernier rafraîchissement ;
  - une sonde par image, de la plus proche de la caméra à la plus lointaine ;
  - méthode : `RenderingServer.ReflectionProbeSetUpdateMode(rid, Always)` pendant une image, puis `Once` ;
  - journal `PROBES rafraichies=<n>` une fois par passe.
- `project.godot` : `rendering/reflections/reflection_atlas/reflection_count` doit couvrir le nombre de sondes visibles en Ultra (compter sur la vue `ligne`, ou garder 64 s'il suffit).
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 17-sondes -Compare 15-billes`, puis `-Tag 17-sondes-ultra -Quality Ultra -Compare 15-billes-ultra`. Vues `depart` et `ligne`, au sec et mouillé : la route mouillée reflète le décor au loin, et aucune voiture n'y apparaît.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0. Durée de création de toutes les sondes notée (journal).
- Acquis à proposer : nombre de sondes par circuit en Haut ; `ReflectionMask` disponible ou non ; `gpu_ms`.
