# Prompt 13 — Unitaires : Host, faune, pneus et essuie-glaces

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-classement.md](contrat-classement.md).

- **Objectif** : porter dans leurs projets de tests les 36 sites `unitaire` de `inventaire.tsv` au statut `a-porter` de cible `Host` (36) issus des registres `TerrainWildlifeChecks`, `TireStateChecks` et `VisualWiperChecks`. Jamais un site d'une autre cible.
- Fichiers de départ : ces trois registres (`BirdScenarios`, `OiseauxHoteScenarios`, `SeasonTemperatureScenarios`, `SprayPlumeScenarios`, `DriverBodyScenarios`, `PresentationScenarios`, `WindscreenDropScenarios`, `WindscreenScenarios`, `KeychainScenarios`), `tests/ProjectGraph.props`.
- **Portage** : contrat de portage, un registre à la fois, un commit par registre (`test(plan 126): unitaires de Host, <registre>`) ; projet `tests/RacingGame.Host.Tests`. un site dont le corps utilise des types de deux assemblages va dans le plus haut (contrat de classement) ; le projet de tests reçoit l'`InternalsVisibleTo` de l'assemblage atteint par réflexion ou par `internal`. Dernier prompt de portage : si des sites `unitaire` restent `a-porter` dans l'inventaire (hors `Skip` notés), le dire dans les Acquis.
- **Garde** : `RG_LIST` comparé à `controles-avant.txt` après chaque commit ; aucun registre, aucun `Skip`, aucune assertion ni aucun seuil ne change sans raison ; un échec préexistant reçoit `Skip` avec sa raison, sans correction (contrat de portage).
- **Reprise** : si le sous-agent n'a pas fini, il commite les parties terminées, laisse les autres en `a-porter` et rend `Bloqué (reste : <parties>)` avec les Acquis de ce qui est fait ; le prompt est relancé tel quel.
- **Contrôles** : ceux du contrat de portage, à chaque assemblage terminé (projet touché) ; une seule fois en fin de prompt : `./tools/test.ps1 -Palier unit -Only <fragment du projet>` et `RG_LIST=1` (écart à `controles-avant.txt` = libellés migrés ou retirés). Jamais `./tools/test.ps1 -Palier unit` entier.
- **Critère de sortie** : les sites de ce prompt ont le statut `migre`. Acquis : sites et libellés portés par assemblage, tests `Skip`, registres supprimés.
