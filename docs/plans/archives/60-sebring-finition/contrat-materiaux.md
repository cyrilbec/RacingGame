# Contrat — clés d'aspect par circuit

Lu par les prompts 07, 11, 13, 14, 15, 17, 23, 24. Un prompt peut ajouter une clé, pas en renommer.

## `content/stages/<id>/materials_look.json`

Clés existantes : `families` (`family`, `match` ; première gagnante), `opaque`, `road`, `hiddenNodes`. Clés ajoutées par ce plan, toutes facultatives ; **absentes, le rendu est identique à aujourd'hui** (autres circuits) :

| Clé | Effet |
|---|---|
| `"familiesMinQuality":"Haut"` | familles actives dès Haut (défaut : Ultra seul) |
| `"grass":{"style":2}` | nouvelle herbe et bordure de terre |
| `"grass":{"style":2,"tint":0.3}` | `tint` (0 à 0,5) : plages de teinte du sol de plusieurs centaines de mètres, sèches ou vertes (global `rg_ground_tint`, remis à 0 sans clé) |
| `"slabs":{"tint":0.08,"cells":{"ac_ml_7":[4,8]}}` | teinte propre à chaque dalle de béton (cellules de joints par tuile UV, par matériau multicouche) |
| `"look":{"exposure":1.3,"ssaoIntensity":…,"contactShadows":…}` | réglages de lumière propres au circuit |

Familles : `beton`, `metal`, `pneus` existantes ; à ajouter `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule`. Ajout : entrée dans `SurfaceFamily` et `All` (`SurfaceFamilies.cs` ~9-29), dossier `assets/textures/<nom>/` (`_diff_2k.jpg`, `_nor_gl_2k.jpg`, `_rough_2k.jpg`, CC0, `ATTRIBUTION.md`, mipmaps et compression VRAM dans les `.import`), shader `TrackSurface.gdshader` (uniforme `family`).

Le client ne lit que les fichiers du circuit et `RacingGame.Host`.
