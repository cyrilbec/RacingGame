# Contrat — composants du solveur

Lu par les prompts 03 à 06.

- Dossier `src/RacingGame.Physics/Simulation/`, espace de noms `RacingGame.Physics` (pas de nouveau `using` chez les appelants).
- Un composant possède ses champs d'état, expose `Reset(...)` et ses méthodes de pas avec des entrées explicites (paramètres ou `in` struct) et des sorties en propriétés en lecture seule. Il ne référence pas `VehicleSimulator`.
- `VehicleSimulator` reste l'orchestrateur : il appelle les composants dans l'ordre actuel et leur passe ce dont ils ont besoin. Le fichier `partial` correspondant disparaît ou ne garde que l'orchestration.
