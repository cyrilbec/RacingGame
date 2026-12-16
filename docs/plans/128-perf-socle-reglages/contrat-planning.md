# Contrat — planning de rafraîchissement et petit décor

Lu par les prompts 04, 05, 06.

## `FrameView.RenderSchedule` (version 26)

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct RenderScheduleView
{
    public uint Frame;      // images publiées depuis l'ouverture de la séance ou le dernier Reset ; 0 à la première
    public byte MirrorsDue; // 1 : les rétroviseurs peuvent être redessinés cette image
    public byte ProbeDue;   // 1 : le cube de reflet de la carrosserie est à redessiner (sonde propre à Godot)
}
```

Champ `public RenderScheduleView RenderSchedule;` en fin de `FrameView`, commentaire « (version 26) » ; `CurrentVersion` passe de 25 à 26. En C : `rg_render_schedule_view render_schedule` (`frame`, `mirrors_due`, `probe_due`), taille 8, par `HeaderGenerator --write`.

## Module de l'hôte

`RenderScheduleFeature` (`src/RacingGame.Host/Features/`), `IHostFeature` et `IResettableFeature`, seul écrivain du bloc, entrée `render-schedule` dans `HostFeatures.All` (budget 5 µs, 0,01), fabrique toujours composée. Lit au départ de la séance par `context.EffectiveRender` : `c` = `MirrorCadence` (borné à 1..3, `Auto` -> 1) ; `p` = `GodotBodyReflectionRefresh` si le moteur est Godot (`Auto` -> 2), sinon 0 et `ProbeDue` reste 0. Le moteur vient de `context.Options.Content.Engine`.

À chaque `Publish` (aucune allocation) avec `f` = compteur interne, avant incrément :

```
MirrorsDue = (f % c == 0) ? 1 : 0
phase      = (c > 1 && p > 1) ? 1 : 0
ProbeDue   = (engine == Godot && (f == 0 || (p > 0 && f % p == phase))) ? 1 : 0
Frame      = f ; puis f = f + 1 (retour à 0 après uint.MaxValue)
```

`p` = 0 : sonde figée, due à la seule image 0. `Reset()` remet `f` à 0.

Cas de référence, images 0 à 5 (c, p : images où `MirrorsDue` ; images où `ProbeDue`) : (1, 1) : toutes ; toutes. (2, 2) : 0, 2, 4 ; 0, 1, 3, 5. (2, 6) : 0, 2, 4 ; 0, 1. (3, 2) : 0, 3 ; 0, 1, 3, 5. (2, 0) : 0, 2, 4 ; 0. Pour c = 2 et p pair ou nul, aucune image après la 0 ne porte les deux.

## Registre et lectures

- Entrée `FeatureRegistry` : données `aucune`, lecture Godot `src/clients/RacingGame.Client.Godot/Assembly/RenderScheduleState.cs`, scénario = `DisplayName` exact du test d'alternance, ancre `src/RacingGame.Host/README.md#présentation-hostpresentation`.
- Godot : `RenderScheduleState.Present(in RenderScheduleView)` appelé dans `RacingGameRoot` après `SeasonLook.Present` ; garde `Frame`, `MirrorsDue`, `ProbeDue` en propriétés statiques. `VehicleView.Cockpit.UpdateBodyProbe` redessine quand `ProbeDue` est vrai (à la place du compteur).
- Unreal : `RacingRenderSchedule.h/.cpp` (`RacingRender::PresentSchedule(const rg_render_schedule_view&)`, `MirrorsDue()`, `Frame()`), appelé là où le client lit la vue ; ne lit pas `probe_due` : `ClientRegistry.NotRead["Unreal"]["RenderSchedule.ProbeDue"] = "[contrat] sonde de carrosserie propre à Godot"`.

## `SmallSceneryMeters`

`SceneRules.SmallSceneryMeters = 10f` (cœur, valeur actuelle du client Godot), copie `SceneConstants.SmallSceneryMeters`, macro `RG_SMALL_SCENERY_METERS 10` dans `rg_host.h` (comme `RG_RIBBON_CELL_METERS`), scénarios « contrat d'hôte : constantes de scène » et natif de constantes à jour. Godot : `StageMaterials.SmallSceneryMeters` supprimée, lecture de `SceneConstants.SmallSceneryMeters`. Unreal : lu au plan 130.
