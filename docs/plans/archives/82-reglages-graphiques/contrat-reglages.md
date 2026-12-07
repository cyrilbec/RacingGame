# Contrat — réglages graphiques fins

Lu par les prompts 01, 02, 03, 06. Un prompt peut ajouter un réglage en fin d'énumération, jamais renommer ni réordonner.

## Contrat (`src/RacingGame.Host.Contract/HostRenderData.cs`)

- `public enum HostRenderSetting` : rang = valeur, jamais réordonnée (tableau ci-dessous).
- `public static class HostRenderSettingValues { public const int Auto = -1; }` (constante seule, pas de logique : `RG1005`).
- `IHostRenderSettings` : `[NativeExport("rg_host_render_setting")] int RenderSetting(HostRenderSetting setting);` : valeur choisie, ou `Auto`.
- Applicabilité : nom préfixé `Godot` = Godot seul ; `Unreal` = Unreal seul ; sinon tous les moteurs. Colonne « Par » : `hôte` = appliqué par l'hôte seul (aucun `case` dans un client), `clients` = appliqué par chaque client concerné.

## Réglages

| Rang | Nom | Groupe | Libellé | Choix (valeur : libellé), toujours précédés de `auto` « Préréglage » ; Par |
|---|---|---|---|---|
| 0 | `ResolutionScale` | `render-image` | Échelle de rendu | 50, 59, 67, 77, 85, 100 : « N % » |
| 1 | `ShadowQuality` | `render-light` | Qualité des ombres | 0 Bas, 1 Moyen, 2 Haut, 3 Ultra |
| 2 | `GlobalIllumination` | `render-light` | Éclairage global | 0 Coupé, 1 Bas, 2 Haut, 3 Ultra |
| 3 | `ReflectionQuality` | `render-light` | Qualité des reflets | 0 Bas, 1 Moyen, 2 Haut, 3 Ultra |
| 4 | `VegetationDistance` | `render-world` | Distance de la végétation | 50, 75, 100, 150, 200 : « N % du préréglage » |
| 5 | `GrassDensity` | `render-world` | Densité de l'herbe | 0, 25, 50, 75, 100 : « N % du préréglage » |
| 6 | `ParticleDensity` | `render-world` | Densité des particules | 25, 50, 100, 150 : « N % » ; hôte |
| 7 | `FrameRateLimit` | `render-image` | Limite d'images | 0 Aucune, 30, 60, 90, 120, 144, 165, 240 : « N i/s » |
| 8 | `VerticalSync` | `render-image` | Synchronisation verticale | 0 Coupée, 1 Active |
| 9 | `GodotShadowDistance` | `render-light` | Distance des ombres | 150, 200, 325, 500, 800 : « N m » |
| 10 | `GodotUpscaler` | `render-image` | Mise à l'échelle | 0 Bilinéaire, 1 FSR 1, 2 FSR 2 |
| 11 | `GodotAntiAliasing` | `render-image` | Anticrénelage | 0 Aucun, 1 FXAA, 2 SMAA, 3 MSAA 2x, 4 MSAA 4x, 5 TAA |
| 12 | `UnrealAntiAliasing` | `render-image` | Anticrénelage | 0 Aucun, 1 FXAA, 2 TAA, 4 TSR |
| 13 | `UnrealDlss` | `render-image` | DLSS (si présent) | 0 Coupé, 1 Actif |
| 14 | `UnrealFrameGeneration` | `render-image` | Génération d'images | 1 Coupée, 2 « x2 », 3 « x3 », 4 « x4 » |
| 15 | `UnrealHardwareRayTracing` | `render-light` | Lancer de rayons matériel | 0 Coupé, 1 Actif |
| 16 | `UnrealVirtualShadowMaps` | `render-light` | Ombres virtuelles | 0 Coupées, 1 Actives |
| 17 | `UnrealTextureQuality` | `render-image` | Qualité des textures | 0 Bas, 1 Moyen, 2 Haut, 3 Ultra |
| 18 | `UnrealPostProcessQuality` | `render-image` | Qualité du post-traitement | 0 Bas, 1 Moyen, 2 Haut, 3 Ultra |
| 19 | `SprayRange` | `render-world` | Portée des gerbes | 40, 80, 120 : « N m » ; hôte |
| 20 | `EmitterCapacity` | `render-world` | Capacité des émetteurs | 50, 100, 200 : « N % » ; hôte |
| 21 | `ParticleCollision` | `render-world` | Collision des grains et mottes | 0 Aucune, 1 Simple, 2 Complète |
| 22 | `ParticleLighting` | `render-world` | Éclairage des poussières et débris | 0 Coupé, 1 Actif ; hôte |
| 23 | `ParticleSoftFade` | `render-world` | Fondu de proximité des particules | 0 Coupé, 1 Actif |

Lignes sans « hôte » : appliquées par les clients. Rangs 19-23 et nouvelle forme du rang 6 : contrat du plan 81 (`docs/plans/archives/81-particules-natives/contrat-reglages-82.md`).

## Effets réservés à Godot

`RenderSettingTable.GodotOnlyEffects` : `AlphaHash`, `Sdfgi`, `RoadProbes`, `SurfaceFamilies`, `FarShadows`, `Ssil`, `WindImpostors`. Leur `render.fx.*` est caché (`Visible` faux) pour un autre moteur ; les autres effets sont visibles partout.

## Hôte (`src/RacingGame.Host`)

- `internal static class RenderSettingTable` (`Options/RenderSettingTable.cs`) : par réglage `Group`, `Label`, `IReadOnlyList<OptionChoice> Choices` (sans `auto`) ; `bool AppliesTo(HostRenderSetting, HostEngine)` (règle du préfixe) ; `bool IsAllowed(HostRenderSetting, int)` ; `GodotOnlyEffects` ; `bool AppliedByHost(HostRenderSetting)` (rangs 6, 19, 20, 22).
- `int RenderSettingTable.Effective(HostRenderSetting, HostRenderQuality, int stored)` : `stored` s'il n'est pas `Auto`, sinon la valeur du préréglage, pour les seuls réglages appliqués par l'hôte : `ParticleDensity` Bas 25, Moyen 50, Haut 100, Ultra 150 ; `EmitterCapacity` 50, 100, 100, 200 ; `SprayRange` 80 ; `ParticleLighting` 1.
- `render-settings.json` : champ ajouté `settings` (objet `{ "<Nom>": entier }`, absent = `Auto`) ; `Version` reste 1. `RenderSettingsFile.Settings` : `Dictionary<string, int>?`.
- `HostSettings.RenderSetting(s)` : valeur du fichier si `IsAllowed`, sinon `Auto`. `HostSettings.SetRenderSetting(s, v)` : `Auto` retire la clé ; valeur hors choix refusée (`false`).

## Catalogue et launcher

- Id : `render.set.<nom>`, nom en snake_case (règle de `NativeHeaderWriter.Snake`) (`render.set.resolution_scale`, `render.set.godot_upscaler`) ; `OptionKind.Choice`, `OptionApply.NextStart`, groupe et libellé du tableau ; choix = `auto` « Préréglage » puis les valeurs en texte invariant (`"85"`) ; `Visible` = `AppliesTo(réglage, _content.Engine)`.
- Groupes ajoutés à `OptionCatalog.AllGroups` après `render` : `render-image` « Image », `render-light` « Lumière et ombres », `render-world` « Décor et particules ».
- Launcher : page « Graphismes » = `OptionReader(catalog, ["render", "render-image", "render-light", "render-world"])` ; `render` retiré de la page « Partie ».

## API C

- `RG_API int32_t rg_host_render_setting(rg_host* h, int32_t setting);` : valeur ≥ 0, `-1` = préréglage, `-2` = erreur (poignée nulle, rang hors énumération).
- `rg_host.h` : `#define RG_RENDER_AUTO -1` ; `RG_API_VERSION` 22 (21 après le plan 81 ; une fois, prompt 01), de même `Exports.ApiVersionValue`.
- `rg_frame_view.h` (généré) : `RG_HOST_RENDER_SETTING_<NOM>` et `RG_HOST_RENDER_EFFECT_<NOM>` pour toutes les valeurs (`HeaderGenerator`, énumérations ajoutées explicitement).
