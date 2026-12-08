# Contrat — quatre réglages Unreal

Lu par le prompt 01.

`HostRenderSetting` (`src/RacingGame.Host.Contract/HostRenderData.cs`), valeurs explicites ; le rang 45 reste libre (autre chantier) :

| Membre | Rang | Groupe, libellé (`RenderSettingTable`, liste `sparse`) | Choix |
|---|---|---|---|
| `UnrealReflex` | 46 | `Image`, « NVIDIA Reflex » | `Levels("Coupé", "Actif", "Actif + boost")` |
| `UnrealDynamicResolution` | 47 | `Image`, « Résolution dynamique » | `0` « Coupée », puis `Format("{0} i/s", 60, 90, 120, 144, 180)` |
| `UnrealMegaLights` | 48 | `Light`, « MegaLights » | `Levels("Coupé", "Actif")` |
| `UnrealHdr` | 49 | `Image`, « Sortie HDR » | `0` « Coupée », puis `Format("{0} nits", 400, 600, 1000, 2000)` |

- Le préfixe `Unreal` suffit à les masquer sous Godot. `AppliedByHost` et `Effective` inchangés : « Préréglage » (-1) est résolu par le client.
- En-tête C : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` (ne pas éditer `rg_frame_view.h` à la main). Version inchangée.
- Le menu du lanceur est construit depuis le catalogue d'options : aucun code d'interface à écrire.
- Côté Unreal : `RacingHostSubsystem.cpp` ~646 (ajouter les 4 `RG_HOST_RENDER_SETTING_UNREAL_*` à la liste des rangs non contigus) ; `RacingRenderSettings.cpp` ~58-134 (4 lignes dans `Applied[]`, 4 `case … : break;   // RacingPerf::Apply`).
