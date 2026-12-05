# Contrat — hôtel de l'épingle

Lu par les prompts 28, 29.

## Bâtiment d'origine (mesuré le 2026-12-05)

Triangles des matériaux `SEBRING_HOTELWALL_1` et `SEBRING_HOTELWINDOWS_1` autour de la station 1992 : environ 5 600, emprise 62 × 108 m, 19 m de haut, au plus près à 64 m de l'axe, à l'extérieur de l'épingle (station 2011, rayon 28 m). Un second groupe des mêmes matériaux (station 3410, 198 m de l'axe) reste d'origine. D'autres matériaux (toit, portes, accessoires) peuvent appartenir au bâtiment : les inventorier dans son emprise.

## Objet `hotel_t7` (`content/trackside/hotel_t7/`)

- Script Blender `tools/content/blender/trackside/hotel.py`, lancé par `build-trackside-library.ps1` ; même emprise, mêmes hauteurs, mêmes orientations de façade que l'original (relevé exporté dans `tools/content/trackside/buildings/hotel_t7.footprint.json`).
- Fidèle à l'hôtel réel d'après les photos : fenêtres en retrait avec encadrements, vitres réfléchissantes, balcons avec garde-corps, corniches, toiture et équipements, entrée avec auvent, terrasse avec parasols. Aucune enseigne ni marque réelle.
- Textures procédurales ou CC0, 2048 px au plus ; aucune photo ni image du mod. `SOURCES.md`.
- `LOD0` ≤ 120 000 triangles, `LOD1` ≤ 25 000, `LOD2` ≤ 3 000 ; plusieurs matériaux permis.
- `assets.json` : clé facultative `"lodMeters":[150,400]` par objet (défaut : distances actuelles) ; distance prise au centre de l'objet.
- `hotel_t7.points.json` (même dossier que l'emprise) : `{"balconies":[[x,y,z],…],"terrace":[[x,y,z],…]}`, repère Godot après pose.

## Remplacement (chaîne réversible)

Lot `tools/content/trackside/lots/sebring.json`, clé `"buildings":[{"asset":"hotel_t7","materials":["SEBRING_HOTELWALL_1","SEBRING_HOTELWINDOWS_1"],"station":1992,"radiusMeters":80}]`. Générateur `tools/content/trackside/replace_building.py` appelé par `build_trackside.py` : retire les triangles et écrit l'instance (teinte blanche) dans `trackside.json`. Sans la clé : bâtiment d'origine. `obstacles.json` et `terrain.bin` inchangés.

## Porte qualité

Planche avant / après à 60 m et 150 m : le nouveau bâtiment doit être jugé meilleur sur les deux. Sinon retirer la clé `buildings` et le dire.
