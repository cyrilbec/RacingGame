# Prompt 09 — Preuve de couverture et sensibilité

Modèle : Sonnet, thinking high (couverture : jugement sur les écarts et les exceptions)

Contrats à lire : [contrat-couverture.md](contrat-couverture.md), [contrat-reference.md](contrat-reference.md), [contrat-inventaire.md](contrat-inventaire.md).

- **Porte** : si la première ligne de `contrat-couverture.md` n'est pas `Mesures autorisées : oui`, rendre `Bloqué (attente d'autorisation des mesures par l'utilisateur)` sans rien modifier.
- **Objectif** : prouver que le palier références échoue avant chaque correctif et passe après, vérifier la sensibilité de 1 %, et dresser `couverture.md`. Aucune suppression ici.
- Fichiers de départ : `correctifs.tsv`, `inventaire-restes.tsv` (colonne `cible`), `courses.md`, `tools/test.ps1` (palier `reference`), `tools/worktree-remove.ps1`, `src/RacingGame.Harness/References/` (types ReferenceCatalog et IReferenceCourse), `src/RacingGame.Physics/Contracts/VehicleSpecs.cs` (champs de masse, de rigidité de pneu et d'appui, à retrouver par grep sur `VehicleSpecs`). Le sous-agent ne cherche rien d'autre.
- **Sensibilité d'abord** : `tests/RacingGame.Reference.Tests/Sensibilite/SensibiliteTests.cs`, un test par perturbation de ×1,01 (rigidité latérale des pneus, masse, appui) qui échoue si aucune course ne dévie ; règle d'ajustement du contrat (tolérances ÷2, réenregistrement justifié, deux fois au plus), puis `Bloqué (échec : sensibilité <perturbation>)`.
- **Rejeu** : procédure du contrat pour au plus 12 correctifs de `correctifs.tsv`, un worktree temporaire à la fois, chacun retiré après usage (`./tools/worktree-remove.ps1`). Un `-Palier reference` complet par correctif est autorisé ici seulement. Exceptions : un test ciblé au plus chacune, quatre au total.
- **Livrable** : `couverture.md` (tableau, exceptions, liste des sites à retirer au prompt 10, ligne finale `Exceptions acceptées : non`) ; `correctifs.tsv` mis à jour (`rejouable`).
- **Contrôles** : `-Palier reference -Only Sensibilite` ; au moins 2 lignes `couvert` ou `couvert-par-test` (seuil abaissé par décision de l'utilisateur) ; aucun worktree temporaire restant (`git worktree list`) ; `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `test(plan 127): preuve de couverture et sensibilité`. Acquis : nombre de correctifs couverts, d'exceptions, tolérances resserrées (course, canal), durée du palier références relevée. L'utilisateur doit passer `Exceptions acceptées` à `oui`.
