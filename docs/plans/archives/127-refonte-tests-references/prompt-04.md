# Prompt 04 — Invariants analytiques et déterminisme

Modèle : Sonnet, thinking high (déterminisme : égalité au bit, cultures, ordre, parallélisme)

Contrats à lire : [contrat-invariants.md](contrat-invariants.md), [contrat-portage.md](contrat-portage.md).

- **Objectif** : porter dans `tests/RacingGame.Reference.Tests` les sites `invariant:` de `inventaire-restes.tsv`, ajouter l'invariant de repos et écrire les quatre tests de déterminisme du contrat.
- Fichiers de départ : `inventaire-restes.tsv` (lignes `invariant:`), `src/RacingGame.Physics.Headless/Registres/ImpactAudioChecks.cs` (`ImpactAudioChecks.Register`), `src/RacingGame.Harness/PhysiqueAnalytique.cs` (`PhysiqueAnalytique`), `src/RacingGame.Harness/ParcAnalytique.cs` (`ParcAnalytique`), `src/RacingGame.Harness/SolverFingerprintScenarios.cs` (`SolverFingerprintScenarios.Fingerprint`, `SolverFingerprintScenarios.BitHasher`), `src/RacingGame.Harness/PasLegerScenarios.cs` (`PasLegerScenarios.VerifySession`), `src/RacingGame.Harness/FlatTrack.cs`, `tests/RacingGame.Tests.Support` (classe TestVehicles). Le sous-agent ne cherche rien d'autre.
- **Portage** : contrat de portage ; un invariant garde son corps, son seuil et son libellé. Les tests de déterminisme comparent deux exécutions entre elles, jamais à un fichier ; les empreintes ne sont pas écrites sur disque.
- **Points fins** : une culture se pose par fil (`CurrentCulture` et `CurrentUICulture`) et non par processus ; la collection `Determinisme` n'est pas parallèle avec les autres ; aucun `Thread.Sleep`, horloge ni `Random` non semé (règle RG2009 : une entrée de `src/determinisme-adaptateurs.txt` seulement si la règle l'exige, avec sa raison).
- **Ne pas modifier** : les corps et les seuils des invariants portés ; un échec préexistant reçoit `Skip` avec sa raison (contrat de portage) ; `Repos_somme_des_charges_egale_poids` à seuil faux = `Bloqué (échec : …)`.
- **Contrôles** : ceux du contrat de portage avec `./tools/test.ps1 -Palier reference -Only Invariants`, puis `-Only Determinisme`.
- **Critère de sortie** : commit `test(plan 127): invariants analytiques et déterminisme`. Acquis : sites portés, tests ajoutés, `Skip`, registres supprimés, empreintes comparées.
