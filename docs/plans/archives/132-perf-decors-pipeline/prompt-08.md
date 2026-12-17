# Prompt 08 — Mesures après

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : relever sur Sebring les preuves 6 à 9 et 12. Aucun fichier de code.
- Condition : `qwinsta` affiche `>console`, aucune autre instance de Godot ou d'Unreal, aucun autre sous-agent de la campagne actif ; sinon `Bloqué (information manquante : session non console ou machine occupée)`.
- Commandes, une à la fois, dans le worktree, chacune seule :
  1. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` (regroupement actif, GPU plein).
  2. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild -Set "godot_scenery_batching=0"` (avant).
  3. `./tools/godot/capture-track-render.ps1 -Tag 132-avant -Stage sebring -State sec -Set "godot_scenery_batching=0"`, puis `-Tag 132-apres` sans `-Set`, puis `./tools/godot/compare-captures.ps1 -Reference 132-avant -Tag 132-apres`.
  4. Mêmes captures avec `-Set "godot_scenery_distance=400"` sur les deux prises (`-Tag 132-avant-d400` avec `godot_scenery_batching=0` en plus, `-Tag 132-apres-d400`), puis `compare-captures.ps1 -Reference 132-avant-d400 -Tag 132-apres-d400`.
  5. `./tools/godot/measure-scenery-scale.ps1` (preuve 12).
- Relever : lignes `FUSION` (groupes, fusionnes, instances, ignores, `noeuds_avant`, `noeuds_apres`, `ms`), `OCCULTEURS nombre=` (au moins 0,9 × la référence du prompt 02), `dessins`, `objets`, `tri` (primitives), `INFO decor`, médiane et p99 de l'image, écarts par vue des deux comparaisons, lignes `ECHELLE`. Comparer aux chiffres « 132 — Référence avant » de `mesures.md` (un écart de plus de 10 % entre la référence du prompt 02 et la mesure 2 : relancer la mesure une fois ; s'il persiste, `Bloqué (échec : machine chargée ou référence périmée)`).
- Appliquer les seuils de la preuve (lignes 6 à 9 et 12) : gain `dessins` après ≤ 0,85 × avant (ou, si moins de 15 % des nœuds sont regroupables, `noeuds_apres` ≤ 0,85 × `noeuds_avant` et `dessins` strictement inférieur), `tri` après ≤ 1,25 × avant, `ECHELLE x10` ≤ 1,3 × `ECHELLE x1`. Un seuil dépassé : `Bloqué (échec : <ligne et valeurs>)`, sans élargir le seuil ni décider. Gain manqué : `Bloqué (échec : gain)` ; il n'existe pas de `Fait` sans gain.
- Ajouter à `mesures.md` une section « 132 — Après » avec le tableau avant/après. Ne pas coller de journal.
- Critère de sortie : preuves 6 à 9 et 12 au vert ou `Bloqué`. « Acquis » : chiffres avant/après (dessins, objets, médiane, `ms` de chargement).
