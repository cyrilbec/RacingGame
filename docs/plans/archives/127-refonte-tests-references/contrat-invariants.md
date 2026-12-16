# Contrat — invariants analytiques et déterminisme

Lu par le prompt 04. Dossiers : `tests/RacingGame.Reference.Tests/Invariants/` et `.../Determinisme/`. Aucun circuit, aucun processus, aucune horloge.

## Invariants

- Les sites `invariant:<nom>` de `inventaire-restes.tsv` sont portés sans changement (contrat de portage), classe `Invariants<Registre>Tests`. Cible déjà connue : les `V*`, `T*`, `K*`, `P*`, `TR*`, `KL*`, `SU2`, `MO1` de `PhysiqueAnalytique` et `ParcAnalytique` appelés par `ImpactAudioChecks`.
- Un invariant nouveau, `Repos_somme_des_charges_egale_poids` : Porsche 992 GT3 R (`TestVehicles.Specs(TestVehicles.ReferenceId)`), `FlatTrack` asphalte (`SurfaceType` sec), 400 Hz, aucune commande, 1 s de mise en place puis 3 s. À chaque pas de la fenêtre : somme des `NormalLoadNewtons` des quatre roues = `VehicleMassKg × 9,80665` à 0,5 % près, et vitesse inférieure à 0,05 m/s. Un seuil faux = `Bloqué (échec : …)`, jamais un seuil élargi.

## Déterminisme (au bit près, à commit, SDK et machine identiques)

Matière : `SolverFingerprintScenarios` (`Maneuvers`, `Fingerprint(specs, maneuver, hz)` rend `Result.Sha256`) pour le solveur seul à 400 et 1000 Hz, et une session à cinq adversaires sur 3 s (la construction de `PasLegerScenarios.VerifySession`, rendue `public` ou copiée dans `Harness` si besoin) dont l'empreinte porte `PublishedStep.Vehicle` et `OpponentBytes`. Empreinte = `SolverFingerprintScenarios.BitHasher`.

| Test | Contrôle |
|---|---|
| `Deux_passes_identiques` | deux exécutions dans le même processus : empreintes égales, pour chaque manœuvre × fréquence et pour la session |
| `Cultures` | une exécution par culture (`fr-FR`, `tr-TR`, invariante) dans un fil dédié dont `CurrentCulture` et `CurrentUICulture` sont posées : trois empreintes égales |
| `Ordre` | manœuvres dans l'ordre puis à l'envers : empreinte de chaque manœuvre inchangée |
| `Parallele` | quatre tâches simultanées sur la même manœuvre : quatre empreintes égales à l'empreinte séquentielle |

Les tests de déterminisme portent `[Collection("Determinisme")]` (même collection : exécutés l'un après l'autre) et ne comparent jamais à un fichier : seulement deux exécutions entre elles. Une empreinte propre à la machine (`fingerprints/solver-m1.json`) n'entre pas ici : son site reste classé par l'inventaire.

## Contrôles

`./tools/test.ps1 -Palier reference -Only Invariants` et `-Only Determinisme`. Le nombre de tests découverts est au moins le nombre de sites `invariant:` portés plus 5.
