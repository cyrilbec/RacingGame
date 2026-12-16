Mesures autorisées : oui

# Contrat — preuve de couverture, sensibilité et mesures

Lu par les prompts 09, 10 et 12. **Les prompts 09 et 12 ne lancent aucune passe complète tant que la première ligne de ce fichier n'est pas `Mesures autorisées : oui`** (écrite par l'utilisateur : elle autorise les rejeux de correctifs, les passes de sensibilité et les mesures de durée). Sans elle : `Bloqué (attente d'autorisation des mesures par l'utilisateur)`, aucun commit pour le prompt 09 ; au prompt 12, les mesures sont sautées et signalées « non vérifiées ».

## Rejeu d'un correctif (prompt 09)

Pour chaque ligne `rejouable=oui` de `correctifs.tsv`, dans l'ordre, jusqu'à 12 tentatives :

1. `git worktree add --detach <chemin> HEAD` (chemin absolu, frère du dépôt, nom `RacingGame-couv-<commit sur 8>`), jamais `git stash`.
2. Dans ce worktree : `git diff <parent> <commit> -- src/RacingGame.Physics src/RacingGame.Session src/RacingGame.AI src/RacingGame.ForceFeedback src/RacingGame.Host content` (hors `*.Headless`, `tests`, `docs`) puis `git apply -R`. Échec d'application : la ligne devient `non:conflit`, passer au suivant.
3. Build Release de `tests/reference.slnf`, puis `./tools/test.ps1 -Palier reference` : les tests en échec sont relevés (au plus 3 noms, et la première ligne d'écart de `Format`). Si le palier passe, lancer aussi `-Palier unit` : un échec là est noté « unit seulement ».
4. `./tools/worktree-remove.ps1 -Path <chemin>`.

Résultat dans `couverture.md` : `commit | domaine | palier en échec | tests en échec | statut`. Statut : `couvert` (palier références en échec), `exception:<raison>` (aucun échec, ou « unit seulement », ou `non:` du rejeu). Au moins 2 lignes `couvert` sont exigées (seuil abaissé par décision de l'utilisateur, plan 127 ; 10 initialement) ; sinon `Bloqué (échec : couverture <n>/2)` après la liste des exceptions.

**Exception** : au plus un test ciblé ajouté par exception, dans `tests/RacingGame.Reference.Tests/Correctifs/<commit sur 8>Tests.cs`, qui échoue avec le correctif inversé et passe sans (même procédure, un seul `-Only`), au plus 4 au total. Statut `couvert-par-test`. Les exceptions restantes sont listées avec leur raison.

`couverture.md` se termine par la ligne `Exceptions acceptées : non`, que l'utilisateur passe à `oui` après relecture. Elle porte aussi la liste des sites que le prompt 10 retirera : `course:` (avec leur course) et `retire:` (avec leur raison).

## Mesures de fin de plan (prompt 12, avec autorisation)

- Durée de `./tools/test.ps1 -Palier unit` et `-Palier reference`, hors build (lignes `DUREE`), machine au repos. Critères de la fiche : unitaire moins de 10 s, références moins de 2 min ; un dépassement se signale sans correction.
- `./tools/test-passes.ps1 -Palier unit,reference -Passes 10 -Charge` (créé au prompt 11) : zéro échec sur 10 passes à graines aléatoires, dont une sous charge. Un test qui échoue au moins une fois est listé avec sa graine ; si c'est une mesure d'allocation, proposer à l'utilisateur le petit lanceur isolé prévu par la fiche, sans le créer.
