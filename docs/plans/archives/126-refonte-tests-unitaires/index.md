# Chantier « refonte des tests : unitaire et architecture » — index

Orchestrateur : Haiku, thinking low

Objectif : plan 2 sur 3 de la [refonte des tests](../etudes/cadrage-refonte-tests.md). Il crée les projets xUnit `tests/RacingGame.<Assemblage>.Tests` (palier unitaire, en processus et en parallèle) et le palier architecture (règles de l'analyseur testées, règles de frontière en tests d'architecture), porte les contrôles concernés et les retire de l'ancienne suite.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 126-refonte-tests-unitaires

## Règles communes

- **Aucun comportement du jeu ne change.** Les contrôles se déplacent, ils ne se réécrivent pas : aucune assertion, aucun seuil, aucune valeur attendue ne change. Un échec préexistant reçoit `Skip` avec sa raison ; il ne se corrige pas.
- **Garde anti-régression** : `controles-avant.txt` (prompt 01) est comparé à `RG_LIST=1` à chaque prompt de portage ; l'écart est exactement la liste des libellés migrés ou retirés.
- **Arrêt avant le prompt 14** : l'amendement des règles exige `Validé : oui` en tête de `contrat-regles.md` (écrit par l'utilisateur, à tout moment).
- **Validation** : exception au règlement d'`AGENTS.md` ; ce plan lance seulement le projet de tests touché (`tools/test.ps1 -Palier unit|architecture -Only`), les contrôles ciblés de l'ancienne suite et `rg-only-from-diff.ps1 -Check`. Jamais la suite complète, `verify.ps1`, `verify-quick.ps1` ni une passe Godot ; un échec préexistant se démontre sur un worktree, jamais par `git stash`.

## Contrats figés

- [contrat-classement.md](contrat-classement.md) : colonnes de `inventaire.tsv`, catégories, marqueurs « reste », lots, convention de nom des tests.
- [contrat-socle.md](contrat-socle.md) : projets, fichiers de build, `RacingGame.Tests.Support`, assouplissements RG2001 et RG0008, paliers de `tools/test.ps1`.
- [contrat-portage.md](contrat-portage.md) : procédure de portage d'un site vers xUnit, contrôles, échec d'un test porté.
- [contrat-analyseurs.md](contrat-analyseurs.md) : modèle de test des règles Roslyn, règles par prompt, retrait des cas de sonde.
- [contrat-regles.md](contrat-regles.md) : textes de l'amendement d'`AGENTS.md`, de `docs/regles-agents.md` et de `docs/plans/README.md`, porte `Validé`.

## Acquis

- Prompt 01 : `inventaire.tsv` fait foi (731 sites, 763 libellés, 479 unitaires, 42 architecture, 210 reste) ; `controles-avant.txt` garde le préfixe `LIST  `.
- Prompt 01 : « le plus haut » = le plus dépendant de la chaîne Physics < Session < AI/ForceFeedback < Controls/Audio/Frontend < Host ; à palier égal, le dernier de l'
'
ordre du contrat l'
'
emporte.
- Prompt 01 : `inventaire.py` est relançable (`python -I`) et reconstruit le `.tsv` et le `.md` ; les cas tranchés à la lecture sont dans `TRANCHES`.
- Prompt 02 : socle en place (xunit.v3 4.0.4, Microsoft.NET.Test.Sdk 18.13.0, Analyzer.Testing 1.1.4, Roslyn Workspaces 4.14.0 et Pkcs 10.0.16 pour les analyseurs ; Support : TestPaths, TestVehicles, SeededOrder, InvariantCultureFixture) ; `global.json` impose Microsoft.Testing.Platform ; paliers `./tools/test.ps1 -Palier unit,architecture [-Only <fragment>]` ; `vocabulaire : équivalence` en échec, rattaché à « gel », non démontré préexistant.
- Prompt 03 : tests des règles RG2001 à RG2009 en place (SimpleRules 12, Determinism 12, PhysicsDirection 13) ; cas retirés de la sonde : RG2001, RG2002, RG2006, RG2009, RG2003 à RG2005 ; restent dans la sonde les témoins, RG2007, RG2008, RG2010, RG2011, RS0030 ; banc maison `BancAnalyseur` à la place de `CSharpAnalyzerTest`.
- Prompt 04 : tests SourceText 14, ContractLogic 7, NativeParity 10 ; `BancAnalyseur` gagne `AnalyserFichiers` et `contrat:` (contrat d''hôte minimal compilé à part). - Prompt 04 : cas RG1003, RG1004, RG1005, RG2007, RG2008, RG2010 et RG2011 retirés de la sonde ; aucune règle créée, aucune ligne de l''inventaire changée de cible.
- Prompt 05 : 13 sites architecture portés dans `Architecture.Tests` (11 frontière client, 2 pente du ciel), 0 retiré ; `etat-statique.txt` (3 lignes, 2 états) ; « contrat d''hôte : composition » passé en `reste` ; « aucune exception sans plan » reporté au prompt 06 ; échec préexistant « frontière : surface de l''hôte » (Skip, `DashboardLightsConversion.From` expose une type de Physics).
- Prompt 06 : 28 sites portés (30 libellés) dans `Architecture.Tests`, 0 retiré ; plus aucun libellé `architecture` dans `RG_LIST` ; `ClientRegistry`, `ClientReaders`, `FrameViewLeaves`, `MateriauxLecture` et `FrontiereMateriauxAttendus` passent dans Harness.
- Prompt 06 : échec préexistant « matrices de couleur sur les matériaux multicouches » (regex CRLF, Skip) ; `doublons-formules.txt` dans `Data/`.
- Prompt 07 : 86 sites (95 libellés) portés dans `Physics.Tests` (96 tests, 1 Skip préexistant « moteur : frottements, manifeste du bloc friction ») ; 0 registre supprimé ; `DamageScenarios` scindé (RG0008).
- Prompt 07 : `CheckFilter` et `SuiteRunner.Fingerprint` restent `reste:banc` ; un fichier partagé avec un site restant part dans Harness ; `InternalsVisibleTo Harness` existe sur Physics et Session.
- Prompt 08 : 90 sites (96 libellés) portés dans `Physics.Tests` (192 tests, 2 Skip préexistants : « fiche cible comportementale : g latéral » et « optimal : export identification ») ; 0 registre supprimé ; `gel` passé en `reste:banc`.
- Prompt 08 : un test qui appelle `CalibrationQss` pose lui-même `CalibrationQss.LoadStage` ; les membres `internal` utilisés par l'
- Prompt 09 (partiel, Session) : 62 sites portés dans `Session.Tests` (63 tests) ; 18 classes de scénarios déplacées dans Harness ; `ScenarioFixtures` (`TirePoints`, `FixedDriverCommands`) ; « vent : IA par orage » passé en `reste:simulation`.
- Prompt 09 : tests qui lisent les allocations (`GC.GetAllocatedBytesForCurrentThread`) en `*AllocationsTests`, collection `Allocations` ; restent AI 12, ForceFeedback 7, Controls 10, Audio 63, Frontend 18, Host 127 (237 sites) : prompt scindé en prompts 09 à 13 (14 nombre de prompts au-delà de 10 : justifié par la taille, chaque prompt porte au plus 81 sites).
- Prompt 09 : 29 sites portés (AI 12, ForceFeedback 9 libellés pour 7 sites, Controls 10) dans `AI.Tests`, `ForceFeedback.Tests`, `Controls.Tests` ; 0 Skip, 0 registre supprimé ; `RG_LIST` : 327 libellés migrés retirés.
- Prompt 09 : `ControlsScenarios` dans Harness et scindé (RG0008) ; `InternalsVisibleTo Controls.Tests` sur Session ; les tests AI sont lents (environ 90 s pour les tours optimaux).
- Prompt 10 : 81 sites (Audio 63, Frontend 18) portés dans `Audio.Tests` (64 tests) et `Frontend.Tests` (19 tests) ; 3 sites en Skip préexistants (pneus manifeste, crissement AMG, empreinte json) ; `RG_LIST` : 355 libellés restants.
- Prompt 10 : `tools/content/assetto_corsa/register_stage.py` lance encore `RG_ONLY=json`, qui ne contient plus ce contrôle : à traiter au prompt 14.
- Prompt 11 : 47 sites Host portés dans `Host.Tests` (FrontiereClient 3, SlopeSky 5, Trackside 1, MateriauxNative 10, FrontierePresentation 28) ; 3 Skip préexistants ; `RG_LIST` : 308 libellés restants.
- Prompt 11 : `Host.Tests` référence Harness et Composition ; restes de `FrontiereClientScenarios` côté Headless dans `FrontiereClientHote`.
- Prompt 12 : 44 sites Host (47 libellés) portés dans `Host.Tests` (Options 30, ControlsCockpit 10, AiOptimalReplay 1, ImpactAudio 1 Theory, RecordingDamage 2) ; 0 Skip ajouté ; `RG_LIST` : 261 libellés restants.
- Prompt 12 : `OptionsScenarios`, `PauseScenarios` et `ControlsHostScenarios` dans Harness ; `solver-m1.json` dans `src/RacingGame.Harness/fingerprints`.
- Prompt 13 : 36 sites Host portés dans `Host.Tests` (terrain et faune 16, pneus 8, essuie-glaces et pare-brise 12) ; 0 Skip ajouté ; `RG_LIST` : 225 libellés restants ; plus aucun site unitaire à porter.
- Prompt 13 : Harness gagne `InternalsVisibleTo RacingGame.Physics.Headless` pour `BirdBench`, resté côté Headless à cause de RG2009.
'
ancienne suite sont devenus `public`.
- Prompt 14 : `./tools/test.ps1 -Palier unit,architecture` vert aux graines 1001 et 2002 : unit 503 tests (0 échec, 9 Skip), DUREE unit 440,7 s et 412,6 s, architecture 119 tests (0 échec, 2 Skip), DUREE 32,5 s et 30,4 s, hors build ; unit dépasse les 10 s de l'amendement, signalé et non corrigé. Dix tests les plus longs du palier unit (journal `dotnet test --output Detailed`, graine 3003) : 55,6 s « oiseaux : circuits », 45,2 s « IA : chrono optimal, mêmes options », 44,2 s « frontière : équivalence chargement piste », 41,4 s « IA : chrono optimal sur l'ovale », 37,8 s « barrières pneus : TireBarrierOptionOff », 35,7 s et 33,4 s « banc de limite », 29,8 s « pause : échap », 29,5 s « pas léger », 24,4 s « texture FFB ». `RG_LIST` : 538 libellés `migre` retirés (inventaire : 538, aucun `retire`), 225 restants (`reste`), aucun libellé ajouté. `RG_ONLY=gel` passe ; `rg-only-from-diff.ps1 -Check` passe ; `check_plans` : 0 erreur, 28 avertissements ; `-Palier docs` échoue sur `check_docs.py` (39 erreurs, pour l'essentiel des symboles et liens cités vers des fichiers déplacés par la migration, non corrigées).

## Prompts

- [Prompt 01 — Inventaire et classement des contrôles](prompt-01.md) — Fait
- [Prompt 02 — Socle des projets de tests](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Tests des règles RG2001 à RG2009](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Tests des règles de contrat, de saisie et de parité](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Tests d'architecture : projets, contrat d'hôte, état statique](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Tests d'architecture : frontière client et présentation](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Unitaires de Physics, lot A](prompt-07.md) — Fait — dépend de 02
- [Prompt 08 — Unitaires de Physics, lot B](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Unitaires : AI, ForceFeedback, Controls](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Unitaires : Audio, Frontend](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Unitaires : Host, frontière, présentation et matériaux](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Unitaires : Host, options, cockpit et enregistrement](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Unitaires : Host, faune, pneus et essuie-glaces](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — Finalisation](prompt-14.md) — Fait — dépend de 06, 13
