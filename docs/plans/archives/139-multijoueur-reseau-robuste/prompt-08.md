# Prompt 08 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-piste.md](contrat-piste.md), [contrat-pipeline.md](contrat-pipeline.md), [contrat-participants.md](contrat-participants.md).

- **Objectif** : relire `git diff feature/multijoueur-reseau-simule...HEAD` et corriger, ou signaler, chaque écart. Points à vérifier :
  - **formats** : ordre et tailles des champs, petit-boutiste, découpage au-delà de `MaxPayloadBytes`, dernier morceau ;
  - **piste** : ordre eau puis gomme, voitures dans l'ordre, journaux propres ignorés, aucune écriture pendant une re-simulation ;
  - **threads** : files à un producteur et un consommateur (publication après l'élément), aucune lecture de l'état du serveur par la session pendant un travail du pipeline ;
  - **sécurité** : `From` écrit par le transport, aucune action d'une connexion non acceptée, usurpation ignorée, secrets hors du code de test ;
  - **solo** : rien de composé hors mode réseau ;
  - **allocations et déterminisme** : rien dans le pas ; RG2009.
- **Fichiers de départ** : le diff seul, puis les fichiers qu'il cite.
- **Règles** : les scénarios et tests des contrats sont intouchables ; une correction s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : la liste des écarts, chacun corrigé ou laissé avec sa raison, est dans le compte rendu ; les tests passent.