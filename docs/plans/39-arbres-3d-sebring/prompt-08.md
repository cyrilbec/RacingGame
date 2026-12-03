# Prompt 08 — Budget GPU et réglage des distances

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-affichage.md](contrat-affichage.md).

- Objectif : coût des arbres ≤ 3,0 ms en Haut 1080p, mesuré comme l'écart de `gpu_ms` avec `39-reference` en vue `depart` puis en vue `arbres`. Au mieux de la qualité dans ce budget.
- Fichiers de départ : `src/RacingGame.Client/Assembly/RenderQualitySettings.cs` (valeurs `VegetationLodDistances`, `VegetationShadowLod`) et `src/RacingGame.Client/Track/VegetationField.cs`.
- Démarche, une capture par essai (`-Tag 39-budget-<n> -Stage sebring -State sec`) :
  1. Mesurer l'état du prompt 07.
  2. Au-dessus de 3 ms, essayer dans l'ordre jusqu'à passer sous le budget :
     - réduire `D[LOD0]` (par pas de 5 m, 25 m au minimum) ;
     - arrêter les ombres au LOD1 ;
     - réduire `D[LOD1]` ;
     - réduire `D[LOD2]`.
  3. Sous 2 ms, l'inverse : allonger dans l'ordre inverse, tant que le coût reste ≤ 3 ms.
  4. Moyen, Bas et Ultra gardent le même ordre que Haut. Ultra est mesuré, sans budget imposé.
- Ne pas toucher aux budgets de triangles des `.glb`. Si le budget reste hors d'atteinte avec `D[LOD0] = 25` : `Bloqué (budget : <mesure>)`, avec les mesures.
- Mettre à jour la table de [contrat-affichage.md](contrat-affichage.md) avec les valeurs retenues.
- Scénarios d'itération : la tâche Godot `vegetation`. Fin de prompt : headless complet (`AGENTS.md`).
- Planche finale : `-Tag 39-budget -Compare 39-reference`, en Haut puis en Ultra (tags `-ultra`). **Règle `capture`**.
- Acquis à proposer : distances retenues par préréglage ; `gpu_ms` Haut (`depart`, `arbres`) et Ultra.
