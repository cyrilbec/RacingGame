# Contrat — réglages décidés par l'hôte

Lu par les prompts 03, 05, 06, 07. Source unique des préréglages : `RenderSettingTable` (hôte). Aucun client ne recopie ces valeurs.

## Rangs

Ajouter à `HostRenderSetting` : `MirrorCadence` 111, `MirrorContent` 112, `MirrorShadows` 113, `StaticShadows` 114, `SunShadowCascades` 115, `SunShadowDistance` 116. Commentaire : 117 à 120 réservés au plan 132, 121 au plan 133. Aucun renommage ni changement de rang.

## Nouvelles lignes de `RenderSettingTable` (groupe ; libellé ; choix `id` = libellé)

| Réglage | Groupe | Libellé | Choix |
|---|---|---|---|
| `MirrorCadence` | Mirrors | Cadence des rétroviseurs | 1 À chaque image, 2 Une image sur 2, 3 Une image sur 3 |
| `MirrorContent` | Mirrors | Contenu des rétroviseurs | 0 Tout le décor, 1 Piste, voitures et grands volumes |
| `MirrorShadows` | Mirrors | Ombres dans les rétroviseurs | 0 Coupées, 1 Actives |
| `StaticShadows` | Light | Ombres des objets fixes | 0 Temps réel, 1 Précalculées si fournies |
| `SunShadowCascades` | Light | Cascades des ombres du soleil | 1, 2, 4 |
| `SunShadowDistance` | Light | Distance des ombres du soleil | 80, 150, 200, 325, 500 m |

Choix modifié : `GodotBodyReflectionRefresh` devient 0 Figé après le premier rendu, 1 À chaque image, 2 Une image sur 2, 4 Une image sur 4, 6 Une image sur 6 (ids 0, 1, 2, 4, 6).

## Préréglages décidés (Bas, Moyen, Haut, Ultra)

| Réglage | Godot | Unreal |
|---|---|---|
| `ResolutionScale` | 50, 59, 67, 77 | 50, 59, 67, 100 |
| `GodotUpscaler` (0 bilinéaire, 1 FSR 1, 2 FSR 2) | 1, 2, 2, 2 | sans objet |
| `FrameRateLimit` | 60, 90, 120, 0 | 60, 90, 120, 0 |
| `GodotMirrorResolution`, `UnrealMirrorResolution` | 50, 75, 75, 100 | idem (propre à son moteur) |
| `GodotBodyReflectionRefresh` | 0, 6, 6, 2 | sans objet |
| `MirrorCadence` | 3, 2, 2, 1 | 3, 2, 2, 1 |
| `MirrorContent` | 1, 1, 1, 0 | 1, 1, 1, 0 |
| `MirrorShadows` | 0, 0, 0, 1 | 0, 0, 0, 1 |
| `StaticShadows` | 1, 1, 1, 0 | 1, 1, 1, 0 |
| `SunShadowCascades` | 2, 2, 2, 4 | 2, 2, 2, 4 |
| `SunShadowDistance` | 80, 150, 150, 325 | 80, 150, 150, 325 |

Valeurs de départ, revues par la dernière mesure de chaque plan. Les autres préréglages (copies d'affichage, `AppliedByHost` existants) ne changent pas ; `ResolutionScale` et `FrameRateLimit` quittent `UnrealPreset`.

## Décision par l'hôte

- `RenderSettingTable.Effective(setting, quality, stored, engine)` rend `stored` s'il est choisi, sinon le préréglage ci-dessus ; `Auto` seulement pour un réglage que l'hôte ne décide pas. `PresetValue` s'appuie sur la même table (plus de copie pour ces réglages).
- `AppliedByHost` gagne `MirrorCadence` (prompt 03) et `GodotBodyReflectionRefresh` (prompt 04, quand Godot obéit à `ProbeDue`) : l'hôte les applique par le planning. `IsDecidedByHost(setting)` = `AppliedByHost` ou l'un des réglages du tableau ci-dessus (les clients appliquent la valeur décidée).
- Contrat : `IHostRenderSettings.EffectiveRenderSetting(HostRenderSetting)` avec `[NativeExport("rg_host_render_setting_effective")]` ; export natif de même forme que `rg_host_render_setting` (poignée nulle ou rang inconnu : -2). `HostSettings.Open(dossier, moteur = Godot)` porte le moteur. Réglage hors moteur : `Auto`. `RG_API_VERSION` 29.
- Sous Godot, `EffectiveRenderSetting(SunShadowDistance)` rend la valeur finale : `GodotShadowDistance` s'il est choisi, sinon le choix ou le préréglage de `SunShadowDistance`. Test de la preuve 1 étendu à cette priorité ; Unreal inchangé.
- Lecture client : une fois au chargement, comme le cache actuel (jamais par image).

## Application par les clients

- Godot (`RenderSettingsApply`, accesseur `Decided(setting)` lisant l'export, mis en cache) : `ResolutionScale` -> `Scaling3DScale = valeur / 100` ; `GodotUpscaler` -> `Scaling3DMode` (`Pick` existant) ; `FrameRateLimit` -> `Engine.MaxFps`, sauf `DisplayServer.GetName() == "headless"` ; `GodotMirrorResolution` lu par `VehicleMirrors` ; `SunShadowCascades` -> `DirectionalShadowMode` (1 orthogonal, 2 deux découpes, 4 quatre) ; `SunShadowDistance` -> `DirectionalShadowMaxDistance` (valeur finale décidée par l'hôte, le client applique seulement). `MirrorContent`, `MirrorShadows`, `StaticShadows` : `case` avec `break` et commentaire « lu par … (plan 130 ou 131) ». Supprimer de `RenderQualitySettings.Apply` les lignes `Scaling3DMode`, `Scaling3DScale` et `DirectionalShadowMaxDistance` ; `BodyProbeInterval` et le `case GodotBodyReflectionRefresh` disparaissent au prompt 04.
- Unreal (`RacingRender::Decided(id)`, chargé comme `SetSetting`) : `ResolutionScale` -> `r.ScreenPercentage` dans `ApplyQuality` (colonne `ScreenPercentage` supprimée) ; `FrameRateLimit` -> `t.MaxFPS` ; `UnrealMirrorResolution` lu par `RacingMirrors` ; `SunShadowCascades` -> `r.Shadow.CSM.MaxCascades` et propriété du soleil ; `SunShadowDistance` -> distance de la lumière du soleil (mètres vers centimètres, conversion existante). Mêmes `case` neutres pour les trois autres.
- Les deux clients : aucune table de préréglage, aucune formule recopiée ; `doublons-formules.txt` ne grossit pas.

## Règles `OptionCatalog.RenderRules` ajoutées

- `StaticShadows` (tous moteurs) : « Sans effet : aucun précalcul d'ombres fourni » (plan 131 retire la ligne).
- `MirrorShadows` sous Godot : « Sans effet sous Godot : pas de coupure d'ombre par caméra » (plan 130 retire la ligne si la faisabilité est prouvée).
- `SunShadowDistance` sous Godot : « Sans effet : « Distance des ombres » (Godot) est fixée » quand `GodotShadowDistance` est choisi (priorité décidée par l'hôte).

## Aide (`OptionHelp`)

Une description et un coût pour chaque nouvel `render.set.<snake>` (`mirror_cadence`, `mirror_content`, `mirror_shadows`, `static_shadows`, `sun_shadow_cascades`, `sun_shadow_distance`) ; mise à jour des textes de `resolution_scale`, `godot_upscaler`, `frame_rate_limit`, `godot_mirror_resolution`, `unreal_mirror_resolution`, `godot_body_reflection_refresh` (préréglage décidé par l'hôte, nouveaux choix).
