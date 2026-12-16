# Chantier « refonte des tests : références et fin » — index

Orchestrateur : Haiku, thinking low

Objectif : plan 3 sur 3 de la [refonte des tests](../etudes/cadrage-refonte-tests.md). Il crée l'outil des courses de référence, les invariants, le déterminisme, la preuve de couverture, les projets bout en bout et banc, puis supprime l'ancienne suite `RacingGame.Physics.Headless` et `rg-only-*`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 127-refonte-tests-references

## Règles communes

- **Aucun comportement du jeu ne change.** Les références sont produites par le code actuel ; les corps portés ne changent ni assertion ni seuil ; un échec préexistant reçoit `Skip` avec sa raison, sans correction. Aucune tolérance élargie pour passer.
- **Portes écrites par l'utilisateur** : `Mesures autorisées : oui` en tête de `contrat-couverture.md` (avant le prompt 09) ; `Exceptions acceptées : oui` dans `couverture.md` (avant le 10) ; `Validé : oui` en tête de `contrat-regles.md` (avant le 12).
- **Aucune suppression sans preuve** : les prompts 04 à 08 ne retirent que les sites qu'ils portent ; seul le prompt 10 retire des sites couverts par une course.
- **Validation** : exception au règlement d'`AGENTS.md` ; chaque prompt lance son palier avec `-Only` (jamais `verify*.ps1`, `-Palier tout` ni un palier entier, sauf prompts 09 et 12) ; sous PowerShell `-Palier` se passe en tableau : `-Command "& './tools/test.ps1' -Palier a,b"`. Garde : `RG_LIST` comparé à `controles-avant.txt`.
- 12 prompts, justifiés dans `contexte.md` : au-delà de 10, volume de sites.

## Contrats figés

- [contrat-inventaire.md](contrat-inventaire.md) : fichiers et colonnes de `inventaire-restes.tsv`, valeurs de `cible`, catalogue `courses.md`, `correctifs.tsv`.
- [contrat-reference.md](contrat-reference.md) : types, grandeurs et tolérances, comparaison, format `.rgref`, enregistrement, journal, sensibilité.
- [contrat-invariants.md](contrat-invariants.md) : invariants portés, invariant de repos, tests de déterminisme.
- [contrat-portage.md](contrat-portage.md) : procédure de portage d'un site, contrôles, échec d'un test porté.
- [contrat-couverture.md](contrat-couverture.md) : porte `Mesures autorisées`, rejeu des correctifs, exceptions, mesures de fin.
- [contrat-projets.md](contrat-projets.md) : projets `Reference`, `EndToEnd`, `Bench`, paliers, suppression de l'ancienne suite.
- [contrat-regles.md](contrat-regles.md) : textes de l'amendement final des règles, porte `Validé`.

## Acquis

- Prompt 01 : 234 sites pour 265 libellés (80 course, 13 invariant, 48 porte Reference, 57 porte EndToEnd, 31 porte Bench, 1 sonde, 4 retire gel) ; 215 sites repris de l'archive 126 plus 19 `c.Bench`.
- Prompt 01 : 18 courses (lot A 10, lot B 8), 715 s simulées sur 900 ; 52 correctifs candidats dans `correctifs.tsv`, `attendu` déduit du domaine.
- Prompt 02 : projet `tests/RacingGame.Reference.Tests` (filtre `tests/reference.slnf`), 21 tests ; squelettes `src/RacingGame.Harness/References/` (`NotImplementedException`, `ReferenceCatalog.All` vide) ; 19 échecs attendus, 1 Skip (catalogue vide).
- Prompt 12 : documentation des règles mise à jour (AGENTS, regles-agents, plans, tests/README) ; contrôles finaux et mesures (durées, 10 passes sous charge) NON lancés, à la demande de l'utilisateur. Plan archivé. Fusion vers `main` pas faite : elle attend l'essai en jeu.
- Prompt 11 : Headless, `rg-only-*` et `headless-proof`/`compare-headless` supprimés ; données dans Harness ; `tools/test-passes.ps1` créé. Vibrations habitacle portées sans pause (`e8a9fa38`), test en `Skip` (échec préexistant `PorscheResponse`, 0 pas au lieu de 24,1) : ~20 sous-contrôles non exécutés. Scripts Assetto Corsa modifiés, non exécutés (pas de circuit). Docs de règles (`AGENTS.md`, `docs/regles-agents.md`, `docs/plans/README.md`) citent encore RG_ONLY : prompt 12. Commit `8c56a18e`.
- Prompt 10 : 84 sites retirés (80 `course:`, 4 `retire:gel`), 13 registres supprimés. Réserves acceptées : `RG_ONLY=gel` échoue (site gel retiré), validation de référence faible (2 tests), option `--ffb-trace` sans effet à trancher, libellé « vibrations des roues dans l'habitacle » restant (site `reste`). Commit `21f05efa`.
- Prompt 09 : sensibilité 3/3 verts ; couverture 2 correctifs sur 12 (seuil abaissé à 2 par décision de l'utilisateur, contrat modifié) ; 10 exceptions listées dans `couverture.md`, dont 10 résultats de rejeu repris de logs antérieurs, à vérifier. Palier références ≈ 5 min par rejeu, au-delà du critère de 2 min. `Exceptions acceptées : non` : à passer à `oui` par l'utilisateur avant le prompt 10. Commit `1e9ca833`.
- Prompt 08 : projet `tests/RacingGame.Bench` (`-Palier bench -Only`), 31 sites soit 53 libellés, 47 tests passés, 0 Skip, aucun `AVERT` relevé ni confirmé au repos. `ConcurrentGarbageCollection` à `false` (l'ancien banc forçait `true`) : à trancher. Banc complet et `RG_LIST` non lancés. Commit `97fc0ea6`.
- Prompt 07 : projet `tests/RacingGame.EndToEnd.Tests` (`-Palier e2e`), 58 sites portés, 3 `Skip` préexistants (caméra libre, rôles et vocabulaire, couverture livrée). `GardeFousScenarios.Verify` ≈ 3 min. Pilotes Godot et Unreal non lancés. Commit `8d470b33`. Copie `HoteReferenceBench` dans `HoteBudgetScenarios.cs`, à retirer au prompt 08.
- Prompt 06 : 8 courses lot B (445 s, 700 s avec le lot A), 26 sites `porte:Reference` portés, 10 tests lents dans `Lents/`. Double enregistrement vérifié pour les 8 courses. `InternalsVisibleTo Reference.Tests` ajouté à Host et Physics. Palier `architecture` non vérifié après ce changement (hors contrôles déclarés). Skip préexistant : « l'hôte calcule : équivalence ».
- Prompt 05 : 10 courses lot A (255 s simulées), 22 sites `porte:Reference` portés, 39 tests verts. Écart : deux enregistrements identiques vérifiés seulement pour a-vibreurs, a-cercle et a-pluie, pas pour les 7 autres. `.gitattributes` : `*.rgref -text` ajouté.
- Prompt 04 : 12 sites `invariant:` portés, 4 tests de déterminisme, 17 tests au total (contrat : sites + 5). Report : `invariant:vibration-habitacle-filtre` reste dans Headless (`SetPaused` interdit hors Session/Headless, RG2006) ; à porter plus tard ou exempter, décision de l'utilisateur. Exemption Harness non appliquée.
- Prompt 03 : palier `reference` (`./tools/test.ps1 -Palier reference`) : 20 réussis, 1 ignoré (catalogue vide) ; `tools/references.ps1 -Record <id|all> -Justification <texte>` (code 2 sous 15 caractères) ; `ReferenceCatalog.Get` lève `ArgumentException` pour un id inconnu.
- Prompt 02 : `JournalCheck.Verify(dir)` renvoie les problèmes ; message « référence modifiée hors commande ». Tests sans `Guid.NewGuid` ni culture courante (RG2009) : `HeadlessEnvironment.UniqueName`, `Thread.CurrentThread.CurrentCulture`.

## Prompts

- [Prompt 01 — Inventaire des restes, catalogue de courses et correctifs](prompt-01.md) — Fait
- [Prompt 02 — Projet Reference.Tests et tests du comparateur](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Enregistrement et comparaison des courses de référence](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Invariants analytiques et déterminisme](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Courses de référence, lot A (solveur seul, piste plate)](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Courses de référence, lot B (circuits) et tests lents du palier unitaire](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Projet bout en bout](prompt-07.md) — Fait — dépend de 01
- [Prompt 08 — Projet banc](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Preuve de couverture et sensibilité](prompt-09.md) — Fait — dépend de 06, 08
- [Prompt 10 — Retrait des simulations couvertes](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Suppression de l'ancienne suite](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — Fait — dépend de 11
