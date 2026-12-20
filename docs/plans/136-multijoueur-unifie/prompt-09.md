# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-contacts.md](contrat-contacts.md), [contrat-monde.md](contrat-monde.md), [contrat-piste.md](contrat-piste.md).

- **Objectif** : relire `git diff main...HEAD` du chantier et corriger, ou signaler, chaque écart. Points à vérifier :
  - **signes et repères** : impulsion appliquée à la cible (et non à l'opposé), moment autour de `PositionMeters`, ω en repère monde, ordre de `Quaternion.Concatenate` ;
  - **datation** : `DeliverAtStep` = `EmitStep` + `LatencySteps`, livraison au début du pas, impulsion appliquée avant le pas de l'IA ;
  - **unicité du résolveur** : aucune paire de fantômes résolue dans la session, ni de paire joueur–IA dans le monde ;
  - **allocations et verrous** : aucune allocation ni aucun verrou ajouté dans le pas ;
  - **déterminisme** : aucune horloge, aucun `Random` ni aucun `Dictionary` parcouru dans le pas, et la règle RG2009 respectée.
  - **frontière** : aucun client n'est touché.
- **Fichiers de départ** : le diff seul, puis les fichiers qu'il cite.
- **Règles** :
  - Les scénarios et leurs seuils sont intouchables : `tests/RacingGame.Reference.Tests/Multijoueur/`, `ContactAsymetriqueScenarios` et `PelotonScenarios`.
  - Une correction de calcul s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** :
  - la liste des écarts trouvés, chacun corrigé ou laissé avec sa raison, figure dans le compte rendu ;
  - les tests ci-dessus passent.
