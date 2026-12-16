# Prompt 06 — Tests d'architecture : frontière client et présentation

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-classement.md](contrat-classement.md).

- **Objectif** : porter dans `tests/RacingGame.Architecture.Tests` tous les autres sites `architecture` de l'inventaire, c'est-à-dire ceux de `FrontierePresentationChecks` et des registres non traités au prompt 05 (cible `test:`), et retirer ceux de cible `compilation:` avec la raison citée.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Registres/FrontierePresentationChecks.cs`, les classes `Frontiere*Scenarios` appelées par ces sites (`FrontiereDoublonsScenarios`, `FrontiereUnrealScenarios`, `FrontiereGodotScenarios`, `FrontiereConstantesScenarios`, `FrontiereVueCommuneScenarios`, `FrontiereParticulesScenarios` et leurs voisines), `ClientRegistry.cs`, `ClientReaders.cs`, `FrontiereMateriauxAttendus.cs`, `doublons-formules.txt`, `inventaire.tsv` du plan ; `tests/RacingGame.Architecture.Tests` (voir les Acquis du prompt 05).
- **Portage** : contrat de portage. Les fichiers de données propres à ces règles (`doublons-formules.txt`, listes admises) se déplacent dans `tests/RacingGame.Architecture.Tests/Data/`. `ClientRegistry` et `ClientReaders` déjà déplacés au prompt 05 ne se redéplacent pas. Un site qui exécute une session ou un client est `reste`.
- **Auto-tests de règle** : les contrôles dont le libellé annonce un auto-test (« auto-test sur des citations fictives », « témoin ») gardent leur auto-test dans le même test.
- **Ne pas modifier** : les listes admises, les jetons interdits, les seuils ; un écart se signale.
- **Contrôles** : ceux du contrat de portage (projet `Architecture.Tests`, palier `architecture`). Fin de prompt : `RG_LIST=1` ne contient plus aucun libellé de catégorie `architecture` hors ceux marqués `reste`.
- **Critère de sortie** : commit `test(plan 126): règles de frontière client et de présentation`. Acquis : nombre de sites portés, retirés, laissés ; registres supprimés.
