# Contrat — preuves du plan 131

Lu par tous les prompts. Une preuve exécutée affiche des `PASS` non nuls et les libellés attendus ; un filtre vide est un échec. Rien d'affaibli : aucun seuil de `contrat-precalcul.md` élargi, aucune assertion retirée. Palier : `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer). Godot : une fenêtre à la fois, session `>console` vérifiée par `qwinsta`, machine au repos pour les lignes `machine`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Synchro : 128 intégré, solution compile | N1 | `dotnet build RacingGame.sln -c Debug`, palier unit et architecture, `python -I tools/check_plans.py` | 0 erreur ; symboles du 128 présents (prompt 01) | n/a | non |
| 2 | Cuisson sans clic de Sebring | N6 | `./tools/godot/bake-static-shadows.ps1 -Stage sebring` | code 0, ligne `STATICSHADOWS`, `duree_s` ≤ 1800, `octets` ≤ 268435456, aucun `ERROR` ; cache non suivi (`git ls-files content/stages` sans `/cache/`) | échoue (outil absent) | fenêtre |
| 3 | Chargement, repli et validité | N5 | `./tools/test.ps1 -Palier godot -Only static_shadows` (`tests/godot/verify_static_shadows.gd`, `--headless`) | PASS : sans cache aucun nœud et aucune erreur ; avec cache nœud `StaticShadows` ; réglage 0 : inactif ; ciel `Mode` 1 : inactif, `Mode` 0 : actif ; données périmées : retirées avec une ligne `INFO` | échoue | non |
| 4 | Outil de comparaison d'images | N2 | `pytest tools/godot/test_compare_static_shadows.py -q` | images synthétiques : mêmes images = écart 0, IoU 1 ; ombre décalée : IoU < 0,5 | échoue (outil absent) | non |
| 5 | Ombres précalculées proches du temps réel | N6 | `capture-track-render.ps1 -Stage sebring -State sec -Tag <tag> -Set "static_shadows=0"` puis `=1`, puis `compare_static_shadows.py` (prompt 06) | métriques de `contrat-precalcul.md` dans les bornes, valeurs consignées | n/a | fenêtre |
| 6 | Voitures éclairées et ombrées | N6 | idem, rectangles de voiture | `rapport_voiture` et `rapport_sous_voiture` dans les bornes ; `rapport_ombre_voiture` ≥ 0,6 (bloquante) | n/a | fenêtre |
| 6b | L'ombre portée de la voiture au sol ne disparaît pas | N6 | idem, vue de poursuite, comparaison avec `static_shadows=0` | `rapport_ombre_voiture` ≥ 0,6 ; mesuré aussi sur une capture où la voiture est volontairement sans ombre dynamique (soleil précalculé seul) : valeur < 0,6, sinon la mesure ne discrimine pas et c'est un échec | échoue | fenêtre |
| 7 | Gain mesuré | N7 | `perf-ablation.ps1 -MainThread -Seconds 30 -Set "static_shadows=0"` puis `=1` | médiane de l'image ≤ référence − 0,5 ms, p99 et GPU consignés | n/a | machine |
| 8 | Unreal : variable console et mobilité | N1, N5 | `./tools/unreal/prepare.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1` (`RacingGame.Render.Settings`, `-nullrhi`) | build sans erreur (G6 compris) ; test PASS : `StaticShadows` 1 pose `r.Shadow.Virtual.Cache.StaticSeparate` à 1, 0 à 0 | échoue | non |
| 9 | Frontière et non-versionné | N1 | palier unit et architecture : « frontière : client Godot sans fichier de contenu », « formules en double », « client Unreal sans règle » ; `git diff --stat tests/RacingGame.Architecture.Tests/Data/doublons-formules.txt` | PASS ; fichier de doublons inchangé ; aucun binaire de cache dans `git ls-files` | passe | non |

## Essai final (ce qu'aucune preuve ne couvre)

- Fuites de lumière, coutures de la lightmap, raccord entre les ombres temps réel proches et les ombres précalculées lointaines : un œil. Indirect : écart de luminance et IoU des ombres (5).
- Bascule en mode date (soleil mobile) : retour au temps réel, saut visible éventuel à la bascule. Indirect : activation et désactivation contrôlées (3).
- Aspect de l'ombre portée des voitures au sol (douceur, raccord avec les ombres précalculées) : un œil. Indirect : `rapport_sous_voiture` et `rapport_ombre_voiture` (6, 6b).
- Unreal : gain avant/après de `StaticShadows` (cache statique séparé) et vérification que le décor est bien en `Static` : Unreal ne démarre pas sur cette machine ; `stat unit` et `perf-unreal.ps1` à l'essai final. Indirect : build, test des variables console (8).
- Disque et durée de la cuisson sur les autres circuits ; par défaut sans cache, `StaticShadows` est inerte : lancer `bake-static-shadows.ps1` pour chaque circuit voulu, et le refaire après le plan 132.
