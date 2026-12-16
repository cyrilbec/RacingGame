# Chantier « refonte des tests : références et fin » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage, symptôme, critères de réussite et pré-mortem : [cadrage-refonte-tests.md](../etudes/cadrage-refonte-tests.md) (option D, décidée le 2026-12-15). Ce plan est le troisième et dernier des trois. Plan 125 ([contexte](../archives/125-refonte-tests-nettoyage/contexte.md)) : retraits, `RacingGame.Harness`, `RacingGame.DevTools`, `tools/test.ps1`, gel de l'ancienne suite. Plan 126 ([contexte](../archives/126-refonte-tests-unitaires/contexte.md)) : projets xUnit `tests/RacingGame.<Assemblage>.Tests`, `Architecture.Tests`, `Analyzers.Tests`, `Tests.Support`, amendement du palier unitaire.

## Faits établis (2026-12-16, état de `origin/main`)

- Il reste dans `src/RacingGame.Physics.Headless` 210 sites `reste` (220 libellés) : simulation 160 sites, banc 26, natif 22, bout en bout 7 ; plus 40 contrôles de banc (`Bench/`) et `GardeFousScenarios.Verify` (sonde de build). Source : `inventaire.tsv` de l'archive 126. Le gel (`gel.txt`) interdit tout libellé nouveau.
- Les registres qui pèsent le plus : `MateriauxNativeChecks` (28), `TerrainWildlifeChecks` (20), `OptionsAndLinkChecks` (18), `TireStateChecks` (17), `RealtimeAdversaireChecks` (15), `TracksideChecks` (14), `ImpactAudioChecks` (13, dont des invariants analytiques `V*`, `T*`, `P*` de `PhysiqueAnalytique` et `ParcAnalytique`).
- Matière déjà disponible pour les références : `SolverFingerprintScenarios.Maneuvers` (manœuvres du solveur seul à 400 et 1000 Hz), `PhysicsSession` et `AdversairesScenarios` (session avec adversaires), `ReplayLapRecorder`, `ScriptedDriver`, `FlatTrack`, `PhysicsTelemetry` (charges de roue, forces, glissements) ; empreintes binaires `fingerprints/solver-m1.json`.
- Le palier unitaire mesuré par le plan 126 dure environ 410 à 440 s : dix tests en font les neuf dixièmes (« oiseaux : circuits », « IA : chrono optimal… », « frontière : équivalence chargement piste », « barrières pneus : TireBarrierOptionOff », deux « banc de limite », « pause : échap », « pas léger », « texture FFB »). Ils chargent des circuits ; le prompt 06 les range au palier références.
- Skips préexistants du plan 126 (9 en unitaire, 2 en architecture) : listés dans les Acquis de l'archive 126, non corrigés ; ce plan ne les corrige pas non plus.
- `headless-proof.ps1` joue des passes (repos, charge, affinité, jobs, cultures `fr`/`tr`, ordre inverse et mélangé, ISA). La passe ISA n'est jamais bloquante.
- Les correctifs physiques : 156 commits `fix…` dans l'historique ; le prompt 01 choisit ceux qui touchent le cœur.

## Décisions

- 2026-12-16 : **12 prompts**, au-dessus du seuil de 10 : le plan couvre six chantiers de la fiche (outil, invariants, déterminisme, couverture, bout en bout et banc, suppression) et 210 sites plus 40 contrôles de banc. Chaque prompt reste borné (plan 126 : 14 prompts, même raison).
- 2026-12-16 : **modèles** : 11 Sonnet, 1 Haiku, aucun Opus. Pas de prompt « Revue » : aucun comportement du jeu ne change (les références sont enregistrées avec le code actuel) ; le déterminisme est le seul invariant fin (prompt 04, Sonnet high).
- 2026-12-16 : **une course de référence** = une trace de grandeurs échantillonnées à 20 Hz (position, vitesse, lacet, vitesse de lacet, régime, rapport, braquage, charges de roue) produite par le code actuel, comparée **échantillon par échantillon avec une tolérance par grandeur** (absolue + relative). Au plus 20 courses (lots A : solveur seul ou piste plate ; B : circuit ou session). Format texte `.rgref`, un fichier par course, sous `tests/RacingGame.Reference.Tests/Data/`. Détails : [contrat-reference.md](contrat-reference.md).
- 2026-12-16 : **régénération** par une seule commande (`tools/references.ps1 -Record`, justification obligatoire) qui écrit un journal `journal.tsv` ; un test refuse une référence dont l'empreinte diffère de la dernière ligne du journal. Le message de commit reprend la justification (règle de `docs/plans/README.md`).
- 2026-12-16 : **sensibilité** (« références trop laxistes ») : une perturbation de 1 % de la rigidité de pneu, de la masse et de l'appui doit faire échouer au moins une course. Règle déjà décidée, sans choix laissé ouvert : en cas d'échec, tolérances divisées par 2 (deux fois au plus), sinon `Bloqué`.
- 2026-12-16 : **preuve de couverture par inversion du correctif** : le patch du correctif (hors tests et docs) est appliqué à l'envers sur un worktree temporaire de la tête du plan ; le palier références doit échouer. Le test de l'ancienne suite d'époque n'est pas rejoué (les commits d'origine ne portent pas les projets de tests). Au moins 10 correctifs rejouables sur 14 candidats ou plus ; une exception reçoit au plus un test ciblé ajouté, les autres sont listées pour l'utilisateur.
- 2026-12-16 : **portes** : « Mesures autorisées : oui » (écrit par l'utilisateur dans `contrat-couverture.md`) avant le prompt 09 et avant les mesures du prompt 12 ; « Exceptions acceptées : oui » dans `couverture.md` avant le prompt 10 ; « Validé : oui » dans `contrat-regles.md` avant le prompt 12. Aucune passe complète de mesure n'est lancée sans la première (refus du 2026-12-15 maintenu).
- 2026-12-16 : **déterminisme** sans circuit ni catalogue : manœuvres du solveur seul et session à cinq adversaires, deux passes, trois cultures, ordre inversé, quatre tâches en parallèle, au bit près ; la passe sous charge et les 10 passes à ordre aléatoire sont jouées par `tools/test-passes.ps1` (prompt 11), avec l'accord de l'utilisateur. La passe ISA est abandonnée (jamais bloquante).
- 2026-12-16 : **bout en bout** : `RacingGame.EndToEnd.Tests` porte natif, client de référence, lien, hôte rejoué, sonde des garde-fous MSBuild, et deux tests de pilotage (Godot, Unreal) ignorés sauf `RG_E2E_CLIENTS=1`, pour ne pas lancer les moteurs deux fois depuis `-Palier tout`. `RacingGame.Bench` : assemblage non parallèle, verdicts et lignes `~` et `AVERT` inchangés.
- 2026-12-16 : **verify.ps1 et verify-quick.ps1 restent** comme enveloppes minces de `test.ps1` (`plan-finish.ps1` s'en sert). `headless-proof.ps1`, `compare-headless.ps1`, `rg-only-*` disparaissent avec l'ancien projet. Question rouverte à l'utilisateur dans le compte rendu de création.

## Pré-mortem : où chaque cause tombe

| Cause (fiche) | Contre-mesure du plan |
|---|---|
| Couverture perdue | prompts 09 (preuve), 10 (retrait seulement après porte) ; critère de sortie |
| Références trop sensibles | tolérance par grandeur, rapport lisible, journal des régénérations (prompts 02, 03) |
| Références trop laxistes | sensibilité 1 % (prompt 09) |
| Migration à moitié faite | chaque prompt retire ce qu'il porte ; prompt 11 ; critère « `src/RacingGame.Physics.Headless` n'existe plus » |
| Allocations instables | collection `Allocations` (prompts 05, 06), banc non parallèle (08) ; 10 passes au prompt 12 ; lanceur isolé seulement si une passe échoue |
| État statique caché | test d'architecture du plan 126 ; déterminisme en ordre inversé (04) ; ordre aléatoire du palier |
| Outils cassés par le déplacement | prompt 11 : chaque appelant de la dll Headless est mis à jour et lancé une fois |
| La suite regrossit | règle de preuve de `docs/plans/README.md` ; élagage des Skip au prompt 12 |
| Palier unitaire au-delà de 10 s | prompt 06 déplace les dix tests lents ; durée mesurée au prompt 12 avec accord |

## Suite

Fin de la refonte. Restent hors de ce plan : la correction des Skip préexistants, le choix éventuel d'un petit lanceur isolé pour les allocations (seulement si les 10 passes l'exigent), et les paliers d'autres catégories de véhicules (périmètre du parc : quatre voitures actuelles).
