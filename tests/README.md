# Tests

Les contrôles xUnit sont sous `tests/`. Lancement : `./tools/test.ps1 -Palier unit,architecture [-Only <fragment>]`.

## Paliers

- **`unit`** : tests unitaires en processus, en parallèle, un projet par assemblage. Moins de 10 s hors build (à vérifier sur machine au repos).
- **`architecture`** : règles de frontière et d'architecture (`RacingGame.Architecture.Tests`) et règles Roslyn testées sur des sources d'essai (`RacingGame.Analyzers.Tests`).
- **`reference`** : `RacingGame.Reference.Tests` (`tests/reference.slnf`) : courses de référence enregistrées (`.rgref`), invariants analytiques et tests de déterminisme. Avant fusion, environ 2 min. Un écart de référence se lit avec `./tools/references.ps1` ; une régénération exige `-Record <id> -Justification <texte>`. Preuve de stabilité : `./tools/test-passes.ps1 -Palier unit,reference -Passes 10 -Charge`.
- Ancienne suite `RacingGame.Physics.Headless` et `rg-only-*` supprimées (plan 127) : leurs contrôles vivent dans les projets ci-dessus.
- **`e2e`** : `RacingGame.EndToEnd.Tests` (`tests/e2e.slnf`) : hôte natif et API C, client de référence, lien, hôte rejoué, sonde des garde-fous (copie `src/` et relance `dotnet build`, plusieurs minutes). Tests non parallèles (collection `Processus`) ; noms de tubes et dossiers temporaires uniques. `PilotesClientsTests` lance les paliers `godot` et `unreal` seulement si `RG_E2E_CLIENTS=1` (sinon `Skip`) ; `-Palier tout` ne la pose pas. Toujours avec `-Only <fragment>` pendant le développement.
- **`bench`** : `RacingGame.Bench` (`tests/bench.slnf`) : boucle temps réel, coût du pas, cadences physique et FFB, retard des axes, coût de l'hôte. Machine au repos, rien d'autre en parallèle : `xunit.runner.json` non parallèle, collections `Horloge` et `Allocations`. Les lignes `~` (valeur propre à la machine) et `AVERT` (seuil non tenu, sans échec) sont écrites sur la sortie du test ; un `AVERT` se confirme au repos. Lancement : `./tools/test.ps1 -Palier bench -Only <fragment>` (un fichier de banc à la fois) ; le palier `bench-si-diff` de `verify.ps1` le lance si le diff touche `tests/RacingGame.Bench/`.
- Collections xUnit partagées : `Allocations` (mesures d'allocation), `Determinisme` (tests de déterminisme), `Processus` (non parallèles). Un test unitaire dépassant 1 s va dans `Reference.Tests`.
- **`godot`** : scripts `tests/godot/verify_*.gd`, lancés sur demande.

## Projets

- `RacingGame.<Assemblage>.Tests` : `AI`, `Audio`, `Controls`, `ForceFeedback`, `Frontend`, `Host`, `Physics`, `Session`.
- `RacingGame.Architecture.Tests`, `RacingGame.Analyzers.Tests`, `RacingGame.Reference.Tests`, `RacingGame.EndToEnd.Tests`, `RacingGame.Bench`.
- `RacingGame.Tests.Support` : utilitaires partagés : chemins d'essai, véhicules d'essai, ordre aléatoire rejouable, culture invariante.
- Fichiers `unit.slnf`, `architecture.slnf`, `reference.slnf`, `e2e.slnf` et `bench.slnf` : solutions des paliers.
- Scénarios réutilisés par plusieurs tests : `src/RacingGame.Harness`.

## Ordre et graine

Les tests s'exécutent dans un ordre aléatoire. La graine est affichée (`Graine : …`) et se fixe par `RG_TEST_SEED` pour rejouer un ordre. Un échec se rejoue avec la même graine.

## Allocations

- Classe AllocationsPilotageTests (projet `RacingGame.Controls.Tests`) : résolution des liaisons, identique au bit avec ou sans réutilisation entre images ; mappeur de commandes à 0 octet sur 2 000 appels pour deux profils.
- Classe AllocationsHoteTests (projet `RacingGame.Host.Tests`) : `UpdateControls` et `Tick` de l'hôte réel, enregistreur compris, à 0 octet sur 1 800 images.
- Ces mesures tournent dans le palier unitaire sans parallélisme (`Allocations`) ; un échec indique une allocation réapparue sur le chemin par image.

## Règles d'écriture

- Un test unitaire n'utilise ni circuit, ni processus, ni horloge, ni état statique mutable.
- Une mesure d'allocation (`GC.GetAllocatedBytesForCurrentThread`) va dans la collection `Allocations`, non parallèle.
- Un test qui échoue avant d'être corrigé se marque `Skip` avec sa raison ; il ne se corrige pas dans un portage.
