# Contrat — empreinte du solveur

Lu par les prompts 01 et 09. Les autres prompts n'ont besoin que de `$env:RG_ONLY="Empreinte"`.

- Scénario `SolverFingerprintScenarios` dans `RacingGame.Physics.Headless`, libellés commençant par « Empreinte ».
- Pour chaque véhicule de `src/RacingGame.Client/vehicles` et chaque fréquence 400 et 1 000 Hz, une suite de manœuvres scriptées en boucle ouverte, entrées reproductibles, qui exerce tous les sous-systèmes : départ arrêté et passages montants, rétrogradages, freinage fort (ABS), accélération en virage (antipatinage), virage à la limite, haute vitesse (aéro), limiteur de stand, consommation de carburant, contact de barrière, arrêt et redémarrage du moteur si le véhicule le permet.
- À chaque pas, hacher en SHA-256 les bits (`BitConverter.SingleToInt32Bits`, `DoubleToInt64Bits`) de tout `VehicleFrame` (état, présentation, sortie FFB, télémétrie de passage de rapport) et de `PhysicsTelemetry` lue par `IPhysicsTelemetrySource`, dans un ordre de champs fixe écrit à la main (pas de réflexion).
- Référence versionnée : `src/RacingGame.Physics.Headless/fingerprints/solver.json` (véhicule, fréquence, manœuvre → empreinte, nombre de pas). Option `--update-fingerprints` pour la régénérer, réservée aux changements de comportement voulus hors de ce chantier, et documentée comme telle.
- Le scénario mesure aussi les octets alloués par pas (`GC.GetAllocatedBytesForCurrentThread` autour de la boucle de `Step`, après une mise en route) et le temps par pas ; il échoue si les allocations dépassent la valeur de référence enregistrée dans le même fichier.
- Limite connue : l'empreinte dépend du runtime .NET et du processeur. Si elle diffère sur une autre machine sans changement de code, comparer avant et après sur la même machine avec `git stash`.
