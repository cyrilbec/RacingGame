# Prompt 09 — Unitaires des autres assemblages

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-classement.md](contrat-classement.md).

- **Objectif** : porter dans leurs projets de tests les sites `unitaire` des cibles `Session`, `AI`, `ForceFeedback`, `Controls`, `Audio`, `Frontend` et `Host` de `inventaire.tsv`.
- Fichiers de départ : `inventaire.tsv` du plan (lignes de ces cibles), les `Registres/*Checks.cs` qu'elles citent (`ControlsCockpitChecks`, `OptionsAndLinkChecks`, `FfbPhysicsChecks`, `ImpactAudioChecks` et autres selon l'inventaire), les classes `*Scenarios` appelées, `tests/ProjectGraph.props`.
- **Portage** : contrat de portage, un assemblage à la fois dans l'ordre Session, AI, ForceFeedback, Controls, Audio, Frontend, Host, un commit par assemblage (`test(plan 126): unitaires de <Assemblage>`). Un site dont le corps utilise des types de deux assemblages va dans le plus haut (contrat de classement) ; le projet de tests reçoit l'`InternalsVisibleTo` de l'assemblage qu'il atteint par réflexion ou par `internal` (ajouter la ligne au `csproj` concerné).
- **Reprise** : si `inventaire.md` annonce plus de 70 sites hors Physics et que le sous-agent n'a pas fini, il commite les assemblages terminés, laisse les autres en `a-porter` et rend `Bloqué (reste : <assemblages>)` avec les Acquis de ce qui est fait ; le prompt est relancé tel quel.
- **Ne pas modifier** : assertions, seuils, valeurs attendues ; échec préexistant = `Skip` avec raison, selon le contrat.
- **Contrôles** : ceux du contrat de portage, à chaque assemblage terminé (projet touché) ; en fin de prompt, `./tools/test.ps1 -Palier unit` une fois et `RG_LIST=1` : plus aucun site `unitaire` ne reste dans les registres hors `Skip` notés.
- **Critère de sortie** : tous les sites `unitaire` ont le statut `migre`. Acquis : nombre de sites et de libellés portés par assemblage, tests `Skip`, registres supprimés.
