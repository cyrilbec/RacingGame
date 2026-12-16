# Tests

Les contrôles xUnit sont sous `tests/`. Lancement : `./tools/test.ps1 -Palier unit,architecture [-Only <fragment>]`.

## Paliers

- **`unit`** : tests unitaires en processus, en parallèle, un projet par assemblage. Moins de 10 s hors build (à vérifier sur machine au repos).
- **`architecture`** : règles de frontière et d'architecture (`RacingGame.Architecture.Tests`) et règles Roslyn testées sur des sources d'essai (`RacingGame.Analyzers.Tests`).
- **Ancienne suite headless** (`src/RacingGame.Physics.Headless`, gelée jusqu'au plan 3) : simulation, natif, bout en bout, banc et sondes de build. Lancée seulement par contrôle ciblé (`RG_ONLY`).
- **`godot`** : scripts `tests/godot/verify_*.gd`, lancés sur demande.

## Projets

- `RacingGame.<Assemblage>.Tests` : `AI`, `Audio`, `Controls`, `ForceFeedback`, `Frontend`, `Host`, `Physics`, `Session`.
- `RacingGame.Architecture.Tests`, `RacingGame.Analyzers.Tests`.
- `RacingGame.Tests.Support` : utilitaires partagés : chemins d'essai, véhicules d'essai, ordre aléatoire rejouable, culture invariante.
- Fichiers `unit.slnf` et `architecture.slnf` : solutions des deux paliers.
- Scénarios réutilisés par plusieurs tests : `src/RacingGame.Harness`.

## Ordre et graine

Les tests s'exécutent dans un ordre aléatoire. La graine est affichée (`Graine : …`) et se fixe par `RG_TEST_SEED` pour rejouer un ordre. Un échec se rejoue avec la même graine.

## Règles d'écriture

- Un test unitaire n'utilise ni circuit, ni processus, ni horloge, ni état statique mutable.
- Une mesure d'allocation (`GC.GetAllocatedBytesForCurrentThread`) va dans la collection `Allocations`, non parallèle.
- Un test qui échoue avant d'être corrigé se marque `Skip` avec sa raison ; il ne se corrige pas dans un portage.
