# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-transport.md](contrat-transport.md), [contrat-prediction.md](contrat-prediction.md), [contrat-rollback.md](contrat-rollback.md), [contrat-contacts.md](contrat-contacts.md).

- **Objectif** : relire `git diff feature/multijoueur-directeur...HEAD` et corriger, ou signaler, chaque écart. Points à vérifier :
  - **datation** : correction au début de `c + 1`, bascule au début de p, décalage de pas de la `ClockedConnection` dans les deux sens, `EmitStep` conservé par le relais ;
  - **signes et unités** : impulsions opposées, provisoires retirés avec le signe opposé, ms/µs/pas, `Rate > 0` = accélérer ;
  - **threads** : aucune attente du thread de simulation, `Volatile` sur `RecordedStep` et `CompletedStep`, entrées de l'historique non réécrites pendant un travail ;
  - **solo** : rien de composé avec `NetworkConditions.None` ;
  - **allocations et déterminisme** : rien dans le pas ; ni `Random`, ni horloge murale, ni `Dictionary` parcouru (RG2009) ;
  - **frontière** : aucun calcul de prédiction ni de lissage dans un client.
- **Fichiers de départ** : le diff seul, puis les fichiers qu'il cite.
- **Règles** : les scénarios et tests des contrats sont intouchables ; une correction de calcul s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : la liste des écarts, chacun corrigé ou laissé avec sa raison, est dans le compte rendu ; les tests passent.