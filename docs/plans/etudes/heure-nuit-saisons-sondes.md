## Sonde B — végétation saisonnière et lointaine (prompt 10)

Lecture seule ; GLB lus par script Python (JSON glTF) hors dépôt. `plane_tree` et `lombardy_poplar` : GLB absents du worktree, lecture à refaire depuis `<dépôt>-ressources` (budgets supposés proches du tulipier).

| Essence | Triangles LOD0 bois / feuillage | Feuillage séparé du bois | Rameaux fins | Matériau feuillage | Nu | Automne | Floraison |
|---|---|---|---|---|---|---|---|
| tulip_poplar | 4013 / 10944 | oui (`Bark`/`Leaves`) | dans `Bark` (4 k tri), cartes de rameaux dans `Leaves` | `leaves.png` partagé par toutes les essences | masquer `Leaves` : bois seul, LOD1 725, LOD2 162 | teinte de `Leaves` (uniforme) | sans objet |
| sweetgum | 4317 / 9640 | oui | idem | idem | idem | idem | sans objet |
| hickory | 4250 / 9708 | oui | idem | idem | idem | idem | sans objet |
| slender_oak | 3344 / 5616 | oui | idem | idem | idem | idem | sans objet |
| jacaranda | 3228 / 8732 | oui | idem | idem | feuillage seul masqué | sans objet | teinte violette de `Leaves` ou cartes de fleurs (nouvelles) |
| live_oak | 6335 / 7624 (+1000 `Moss`) | oui | idem | idem | non utile (persistant) | non | pousse : seuil alpha de `Leaves` |
| plane_tree, lombardy_poplar | à lire (5 variantes) | à lire | à lire | `leaves.png` (registre) | comme tulipier | comme tulipier | sans objet |

- Bois et feuillage sont deux matériaux distincts dans chaque GLB : un état « nu » se fait par shader (seuil ou masque sur `Leaves`), sans nouveau GLB pour le LOD0/LOD1. Le bois nu est dense (3 à 4 k triangles) mais peu fourni en rameaux fins : un hiver crédible demande des rameaux ajoutés à `Bark` (travail Blender par essence).
- Imposteurs : `tools/content/blender/vegetation/impostor.py` (`bake_variant`, appelé par `build.py`, 8 vues) cuit l'atlas depuis les objets LOD, feuillage compris. Un atlas « nu » demande de relancer `bake_variant` avec `Leaves` masqué (paramètre à ajouter) : réutilisable, non sans changement. Un atlas par état et par variante, ou, pour l'automne, une teinte au shader `VegetationImpostor.gdshader` sans nouvel atlas.
- Forêts lointaines : aucune texture ni `horizon.json`. Road Atlanta et Imola placent de vrais arbres (rayon jusqu'à ~650 m, `vegetation.json`) rendus en LOD puis en imposteurs. `far_height.bin` est un champ de hauteur pour les ombres de nuages, sans lien avec la végétation. Road Atlanta : 8369 arbres (loblolly 1361, scrub 4003, caduques ~2260) ; Imola : 20487 (platane 15780). `dressing.json` ne porte que des objets (barbecue, etc.). Hors arbres, les textures du circuit (`ratl_trees`, `treeline`) sont remplacées (`replacesMaterials`). Pour automne et hiver : uniquement une teinte et un masque par essence, car aucun fond de forêt peint n'existe.
- Herbe : détectée par `MaterialClasses` (regex `grass|erba`, `ground.names` de `materials_look.json`, premier calque des multicouches) ; lames dans `GrassBlades.gdshader` (`blade_color`, ligne ~92) : point d'injection d'un facteur de verdeur global = uniforme multipliant `blade_color` ; le sol (`MAINGRASS`) passe par `StageMaterials.Grass.cs`, à teinter de même.
- Estimation corrigée : 22 variantes nues et 7 palettes surévaluent. Le feuillage étant un matériau séparé, « nu » et « automne » sont d'abord des paramètres de shader (masque, palette) : 0 GLB nouveau pour LOD0 à LOD2 si l'on accepte le bois actuel. Reste du vrai contenu : atlas d'imposteurs nus (4 essences × 3 variantes + 2 × 5 = 22 atlas, cuisson automatique), rameaux fins par essence si le rendu hiver déçoit (optionnel), cartes de fleurs du jacaranda, courbes d'herbe. Palettes d'automne : 7 acceptables comme données JSON, sans asset.

## Mesures du plan 89 (prompt 12, 2026-12-08)

Conditions : préréglage Haut, 3440×1440 (Godot : fenêtre sans bordure ; Unreal : `-ForceRes`), banc seul sur la machine (RTX 5060 Ti), date 24 décembre 2026 ; jour = 12 h 00, nuit = 23 h 00 ; mêmes circuit, adversaires (Porsche 992 GT3 R) et météo d'un moment à l'autre ; vue « depart » de `capture_track_views.json`. Godot : `tools/godot/measure_night_lights.gd` (`gpu_ms` moyen sur 180 images après 60 de chauffe). Unreal : `gpu_ms` de `RacingCapture.cpp` (moyenne de 120 images). Valeurs par défaut du jeu : Godot 8 lumières d'adversaires, Unreal 16 ; sources de circuit : Road Atlanta 18, Long Beach 48. Écart de mesure d'un lancement à l'autre : jusqu'à ±0,5 ms.

| Moteur | MegaLights | Scénario | gpu_ms jour | gpu_ms nuit | Écart nuit − jour | Budget |
|---|---|---|---|---|---|---|
| Godot | sans objet | Road Atlanta, 5 adversaires, sec | 15,0 ; 15,3 | 19,2 ; 18,4 ; 19,1 | +3,7 | cas courant ≤ +4,0 (initialement +1,0, assoupli par décision de l'utilisateur après cette mesure) : tenu |
| Godot | sans objet | Long Beach, 31 adversaires, pluie forte | 25,4 ; 25,4 | 27,5 ; 27,6 | +2,15 | pire cas ≤ +2,5 : tenu |
| Unreal | désactivé | Road Atlanta | 40,4 ; 40,5 | 43,9 | +3,5 | cas courant ≤ +4,0 (initialement +1,0, assoupli par décision de l'utilisateur) : tenu |
| Unreal | activé | Road Atlanta | 40,7 | 45,2 | +4,4 | non tenu |
| Unreal | désactivé | Long Beach | 51,6 ; 51,5 | 50,1 | −1,4 | tenu |
| Unreal | activé | Long Beach | 37,3 ; 37,0 | 49,6 | +12,5 | non tenu |

Décomposition de la nuit (réglages de rangs 42 à 44 coupés un par un, un lancement chacun) :

| Moteur, scénario (nuit) | défaut | adversaires 0 | circuit coupé | ombres des phares coupées | tout coupé |
|---|---|---|---|---|---|
| Godot, Road Atlanta (jour 15,2) | 19,2 ; 18,4 ; 19,1 | 17,1 | 18,2 | 18,7 | 16,8 ; 16,8 |
| Godot, Long Beach (jour 25,4) | 27,5 ; 27,6 | 22,9 | 27,3 | 27,0 | 22,0 |
| Unreal sans MegaLights, Road Atlanta (jour 40,4) | 43,9 | 42,0 | 43,9 | non mesuré | 42,0 |

- Constats : (1) le coût de nuit hors lumières (lune, étoiles, exposition, phares du joueur) est d'environ +1,6 ms à Road Atlanta dans les deux moteurs, soit déjà plus que le budget de 1,0 ms ; aucune constante du contrat ne l'agit. (2) Une lumière d'adversaire coûte 0,35 à 0,55 ms ; c'est elle qui domine la nuit (Road Atlanta : environ 1,8 à 2,1 ms pour 5 adversaires ; Long Beach Godot : 4,7 ms pour 8). (3) Les sources de circuit coûtent peu (0 à 1 ms, dans le bruit de mesure ; Long Beach, 48 sources, 0,2 ms côté Godot). (4) À Long Beach de nuit sans lumières, le coût passe sous le jour (Godot −3,4 ms) : la nuit y compense les lumières. (5) MegaLights n'apporte rien de la nuit : Road Atlanta +0,9 ms de plus, Long Beach sans écart de nuit (49,6 contre 50,1) ; il abaisse beaucoup le jour de Long Beach (51,6 à 37,1, cause non étudiée), ce qui rend l'écart nuit − jour faux de +12,5 ms. Laissé désactivé.
- Cadence : banc headless `--bench` (10 contrôles) : tous réussis, aucun `AVERT`.

## Mesures du plan 90 (prompt 07) : NON FAITES (décision de l'utilisateur : aucun test ni mesure)

Protocole prêt, résultats à obtenir plus tard. Road Atlanta, 19 h 30 à 21 h 30 le 24 décembre 2026, préréglage Haut, 3440×1440, banc seul sur la machine.

- Godot : `tools/godot/measure_sky_step_cost.gd` (une mesure par lancement, dossier utilisateur isolé contenant `/sky-gpu-test/`) : `--rate 1|60 --realtime 0|1 [--seconds 120]` ; sortie `artifacts/ciel-pas/gpu.txt` (`gpu_ms_moy`, `gpu_ms_pire`). Quatre lancements : ×1 coupé (référence), ×60 coupé, ×60 F+21 actif, ×1 F+21 actif.
- Unreal : `gpu_ms` de `RacingCapture.cpp`, mêmes quatre cas (pas de code ajouté).
- Cadences : banc headless `--bench` (physique, FFB), aucun `AVERT` attendu.
- Seuils : surcoût moyen ≤ +0,5 ms par rapport à ×1 à la même heure ; pire image ≤ +4 ms au pas ; sinon pas de 0,1° ou 4 s dans `SkyStepper` et le contrat, une remesure, `RG_ONLY=ciel : horloge de séance`.

| Moteur | Vitesse | F+21 | gpu_ms moyen | gpu_ms pire image | Verdict |
|---|---|---|---|---|---|
| Godot | ×1 | coupé | non mesuré | non mesuré | |
| Godot | ×60 | coupé | non mesuré | non mesuré | |
| Godot | ×60 | actif | non mesuré | non mesuré | |
| Unreal | ×60 | actif / coupé | non mesuré | non mesuré | |

## Mesures du plan 91 (prompt 11) : NON FAITES (décision de l'utilisateur : aucun test ni mesure)

Protocole prêt, résultats à obtenir plus tard. Road Atlanta, 15 janvier puis 15 juillet 2026 à 14:00, temps sec, préréglage Haut, 3440×1440, banc seul sur la machine.

- Godot : `tools/godot/measure_season_cost.gd` (une mesure par lancement, dossier utilisateur isolé contenant `/season-cost-test/`) : `--season-cost <dossier> --stage <id> --date 2026-01-15|2026-07-15 --seasons 0|1` ; sortie `artifacts/saisons-cout/cout.txt` (`gpu_ms`, `video_mem_mo`, `chargement_s`). Quatre lancements : deux dates × F+22 (`render.fx.seasons`) actif puis coupé.
- Unreal : `gpu_ms` de `RacingCapture.cpp`, mêmes quatre cas (pas de code ajouté) ; mémoire vidéo et chargement relevés au journal de lancement.
- Seuils : surcoût GPU ≤ +0,3 ms ; mémoire vidéo ≤ +300 Mo ; chargement ≤ +2 s (F+22 actif contre coupé, même date). Dépassement : signaler la cause mesurée (maillages nus, textures, imposteurs), ne rien élargir.

| Moteur | Date | F+22 | gpu_ms | Mémoire vidéo (Mo) | Chargement (s) | Verdict |
|---|---|---|---|---|---|---|
| Godot | 15 janvier | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Godot | 15 juillet | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Unreal | 15 janvier | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Unreal | 15 juillet | coupé / actif | non mesuré | non mesuré | non mesuré | |

## Mesures du plan 92 (prompt 07) : NON FAITES (décision de l'utilisateur : aucun test ni mesure)

Protocole prêt, résultats à obtenir plus tard. Imola (`imola_2024`) le 15 janvier et le 15 juillet 2026 à 14:00, Long Beach (`long_beach`) le 25 mai 2026 à 14:00, temps sec, préréglage Haut, 3440×1440, banc seul sur la machine.

- Godot : même script que le plan 91, `tools/godot/measure_season_cost.gd` (générique, aucun ajout) : `--season-cost <dossier> --stage imola_2024|long_beach --date 2026-01-15|2026-07-15|2026-05-25 --seasons 0|1` ; sortie `artifacts/saisons-cout/cout.txt`. Six lancements : Imola (2 dates) et Long Beach (25 mai) × F+22 (`render.fx.seasons`) coupé puis actif ; Road Atlanta n'est pas refait.
- Unreal : `gpu_ms` de `RacingCapture.cpp`, mêmes six cas (pas de code ajouté) ; mémoire vidéo et chargement relevés au journal de lancement.
- Seuils : surcoût GPU ≤ +0,3 ms ; mémoire vidéo ≤ +300 Mo ; chargement ≤ +2 s (F+22 actif contre coupé, même date). Dépassement : signaler la cause mesurée, ne rien élargir.

| Moteur | Circuit | Date | F+22 | gpu_ms | Mémoire vidéo (Mo) | Chargement (s) | Verdict |
|---|---|---|---|---|---|---|---|
| Godot | Imola | 15 janvier | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Godot | Imola | 15 juillet | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Godot | Long Beach | 25 mai | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Unreal | Imola | 15 janvier | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Unreal | Imola | 15 juillet | coupé / actif | non mesuré | non mesuré | non mesuré | |
| Unreal | Long Beach | 25 mai | coupé / actif | non mesuré | non mesuré | non mesuré | |
