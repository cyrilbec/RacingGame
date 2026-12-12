# Contrat — preuves et retrait des contrôles

Lu par les prompts 02 à 06.

## Preuve

- Harnais : `GardeFousScenarios` (`Case`, `Cases`, `Build`, `CopyTree`), lancé par `RG_ONLY=garde-fous`. La classe devient `partial` ; les nouveaux cas vont dans `GardeFousScenarios.<Domaine>.cs`.
- **Un cas par code de diagnostic**, avec plusieurs violations au besoin, chaque fichier fautif dans `Fragments` (le build est lent : pas un cas par violation).
- Ordre : écrire le cas, le voir échouer (« diagnostic absent »), écrire le garde-fou, le voir réussir.
- Les témoins (`Code` nul) réussissent. Ajouter un témoin pour tout projet qu'une règle vise et qu'aucun témoin ne compile.
- Le cas `G2 API interdites (client)` remplace `IsAotCompatible=false` par `NoWarn` = `IL2026;IL2057` (sinon `RG0007` arrête le build avant `RS0030`).

## Retrait du scénario

- Une règle ne quitte son scénario qu'après que sa preuve par build réussit, avec la même portée (mêmes projets, mêmes exceptions).
- Retirer aussi les aides devenues inutiles et mettre à jour le libellé `Run(...)` de `Program.cs`.

## Règle commune

Aucune tolérance : si le dépôt actuel viole une règle nouvellement contrôlée, ne pas ajouter d'exception ni affaiblir la règle ; finir `Bloqué (échec : <fichier, règle>)`.
