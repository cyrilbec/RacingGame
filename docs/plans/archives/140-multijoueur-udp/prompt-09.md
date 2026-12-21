# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : tous les `contrat-*.md` du plan.

- **Objectif** : relire `git diff feature/multijoueur-reseau-robuste...HEAD` et corriger, ou signaler, chaque écart. Points à vérifier :
  - **fil** : ordre et tailles des champs, petit-boutiste, `bool` strict, chaînes bornées, trame tronquée sans lecture hors limites, charges utiles au plus `MaxPayloadBytes` ;
  - **threads** : anneaux SPSC (publication `Volatile`, un seul producteur et un seul consommateur par anneau), aucun appel LiteNetLib ni verrou dans le pas, arrêt propre du thread de pompe ;
  - **sécurité** : `From` toujours écrit par le transport, signature vérifiée avant tout décodage d'une trame fiable, comparaison en temps constant, aucun message fiable non signé accepté après l'acceptation, clés jamais écrites dans un journal ;
  - **horloge** : `TimeScale` borné, posé seulement en `Join`, rendu à 1 à la fin de la session ;
  - **vérification des tours** : thread de fond sans accès concurrent à l'état du serveur (copie des états gardés), annulation rétroactive cohérente avec le classement ;
  - **solo** : mode `None` identique au bit près.
- **Règles** : scénarios et seuils intouchables ; une correction qui change un résultat de scénario est signalée, pas faite.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference -Only Multijoueur` et `-Only UdpBoucle` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme`.
- **Critère de sortie** : les tests passent ; le compte rendu liste les défauts corrigés et ceux laissés, avec leur raison.
