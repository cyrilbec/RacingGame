# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-directeur.md](contrat-directeur.md), [contrat-affichage.md](contrat-affichage.md), [contrat-fantome.md](contrat-fantome.md).

- **Objectif** : relire `git diff feature/multijoueur-unifie...HEAD` et corriger, ou signaler, chaque écart. Points à vérifier :
  - **formules** : wrapHalf et wrapPos, compteur de tours monotone, écarts en ms (÷ Hz), priorités du bandeau, pas des feux ;
  - **datation** : événements au pas où ils se produisent, retenue levée à S, IA libre à S + 1 ;
  - **partie libre** : aucun objet composé et aucun message émis avec 0 tour ;
  - **allocations et verrous** : rien dans le pas ni dans `Tick` (hors écriture du fichier du fantôme) ;
  - **déterminisme** : ni horloge, ni `Random`, ni `Dictionary` parcouru dans le pas ; RG2009 ;
  - **frontière** : aucun calcul de course ni de fantôme dans un client, chaque champ nouveau lu par les deux clients.
- **Fichiers de départ** : le diff seul, puis les fichiers qu'il cite.
- **Règles** : `CourseTroisToursScenarios`, `CourseTroisToursTests` et les tests du contrat sont intouchables ; une correction de calcul s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : la liste des écarts, chacun corrigé ou laissé avec sa raison, est dans le compte rendu ; les tests passent.
