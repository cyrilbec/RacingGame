# Contrat — réglages du plan 86

Lu par les prompts 02 à 08. Forme et règles du plan 82 (`HostRenderSetting`, `RenderSettingTable`, préfixe `Unreal` = Unreal seul, sans préfixe = les deux moteurs, `auto` « Préréglage » en tête). Aucun n'est appliqué par l'hôte.

## Rangs

`F` = rang de `UnrealRayReconstruction` si le plan 85 est déjà intégré à la base, sinon premier rang libre de `HostRenderSetting` (24 si le plan 82 n'a rien ajouté au-delà de 23). Ce plan prend `F+12` à `F+17` (valeurs explicites) ; `F` à `F+11` appartiennent au plan 85, ne pas les déclarer. Sonde S5 négative : `UnrealNaniteDisplacement` et `UnrealDisplacementDetail` non déclarés, commentaire `// F+k <Nom> : réservé, sonde négative`.

## Réglages

Préréglage = valeur appliquée par le client quand le réglage vaut `Auto`, colonnes Bas / Moyen / Haut / Ultra.

| Rang | Nom | Groupe | Libellé | Choix (valeur : libellé) | B / M / H / U |
|---|---|---|---|---|---|
| F+12 | `UnrealScannedSurfaces` | `render-world` | Matériaux scannés du sol | 0 D'origine, 1 Scannés | 0 / 1 / 1 / 1 |
| F+13 | `UnrealNaniteDisplacement` | `render-world` | Relief du sol | 0 Coupé, 1 Hors piste, 2 Partout | 0 / 0 / 2 / 2 |
| F+14 | `UnrealDisplacementDetail` | `render-world` | Finesse du relief | 0 Bas, 1 Moyen, 2 Haut | 0 / 0 / 1 / 2 |
| F+15 | `UnrealTracksideScatter` | `render-world` | Cailloux et débris en bord de piste | 0, 50, 100, 150 : « N % » | 0 / 50 / 100 / 150 |
| F+16 | `UnrealLeafTransmission` | `render-world` | Lumière à travers les feuilles | 0 Coupée, 1 Active | 0 / 1 / 1 / 1 |
| F+17 | `GrassVariation` | `render-world` | Variation de l'herbe | 0 Uniforme, 1 Variée | 0 / 1 / 1 / 1 |

## Hôte et clients

- `HostRenderData.cs` : valeurs explicites en fin d'énumération ; `RenderSettingTable` : groupe, libellé, choix ; `AppliedByHost` faux.
- Unreal : un `case RG_HOST_RENDER_SETTING_<NOM>:` d'une ligne par réglage dans `RacingRender::ApplySettings` (`RacingRenderSettings.cpp`), appelant le fichier propre au prompt ; Godot (`GrassVariation` seul) : un `case` d'une ligne dans `RenderSettingsApply`.
- Journal : chaque réglage dans la ligne `RG_RENDER_SETTINGS` existante.
