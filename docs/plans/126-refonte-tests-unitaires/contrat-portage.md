# Contrat — portage d'un site de contrôle vers xUnit

Lu par les prompts 05, 06, 07, 08, 09, 10, 11, 12 et 13. Les sites à porter sont les lignes `a-porter` de `inventaire.tsv` pour la catégorie et la cible du prompt.

## Pour chaque site

1. **Classes de scénarios** : une classe appelée par des sites portés seulement se déplace (`git mv`) sous `tests/RacingGame.<Cible>.Tests/<Domaine>/`, espace de noms `RacingGame.<Cible>.Tests`, corps inchangé. Une classe encore appelée par un site resté dans Headless, ou par un autre projet de tests, se déplace dans `src/RacingGame.Harness` (type `public`, espace `RacingGame.Harness`), et le projet de tests ajoute `RacingGame.Harness` à ses `References` dans `tests/ProjectGraph.props`. Un fichier de données lu par les seuls sites portés (`testdata/`, `targets/`, `fingerprints/`) se déplace dans le dossier du projet de tests (`Data/`, copié en sortie) ; sinon il reste.
2. **Test** : un `[Fact(DisplayName = "<ancien libellé>")]` par site, méthode nommée selon [contrat-classement.md](contrat-classement.md), qui appelle exactement la méthode de l'ancien `c.Run`. `c.LoadSpecs(c.PorscheConfigPath)` devient `TestVehicles.Specs(TestVehicles.ReferenceId)`, `c.VehicleManifest(id)` devient `TestPaths.VehicleManifest(id)`. Une boucle d'enregistrement devient un `[Theory]` avec `[MemberData]` ; son `DisplayName` garde le modèle de libellé. Aucune assertion, aucun seuil, aucune valeur attendue ne change.
3. **Allocations** : un test dont le corps (ou sa méthode appelée) lit `GC.GetAllocatedBytesForCurrentThread` porte `[Collection("Allocations")]`.
4. **Ancien site** : retirer la ligne du registre, le libellé de `src/RacingGame.Physics.Headless/gel.txt` (une ligne par libellé produit), l'entrée de `tools/rg-only-map.txt` qui ne vise plus rien, les fichiers de classes déplacés. Un registre vide disparaît avec son appel dans `Program.cs`.
5. **Docs** : `grep` du nom de classe ou du libellé dans `docs/`, les README et `tools/` ; corriger la citation vers le nouvel emplacement.
6. **Inventaire** : statut `migre` (ou `retire`) et colonne `test` renseignés dans `inventaire.tsv`.

## Contrôles du prompt (ciblés)

- Build Release de `RacingGame.Physics.Headless` et du ou des projets de tests touchés.
- `RG_LIST=1` de la suite comparé à `controles-avant.txt` : l'écart est exactement la liste des libellés des sites portés ou retirés par ce prompt et ceux des prompts précédents, rien d'autre.
- `RG_ONLY=gel` : le contrôle « gel : gel.txt égal au registre » passe.
- `dotnet test` du projet de tests touché (`./tools/test.ps1 -Palier unit -Only <fragment de projet>` ou `architecture`) : tous passent, le nombre de tests découverts est au moins le nombre de libellés portés.
- `./tools/rg-only-from-diff.ps1 -Check`.
- Jamais la suite complète, `verify.ps1` ni `verify-quick.ps1`.

## Échec d'un test porté

Cause d'abord : état partagé entre tests en parallèle, chemin relatif, culture, `internal` non visible. Une cause de portage se corrige dans le test. Un échec préexistant se démontre en lançant l'ancien contrôle (`RG_ONLY=<libellé>`) sur une copie de la base du prompt (`git worktree add ../RacingGame-base-126 HEAD`, jamais `git stash`) ; il reçoit alors `Skip = "préexistant : <cause courte>"`, la colonne `note` le dit, le compte rendu le liste, rien n'est corrigé. Un test qui dépasse nettement les autres (plus de 2 s) est relevé dans `note` ; il reste porté.
