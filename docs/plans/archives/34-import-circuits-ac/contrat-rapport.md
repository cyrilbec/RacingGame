# Contrat — rapport d'import et avertissements

Lu par les prompts 02, 03 et 06. Option nouvelle de `import_ac_track.py` : `--report <fichier.json>`, écrit à la fin d'un import réussi (aucun fichier si l'outil s'arrête en erreur). Dossiers parents créés au besoin. Écriture par `write_json` (UTF-8, indentation 2).

```json
{
  "schema": 1,
  "id": "fixture_ring",
  "layout": "",
  "mode": "loop",
  "warnings": ["..."],
  "unknownSurfaceKeys": {"FOO": 0.6},
  "droppedMeshKeys": ["BAR"],
  "contactFaces": {"Asphalt": 144, "Curb": 144, "Grass": 144},
  "obstacles": 72,
  "routeLengthMeters": 640.0,
  "timing": {},
  "visual": "fixture_ring.glb",
  "visualBytes": 0,
  "terrainBytes": 0,
  "seconds": {"geometry": 0.0, "visual": 0.0, "total": 0.0}
}
```

- `layout` : layout retenu (`""` si data/ à la racine). `mode` : `loop` si la route construite est bouclée, sinon `point-to-point` (décision de `build_route`, quelle que soit l'option `--mode`).
- `warnings` : `Report.warnings` dans l'ordre. `timing` : copie de l'objet écrit dans `stage.json`. `routeLengthMeters` : longueur de `route.json` (dernière abscisse).
- `contactFaces` : le dictionnaire déjà calculé dans `main` (`counts`). `obstacles` : nombre de boîtes écrites.
- `seconds` : `time.perf_counter()` ; `geometry` = lecture KN5 à écriture de `obstacles.json`, `visual` = export du GLB, `total` = tout l'import.

Avertissements (texte exact, préfixe `AVERTISSEMENT : ` ajouté par `Report.warn`) :

| Cas | Texte |
|---|---|
| Clés inconnues mais dans `surfaces.ini` (déjà existant, à faire fonctionner) | `Clés de surface inconnues, classées d'après le frottement : FOO (mu=0.6). Utiliser --surface-map.` |
| Maillage `1KEY` dont la clé n'est ni dans `surfaces.ini` ni dans la table, ni `WALL` | `Maillages physiques ignorés, clé absente de surfaces.ini et de la table : BAR. Utiliser --surface-map.` |
| `ROTATION` non nulle dans `models*.ini` | `deco.kn5 : ROTATION=0,90,0 ignorée (seule POSITION est appliquée).` |

Clés listées en ordre alphabétique, séparées par `, `. Un maillage écarté n'entre ni dans le contact ni dans les murs.
