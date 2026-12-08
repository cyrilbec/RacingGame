# Contrat : sondes des plans 88 et 90

Résultats écrits dans `docs/plans/etudes/heure-nuit-saisons-sondes.md` (une section par sonde, chiffres et conclusion en 10 lignes au plus). Aucun code de jeu conservé : scènes et scripts de mesure dans `tools/` seulement, ou supprimés.

## Sonde A — coût des lumières la nuit (prompt 09)

- Conditions : 3440×1440 plein écran si possible (sinon annoncer la résolution), préréglage Haut, Long Beach, mode Date 2026-06-21 23:00, sec puis pluie forte. Banc seul sur la machine.
- Godot : `OmniLight3D`/`SpotLight3D` ajoutées par un script de mesure (`tools/godot/measure_night_lights.gd`), modèle `tools/godot/measure_windscreen_gpu.gd` pour la mesure `gpu_ms`. Paliers : 0, 8, 32, 64 projecteurs sans ombre ; 1, 2, 4, 8 avec ombre ; 48 ponctuelles de circuit.
- Unreal : mêmes paliers via une commande de diagnostic temporaire ou un acteur de test, mesure par `stat gpu` ou `RacingCapture.cpp` (`gpu_ms`), MegaLights désactivé puis activé.
- Sortie : tableau `gpu_ms` par palier et par moteur ; plafonds recommandés pour tenir le budget de nuit (cas courant ≤ +1,0 ms, pire cas ≤ +2,5 ms).

## Sonde B — végétation saisonnière et lointaine (prompt 10)

- Essences caduques : `tulip_poplar`, `sweetgum`, `hickory`, `slender_oak`, `plane_tree`, `lombardy_poplar`, plus `jacaranda` (floraison) et `live_oak` (pousse printanière). Pour chacune, par lecture des GLB (script Blender en arrière-plan ou `pygltflib`) : surfaces du feuillage séparées du bois (oui ou non), géométrie de branches sous le feuillage (nombre de triangles, présence de rameaux fins), matériau ou atlas du feuillage partagé.
- Outil de cuisson des imposteurs : réutilisable pour un état « nu » sans changement (oui ou non, fichier et fonction).
- Forêts lointaines : comment Road Atlanta et Imola représentent la végétation au-delà des arbres placés (textures du terrain lointain, `far_height.bin`, `dressing.json`, `horizon.json`) ; ce qu'il faudrait changer pour l'automne et l'hiver.
- Herbe : surfaces d'herbe identifiables (`MaterialClasses`, `ground.names`, `GrassBlades`) ; point d'injection d'un facteur de verdeur global.
- Sortie : tableau par essence (état actuel, travail pour « nu », « automne », « floraison ») et estimation corrigée du contenu (à comparer aux 22 variantes nues et 7 palettes de `contexte.md` du plan 87).
