# Contrat — réglages du plan 85

Lu par les prompts 02 à 08. Forme et règles du plan 82 (`HostRenderSetting`, `RenderSettingTable`, préfixe `Unreal` = Unreal seul, sans préfixe = les deux moteurs, `auto` « Préréglage » en tête des choix). Aucun n'est appliqué par l'hôte.

## Rangs

`F` = premier rang libre de `HostRenderSetting` sur la base (24 si le plan 82 n'a rien ajouté au-delà de 23). Ce plan prend `F` à `F+11` ; `F+12` à `F+17` sont réservés au plan 86 (ne pas les utiliser). Un réglage dont la sonde (`contrat-sondes.md`) est négative n'est pas déclaré : une ligne de commentaire `// F+k <Nom> : réservé, sonde négative` garde son rang.

## Réglages

Préréglage = valeur appliquée par le client quand le réglage vaut `Auto`, colonnes Bas / Moyen / Haut / Ultra.

| Rang | Nom | Groupe | Libellé | Choix (valeur : libellé) | B / M / H / U |
|---|---|---|---|---|---|
| F | `UnrealRayReconstruction` | `render-light` | Débruitage DLSS des rayons | 0 Coupé, 1 Actif | 0 / 0 / 1 / 1 |
| F+1 | `UnrealReflectionLighting` | `render-light` | Éclairage des reflets | 0 Cache de surface, 1 Reflets réels, 2 Éclairage réel complet | 0 / 0 / 1 / 2 |
| F+2 | `UnrealReflectionBounces` | `render-light` | Rebonds des reflets | 1, 2, 4 : « N » | 1 / 1 / 2 / 4 |
| F+3 | `UnrealTranslucentReflections` | `render-light` | Reflets des vitrages | 0 Coupés, 1 Actifs | 0 / 0 / 1 / 1 |
| F+4 | `ColorLut` | `render-image` | Étalonnage | 0 Neutre, 1 Diffusion, 2 Film | 1 / 1 / 1 / 1 |
| F+5 | `LensEffects` | `render-image` | Effets d'objectif | 0 Coupés, 1 Discrets, 2 Marqués | 0 / 1 / 1 / 2 |
| F+6 | `UnrealBloomMethod` | `render-image` | Halo lumineux | 0 Standard, 1 Convolution | 0 / 0 / 1 / 1 |
| F+7 | `DepthOfField` | `render-image` | Profondeur de champ | 0 Coupée, 1 Ralentis, 2 Ralentis et vue intérieure | 0 / 1 / 2 / 2 |
| F+8 | `VolumetricFogQuality` | `render-light` | Qualité du brouillard volumétrique | 0 Bas, 1 Moyen, 2 Haut, 3 Ultra | 0 / 1 / 2 / 3 |
| F+9 | `LightShafts` | `render-light` | Rayons de soleil | 0 Coupés, 1 Actifs | 0 / 1 / 1 / 1 |
| F+10 | `ExhaustHaze` | `render-world` | Air chaud des échappements | 0 Coupé, 1 Actif | 0 / 0 / 1 / 1 |
| F+11 | `UnrealVolumetricParticles` | `render-world` | Fumée volumétrique | 0 Sprites, 1 Volumes | 0 / 0 / 1 / 1 |

Les interrupteurs existants gardent la main : `VolumetricFog` coupé = ni brouillard ni rayons ; `ColorGrade` reste l'étalonnage de base, `ColorLut` s'y ajoute ; `MotionBlur`, `FilmFinish` inchangés.

## Hôte

- `HostRenderData.cs` : valeurs explicites (`UnrealRayReconstruction = F,` …), ajoutées en fin.
- `RenderSettingTable` : groupe, libellé, choix du tableau ; `AppliedByHost` faux pour tous.
- Constantes générées `RG_HOST_RENDER_SETTING_<NOM>` (snake majuscule, règle de `NativeHeaderWriter.Snake`).

## Clients

- Unreal : un `case RG_HOST_RENDER_SETTING_<NOM>:` par réglage dans `RacingRender::ApplySettings` (`RacingRenderSettings.cpp`, plan 82), d'une ligne, qui appelle la fonction du fichier propre au prompt ; `Auto` → valeur de préréglage du tableau (index `GQuality`).
- Godot (réglages sans préfixe) : un `case HostRenderSetting.<Nom>:` dans `RenderSettingsApply` (plan 82), d'une ligne, même principe.
- Journal : chaque réglage figure dans la ligne `RG_RENDER_SETTINGS` existante.
