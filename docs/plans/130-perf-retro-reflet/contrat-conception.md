# Contrat — conception des clients (rétroviseurs, sonde, contenu, ombres)

Lu par les prompts 03 à 06. Entrées du 128 : `RenderScheduleState.MirrorsDue` / `.ProbeDue` (Godot), `RacingRender::MirrorsDue()` (Unreal), `RenderSettingsApply.Decided(HostRenderSetting.X)` (Godot), `RacingRender::Decided(RG_HOST_RENDER_SETTING_X)` (Unreal), `SceneConstants.SmallSceneryMeters` (Godot), `RG_SMALL_SCENERY_METERS` (Unreal). Aucune table de préréglage ni constante recopiée dans un client.

## A. Godot : `VehicleMirrors.Present` (planning)

Champs ajoutés, lus par `VehicleView.MirrorState()` (clés `frames`, `redraws`) : `public int PresentedFrames` (images avec `active` vrai), `public int RedrawRequests` (nombre de fois qu'un viewport est mis à `Once`).

```
Present(eye, active, screenCamera, aimEye):
  si !active : comme aujourd'hui (tout Disabled, matériaux d'origine, IsActive = false) ; retour
  PresentedFrames++
  si !_rotate (GodotMirrorRefresh = 1) : code actuel inchangé (mode Always, Update à chaque image, MirrorsDue ignoré) ; retour
  due = RenderScheduleState.MirrorsDue ; refreshed = false
  pour k de 0 à n-1, i = (_turn + k) % n, m = _mirrors[i] :
    si m.Active et (!due ou refreshed) : continuer          // texture, caméra et projection gardées
    render = (m.IsScreen ? UpdateScreen : Update)(m, ...)    // pose caméra et mirror_view_projection ICI seulement
    si render != m.Active : m.Active = render ; matériau = render ? m.Material : m.OriginalOverride ; si !render : mode Disabled
    si render : mode = Once ; RedrawRequests++ ; si !refreshed : refreshed = true ; _turn = (i + 1) % n
```

Un miroir inactif est réévalué à chaque image jusqu'à son activation (première image immédiate, comme aujourd'hui). Cas de référence, trois miroirs actifs, N images en cockpit : `RedrawRequests` = ceil(N / c) pour la cadence c (1, 2, 3) à plus ou moins 1. Fréquence par miroir à 120 i/s : 40 Hz (c = 1, comme avant), 20 Hz (c = 2), 13 Hz (c = 3).

Zéro allocation : `StringName` statiques pour `mirror_view_projection`, `screen_center`, `axis_u`, `axis_v`, `screen_texture`, `mirror_texture` ; aucun LINQ ni fermeture dans `Present`, `Update`, `UpdateScreen`, `UpdateParallelFrustum`. `CenterKind` (LINQ) n'est pas dans le chemin par image.

## B. Godot : sonde (`VehicleView.Cockpit`)

`UpdateBodyProbe` : à la première image après `CreateReflectionProbe` (indicateur `_probePending`), puis seulement quand `RenderScheduleState.ProbeDue` : `probe.GlobalPosition = GlobalTransform * _bodyProbeCenter` et relance selon la technique du verdict du prompt 02 (`VERDICT sonde : T0` ou `T1`) :

- `T0` : `UpdateMode = Always` sur cette image, `Once` à la suivante (`_probeSettle`) ; création en `Always`.
- `T1` : `UpdateMode` reste `Once` (création en `Once`) ; seul le déplacement relance.

Technique retenue au prompt 09 : `T0` (`T1` constatée figée à la recette, rendu prouvé par `tests/godot/verify_probe_refresh.gd`). Plus d'écriture de `UpdateMode` ni de lecture de propriété sur les images non dues. `_bodyProbeFrame` n'existe plus. `VehicleView.ProbeState()` rend `{refreshes, frames, mode, idle_writes}` (`refreshes` = relances, `frames` = images où `UpdateBodyProbe` a tourné, `idle_writes` = écritures de `UpdateMode` faites hors image due et hors `_probeSettle` de `T0` ; doit valoir 0 ; le compteur est posé dans le code de la base avant la correction, où il est > 0). Cas : p = 0 donne exactement 1 relance ; p = 1 donne N ; p = 2 et 6 donnent N / p à plus ou moins 2.

## C. Godot : contenu allégé

- `StageMaterials.SmallSceneryLayer = 1u << 13` ; `StageMaterials.MarkSmallScenery(Node3D visual, IReadOnlySet<string> ground)` : pour chaque `MeshInstance3D` sans matériau dans `ground` (même test que `ApplyScenery`) et dont `LongestSide(visual, instance, mesh) <= SceneConstants.SmallSceneryMeters` : `Layers |= SmallSceneryLayer` ; journal `DECOR <id> calque_petits=<n>`. Appelée dans `StageVisualLoader`, juste après `ApplyScenery`. Indépendante de `ApplyScenery` (ne dépend ni du biais ni de la distance).
- Adversaires : `VehicleView.OpponentRenderLayer` passe de `1u << 11` à `1u << 14` (calque propre ; tous ses lecteurs passent par la constante : `OpponentVehicleView`, `RoadReflectionProbes.CullMask`). `MirrorCameraCullMask` ne retire plus que `MirrorLayer` et `GrassBlades.RenderLayer` : les adversaires deviennent visibles depuis les rétroviseurs. Preuve : une instance adverse a `(layers & cull_mask) != 0` pour les caméras de rétroviseur ; sur la base, le bit 11 commun est retiré du masque.
- `VehicleMirrors` : masque de visée des caméras = `0xFFFFF & ~MirrorLayer & ~GrassBlades.RenderLayer`, privé de `SmallSceneryLayer` si `RenderSettingsApply.Decided(MirrorContent) == 1`. Calculé à la construction, jamais par image.

## D. Godot : ombres des rétroviseurs (faisabilité, A7)

1. Découverte (sans fenêtre) : lister par `ClassDB` les propriétés et méthodes contenant « shadow » de `Viewport`, `SubViewport`, `Camera3D`, `CameraAttributes`, `Compositor`, `Light3D`, `DirectionalLight3D`, `RenderingServer`. Candidat = réglage propre à une vue, une caméra ou un masque de calque, qui supprime ou réduit les ombres directionnelles pour cette vue seulement. Aucun candidat : verdict « impossible » ; la ligne `RenderRules` du 128 reste et le README du client le dit.
2. Candidat trouvé : l'appliquer aux trois caméras de rétroviseur quand `Decided(MirrorShadows) == 0` ; mesurer le gain (`-Set "mirror_shadows=1"` contre le défaut Haut, `contrat-mesures.md`). Gain moyen de l'image >= 0,2 ms : retirer la ligne `RenderRules` (`src/RacingGame.Host/Options/OptionCatalog.RenderRules.cs`) ; sinon ne pas appliquer, la ligne reste.

## E. Unreal : `RacingMirrors`

Fonctions pures dans `RacingMirrors.h` (espace de noms `RacingMirrorPlan`), testées sans fenêtre :

```
bool ShouldCapture(bool bShown, bool bDue, bool bRotate, bool bRefreshed)  = !bShown || (bDue && !(bRotate && bRefreshed))
bool IsSmallDecor(double LongestCm, double SmallMeters)                      = LongestCm <= SmallMeters * 100.0
```

Tables d'essai `ShouldCapture` (bShown, bDue, bRotate, bRefreshed) : (0,x,x,x) vrai ; (1,0,x,x) faux ; (1,1,0,0) vrai ; (1,1,0,1) vrai ; (1,1,1,0) vrai ; (1,1,1,1) faux. `IsSmallDecor` : (999,10) vrai ; (1000,10) vrai ; (1000.1,10) faux ; (0,10) vrai.

- `Present` : la boucle existante appelle `ShouldCapture(Mirror.bShown, RacingRender::MirrorsDue(), bRotate, bRefreshed)` à la place de `bRotate && bRefreshed && Mirror.bShown` ; `UpdateReflection` / `UpdateScreen` ne sont appelés que si la capture a lieu (projection gardée entre deux captures).
- Contenu : si `RacingRender::Decided(RG_HOST_RENDER_SETTING_MIRROR_CONTENT) == 1`, `HideInCaptures` ajoute à chaque capture (`HideComponent`) les `UPrimitiveComponent` des `AStaticMeshActor` du monde tels que `IsSmallDecor(2 * Bounds.BoxExtent.GetMax(), RG_SMALL_SCENERY_METERS)` ; classement une fois, à la première image active.
- Ombres : `ConfigureCapture` pose `Capture.ShowFlags.SetDynamicShadows(RacingRender::Decided(RG_HOST_RENDER_SETTING_MIRROR_SHADOWS) != 0)`.
- Contrôle explicite : `IsSmallDecor` compare à la constante publiée, pas de formule recopiée ; vérifier que « frontière : formules en double » passe, sinon `Bloqué (échec : …)`.
- Journal `RG_MIRROR` : ajouter `cadence_due`, `petits=<n>`, `ombres=<0|1>`.
