# Contrat — portage d'un site de l'ancienne suite vers un projet de tests

Lu par les prompts 04, 05, 06, 07 et 08. Les sites à porter sont les lignes `a-porter` de `inventaire-restes.tsv` pour la cible du prompt (et son lot).

## Pour chaque site

1. **Classes de scénarios** : une classe appelée par des sites portés seulement se déplace (`git mv`) sous `tests/<projet>/<Domaine>/`, espace de noms du projet, corps inchangé. Une classe encore appelée par un site resté dans Headless ou par un autre projet se déplace dans `src/RacingGame.Harness` (type `public`, espace `RacingGame.Harness`). Un fichier de données lu par les seuls sites portés (`testdata/`, `targets/`, `replays/`, `variants/`) se déplace dans `Data/` du projet de tests (copié en sortie) ; sinon dans `src/RacingGame.Harness/<dossier>`.
2. **Test** : un `[Fact(DisplayName = "<ancien libellé>")]` par site (`[Theory]` pour une boucle d'enregistrement, avec le modèle de libellé), classe `<Registre sans « Checks »>Tests` dans `Ports/` (ou `Invariants/`), méthode `<Classe>_<Methode>`. Elle appelle exactement la méthode de l'ancien `c.Run`. `c.LoadSpecs(c.PorscheConfigPath)` devient `TestVehicles.Specs(TestVehicles.ReferenceId)`, `c.VehicleManifest(id)` devient `TestPaths.VehicleManifest(id)`, `c.Sebring` un chargement paresseux dans une fixture. Aucune assertion, aucun seuil, aucune valeur attendue ne change.
3. **Allocations** : un test qui lit `GC.GetAllocatedBytesForCurrentThread` porte `[Collection("Allocations")]`. **Horloge** (banc) : collection non parallèle du projet.
4. **Ancien site** : retirer la ligne du registre, le libellé de `src/RacingGame.Physics.Headless/gel.txt` (une ligne par libellé), les fichiers de classes déplacés ; un registre vide disparaît avec son appel dans `Program.cs`. Ne pas toucher à `tools/rg-only-map.txt` : il disparaît au prompt 11.
5. **Docs** : `grep` du nom de classe ou du libellé dans `docs/`, les README et `tools/` ; corriger la citation vers le nouvel emplacement.
6. **Inventaire** : statut `migre` et colonne `test` renseignés dans `inventaire-restes.tsv`.

## Contrôles du prompt (ciblés)

- Build Release de `RacingGame.Physics.Headless` et du projet de tests touché.
- `RG_LIST=1` de la suite (avec `--bench` pour le banc) comparé à `controles-avant.txt` : l'écart est exactement la liste des libellés portés ou retirés jusque-là.
- `RG_ONLY=gel` : le contrôle « gel : gel.txt égal au registre » passe.
- `./tools/test.ps1 -Palier <palier du projet> -Only <fragment>` : tout passe ; le nombre de tests découverts est au moins le nombre de libellés portés.
- Jamais la suite complète, `verify.ps1`, `verify-quick.ps1`, ni un palier sans `-Only` (sauf prompts 09 et 12 avec autorisation).

## Échec d'un test porté

Cause d'abord (état partagé entre tests en parallèle, chemin relatif, culture, `internal` non visible, `InternalsVisibleTo` à ajouter dans `tests/ProjectGraph.props` ou le `.csproj` visé) : elle se corrige dans le test. Un échec préexistant se démontre en lançant l'ancien contrôle (`RG_ONLY=<libellé>`) sur un worktree de la base du prompt (`git worktree add`, jamais `git stash`) ; il reçoit `Skip = "préexistant : <cause courte>"`, la colonne `note` le dit, le compte rendu le liste, rien n'est corrigé.
