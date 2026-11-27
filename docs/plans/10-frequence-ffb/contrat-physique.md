# Contrat — fréquence de la physique

Lu par le prompt 01.

- `SimulationRate.SupportedFrequenciesHz => [400, 800, 1000, 2000, 4000]`. Le constructeur accepte 2 000 Hz.
- `SimulationRate.DefaultFrequencyHz = 2000` : valeur par défaut **du jeu**, lue seulement par la configuration du client (`SimulationConfiguration`) et par le repli de `ReplayLauncher`.
- `SimulationRate.ReferenceFrequencyHz = 400` : fréquence de référence des scénarios, de l'IA (`LapSimulation`) et du repli de `default(SimulationRate)` (session, processeur FFB, interpolateur, files audio).
- `PhysicsSession.DefaultFrequencyHz` et `DefaultStepSeconds` sont renommés `ReferenceFrequencyHz` et `ReferenceStepSeconds`. Tous leurs usages actuels passent à la référence : c'est un renommage mécanique, sans changement de valeur.
- `user://simulation.cfg` : sans clé `[simulation] frequency_hz`, le jeu démarre à 2 000 Hz. Un fichier existant garde sa valeur. Le message d'une valeur invalide cite la liste complète et 2 000 Hz.
