# Contrat — fichier de lot et chaîne du GLB

Lu par les prompts 04, 06, 09.

## `tools/content/trackside/lots/<id>.json`

```json
{"stage":"sebring","stationStart":0,"stationEnd":5844,"pitchMeters":0.30,"heightMeters":0.008,
 "kerbs":{"material":"SEBRING_KERBS_1","teethV":[0.12,0.26],"plainV":0.32},
 "objects":{"stationStart":980,"stationEnd":1220,
   "families":{"SEBRING_TYRESTACKS_1":"tyres","SEBRING_TYREBARRIERFRONTS_1":"tyre_front",
               "SEBRING_ARMCO_BARRIERS_1":"armco","SEBRING_FENCEPOSTS_1":"fence"}}}
```

- Les constantes `KERB_MATERIAL`, `TEETH_V` (`build_kerbs.py`), `TEETH_V_PLAIN` (`kerb_teeth_mesh.py`) et `IMAGE_FAMILIES` (`place_objects.py`) disparaissent au profit de ces clés.
- `objects.stationStart/End` priment sur les bornes générales, qui ne servent alors qu'aux vibreurs.
- Sans clé `kerbs` : aucun vibreur, `kerbs.json` non écrit. Sans clé `objects` : aucun objet.
- `teethV: null` : tous les triangles du matériau sont des dents.

## Chaîne (inchangée, plan 58)

`./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` : annule la cuisson UV puis `extras.trackside`, applique les générateurs, recuit. Deux passes donnent le même fichier ; tout relevé lit l'état d'origine. Jamais `-Store` depuis un worktree. `obstacles.json` et `terrain.bin` ne changent jamais. Repères : GLB Y haut ; ISO `X = −z`, `Y = −x`, `Z = y`.
