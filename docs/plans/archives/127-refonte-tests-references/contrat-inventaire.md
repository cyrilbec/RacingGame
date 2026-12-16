# Contrat — inventaire des restes, courses et correctifs

Lu par les prompts 01, 05, 06, 07, 08 et 10. Un prompt peut ajouter une colonne ou une valeur de `note`, pas renommer ni retirer.

## Fichiers du plan

- `controles-avant.txt` : sortie de `RG_LIST=1` de la suite, puis de la même commande avec `--bench` (lignes `LIST  <libellé>`), prise au prompt 01 avant toute modification. Garde anti-régression : l'écart de `RG_LIST` à ce fichier est exactement la liste des libellés portés ou retirés jusque-là.
- `inventaire-restes.tsv` : une ligne par site d'enregistrement encore présent (`Registres/*Checks.cs` et `Bench/*.cs`), séparateur tabulation, UTF-8, première ligne = en-têtes. Point de départ : les lignes `categorie=reste` de `docs/plans/archives/126-refonte-tests-unitaires/inventaire.tsv` (210 sites), plus les contrôles du banc et `GardeFousScenarios.Verify`. La somme de `labels` égale le nombre de lignes de `controles-avant.txt`.
- `courses.md` : catalogue des courses de référence (voir ci-dessous).
- `correctifs.tsv` : candidats à la preuve de couverture (voir ci-dessous).

## Colonnes de `inventaire-restes.tsv`

`registre` · `modele` (premier argument de `c.Run`) · `labels` · `classe` · `genre` (`simulation`, `natif`, `bout-en-bout`, `banc`, `build`) · `cible` · `domaine` (mot court : aero, pneus, ffb, freins, boite, eau, gomme, ia, adversaires, rejeu, hote, essuie-glace…) · `lot` (`A` ou `B`, seulement pour `course:` et `porte:Reference`) · `statut` (`a-porter`, `migre`, `retire`, `reste`) · `test` (nom complet du test une fois porté) · `note`.

## Valeurs de `cible` (exactement une)

- `course:<id>` : le comportement est suivi par la course de référence `<id>` ; le site est retiré au prompt 10, après la porte de couverture.
- `invariant:<nom>` : formule analytique ou conservation (corps déjà une vérification d'un résultat exact, sans circuit ; par exemple les `V*`, `T*`, `P*`, `K*` de `PhysiqueAnalytique` et `ParcAnalytique`) ; porté au prompt 04.
- `porte:Reference` : égalité exacte entre deux chemins, mesure d'allocation, injection de défaut, déterminisme interne, bilan de masse ou d'énergie : non exprimable en trace tolérancée ; porté sans changement au prompt 05 (lot A) ou 06 (lot B).
- `porte:EndToEnd` : natif, processus, tube nommé, client de référence, lien, hôte rejoué ; porté au prompt 07.
- `sonde` : `GardeFousScenarios.Verify` ; porté au prompt 07.
- `porte:Bench` : horloge, cadence, coût du pas ; porté au prompt 08.
- `retire:gel` : le contrôle « gel : gel.txt égal au registre » et tout contrôle qui ne vérifie que l'ancienne suite elle-même ; retiré avec le projet au prompt 11.
- `retire:<raison>` : doublon, ou déjà couvert par un test unitaire ou d'architecture existant (nom complet cité) ; retiré au prompt 10.

Règle de choix : un site de genre `simulation` va en `course:` s'il ne vérifie qu'un comportement du véhicule le long d'une trajectoire (position, vitesse, lacet, régime, charges) ; sinon en `porte:Reference` ou `invariant:`. Les sites `natif` et `bout-en-bout` vont en `porte:EndToEnd`, le genre `banc` en `porte:Bench`. Un doute se tranche à la lecture, la raison va dans `note`. Le compte rendu donne le nombre de sites par cible.

## `courses.md`

Tableau `id | lot | véhicule | piste ou plan | pilote ou manœuvre | hz | durée (s) | domaines | sites couverts`. Au plus 20 courses (A : au plus 10, solveur seul ou piste plate ; B : au plus 10, circuit ou session). Chaque véhicule du parc (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`, `indycar_2026_road`) apparaît dans au moins une course. `id` en minuscules et tirets. Durée simulée totale au plus 900 s (budget du palier références : moins de 2 min, mesuré au prompt 12 seulement). Une course ne reprend pas un scénario de `gel.txt` à l'identique : elle part de manœuvres et de pilotes déjà présents dans `Harness` (`SolverFingerprintScenarios.Maneuvers`, `AdversairesScenarios`, `ReplayLapRecorder`, `ScriptedDriver`).

## `correctifs.tsv`

Colonnes : `commit`, `parent`, `date`, `titre`, `fichiers_src`, `scenario_ancien` (libellé ajouté ou modifié par le correctif dans l'ancienne suite, sinon vide), `domaine`, `attendu` (id de course ou d'invariant qui doit échouer), `rejouable` (`oui` ou `non:<raison>`). Sélection dans `git log origin/main --no-merges` : message commençant par `fix`, patch touchant `src/RacingGame.Physics/`, `Session/`, `AI/`, `ForceFeedback/` ou `Host/`, au plus 400 lignes modifiées hors tests et docs, au moins quatre domaines différents. Au moins 14 lignes.
