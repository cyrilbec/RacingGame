# Chantier « architecture » — index

Orchestrateur : aucun (une session par prompt)

Objectif : extraire les sous-systèmes de `VehicleSimulator` dans des classes qui possèdent leur état, supprimer les valeurs par défaut dupliquées, découper `ControlsHost`, `VehicleView` et `RacingGameRoot`, réaligner `docs/ARCHITECTURE.md`. Comportement identique au bit près, aucune allocation supplémentaire par pas, API publique inchangée (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/09-architecture/index.md`, sur la branche `feature/architecture`. Lis seulement cet index et le fichier du prompt ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/architecture` depuis `main` à jour ; commits sur cette branche uniquement, chemins explicites.
- **Refactorisation pure** : l'empreinte du prompt 01 reste identique pour chaque véhicule, manœuvre et fréquence. Ne jamais régénérer la référence ; une empreinte différente est un bogue du prompt en cours.
- Ordre des opérations flottantes conservé (déplacer, ne pas réécrire, regrouper ni simplifier ; pas de `float` ↔ `double`). Aucune allocation par pas : `sealed class` créées au `Reset` ou à la construction, tableaux préalloués, ni interface, méthode virtuelle, LINQ ni fermeture dans `Step`.
- API publique de `VehicleSimulator` (`IVehicleSimulation`, `IPhysicsTelemetrySource`) inchangée ; composants `internal` à `RacingGame.Physics`.
- Itération : `$env:RG_ONLY="Empreinte"`.

## Contrats figés

### Empreinte du solveur (prompt 01)

- Scénario `SolverFingerprintScenarios` dans `RacingGame.Physics.Headless`, libellés commençant par « Empreinte ».
- Pour chaque véhicule de `src/RacingGame.Client/vehicles` et chaque fréquence 400 et 1 000 Hz, une suite de manœuvres scriptées en boucle ouverte, entrées reproductibles, qui exerce tous les sous-systèmes : départ arrêté et passages montants, rétrogradages, freinage fort (ABS), accélération en virage (antipatinage), virage à la limite, haute vitesse (aéro), limiteur de stand, consommation de carburant, contact de barrière, arrêt et redémarrage du moteur si le véhicule le permet.
- À chaque pas, hacher en SHA-256 les bits (`BitConverter.SingleToInt32Bits`, `DoubleToInt64Bits`) de tout `VehicleFrame` (état, présentation, sortie FFB, télémétrie de passage de rapport) et de `PhysicsTelemetry` lue par `IPhysicsTelemetrySource`, dans un ordre de champs fixe écrit à la main (pas de réflexion).
- Référence versionnée : `src/RacingGame.Physics.Headless/fingerprints/solver.json` (véhicule, fréquence, manœuvre → empreinte, nombre de pas). Option `--update-fingerprints` pour la régénérer, réservée aux changements de comportement voulus hors de ce chantier, et documentée comme telle.
- Le scénario mesure aussi les octets alloués par pas (`GC.GetAllocatedBytesForCurrentThread` autour de la boucle de `Step`, après une mise en route) et le temps par pas ; il échoue si les allocations dépassent la valeur de référence enregistrée dans le même fichier.
- Limite connue : l'empreinte dépend du runtime .NET et du processeur. Si elle diffère sur une autre machine sans changement de code, comparer avant et après sur la même machine avec `git stash`.

### Composants du solveur (prompts 03 à 06)

- Dossier `src/RacingGame.Physics/Simulation/`, espace de noms `RacingGame.Physics` (pas de nouveau `using` chez les appelants).
- Un composant possède ses champs d'état, expose `Reset(...)` et ses méthodes de pas avec des entrées explicites (paramètres ou `in` struct) et des sorties en propriétés en lecture seule. Il ne référence pas `VehicleSimulator`.
- `VehicleSimulator` reste l'orchestrateur : il appelle les composants dans l'ordre actuel et leur passe ce dont ils ont besoin. Le fichier `partial` correspondant disparaît ou ne garde que l'orchestration.

## Acquis

- Prompt 01 : empreinte SHA-256 du solveur (2 véhicules × 400/1 000 Hz × 9 manœuvres, 226 800 pas par véhicule) dans `fingerprints/solver.json`, référence enregistrée sur `main` (4402b90) ; 0 octet alloué par pas.

## Prompts

- [Prompt 01 — Empreinte du solveur au bit près](prompt-01.md) — Fait
- [Prompt 02 — Valeurs par défaut uniques et documentation alignée](prompt-02.md) — À faire
- [Prompt 03 — Systèmes du véhicule : carburant, thermique, trappe](prompt-03.md) — À faire
- [Prompt 04 — Groupe motopropulseur : moteur, boîte, transmission](prompt-04.md) — À faire
- [Prompt 05 — Aides à la conduite : ABS et antipatinage](prompt-05.md) — À faire
- [Prompt 06 — Aérodynamique](prompt-06.md) — À faire
- [Prompt 07 — ControlsHost : réglages de cockpit et commande testable](prompt-07.md) — À faire
- [Prompt 08 — RacingGameRoot et VehicleView : assemblage](prompt-08.md) — À faire
- [Prompt 09 — Bilan, validation complète et archivage](prompt-09.md) — À faire
