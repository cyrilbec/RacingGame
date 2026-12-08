# Contrat — ressources Poly Haven

Lu par les prompts 03, 04, 06.

## Manifeste : `tools/unreal/polyhaven.json` (versionné)

`{ "version": 1, "assets": [ { "role": "<rôle>", "id": "<id Poly Haven>", "type": "texture|model", "resolution": "2k", "files": { "<carte>": { "url": "…", "sha256": "…" } } } ] }`

## Rôles et sélection

Sélection faite une fois par `tools/unreal/fetch-polyhaven.ps1 -Select` (puis figée) : pour chaque rôle, `GET https://api.polyhaven.com/assets?t=<type>&c=<catégorie>`, filtrer par étiquettes, trier par `download_count` décroissant, prendre les `n` premiers.

| Rôle | Type | Catégorie | Étiquettes (une au moins) | n |
|---|---|---|---|---|
| `asphalt` | texture | `asphalt` | road, asphalt | 1 |
| `kerb_paint` | texture | `asphalt` | painted, road | 1 |
| `grass_ground` | texture | `terrain` | grass, ground | 1 |
| `dirt` | texture | `terrain` | dirt, soil | 1 |
| `gravel` | texture | `terrain` | gravel, pebbles | 1 |
| `rocks` | model | `nature` | rock, stone | 3 |

Cartes de texture : diffuse (`Diffuse`), normale DirectX (`nor_dx`), rugosité (`Rough`), déplacement (`Displacement`), noms exacts selon S6 ; format PNG, `2k`. Modèles : glTF `1k`.

## Fichiers

- Dossier : `<magasin>/polyhaven/<id>/` (`<magasin>` = `Store` de `Get-AssetContext`, `tools/content/AssetStore.psm1`), partagé par tous les worktrees, jamais dans git.
- `fetch-polyhaven.ps1` (sans `-Select`) : télécharge ce qui manque, vérifie chaque `sha256`, code 1 si écart ; idempotent ; `-Check` : signale sans télécharger.
- Crédits : `tools/unreal/polyhaven-credits.md` (id, auteur, licence CC0), régénéré par `-Select`.
- Import Unreal : `/Game/Imported/PolyHaven/<rôle>/` (textures : normale en `TC_Normalmap`, déplacement et rugosité linéaires).
